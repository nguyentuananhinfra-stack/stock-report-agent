"""Telegram bot: commands, the daily report schedule and price alerts."""
from __future__ import annotations

import asyncio
import html
import logging
import re
from datetime import date, datetime, time as dtime, timedelta

from telegram import BotCommand, Update
from telegram.constants import ParseMode
from telegram.error import BadRequest, NetworkError, RetryAfter, TimedOut
from telegram.ext import Application, CommandHandler, ContextTypes, MessageHandler, filters

from . import report, storage
from .ai.router import router
from .config import settings
from .data import market, vn

log = logging.getLogger(__name__)
_report_lock = asyncio.Lock()

HELP = """🤖 <b>Stock Research Bot</b> — cổ phiếu Việt Nam (HOSE/HNX/UPCoM) và Mỹ (Nasdaq/NYSE)

<b>Báo cáo</b>
/report — tạo báo cáo ngay
/history — danh sách báo cáo cũ · /history 2026-12-04 — xem lại một ngày
/daily on|off — bật/tắt báo cáo tự động ({time}, {days})

<b>Tra cứu & phân tích</b>
/stock FPT — giá, xu hướng, chỉ số tài chính, tin mới
/analyze NVDA — AI nghiên cứu tin tức và tình hình doanh nghiệp
(gửi riêng một mã, ví dụ <code>HPG</code>, cũng là tra cứu)

<b>Danh sách theo dõi</b>
/add FPT,HPG,VCB [nhóm] — thêm mã (vd: <code>/add NVDA,AAPL Công nghệ Mỹ</code>)
/remove FPT — xóa mã
/list [nhóm] — xem danh sách · /groups — các nhóm
/group FPT Công nghệ — chuyển mã sang nhóm
/note FPT nội dung — ghi chú riêng cho mã (hiện trong báo cáo)
/alert FPT 3 — báo khi mã biến động ≥ 3% trong phiên · /alert off FPT · /alerts

<b>Hệ thống</b>
/models — trạng thái các model AI miễn phí (từ BeanBot)
/status — thông tin bot

Mã Mỹ trùng mã Việt Nam: thêm <code>:US</code> (vd <code>/add ABC:US</code>), ép sàn VN: <code>:VN</code>."""

DAYS_VI = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"]


# ---- helpers ------------------------------------------------------------------------------------------------------
def allowed(update: Update) -> bool:
    chat = update.effective_chat
    return bool(chat) and chat.id in settings.allowed_chat_ids


async def send_html(bot, chat_id: int, text: str) -> None:
    for part in report.split_messages(text):
        for attempt in range(4):
            try:
                await bot.send_message(chat_id, part, parse_mode=ParseMode.HTML, disable_web_page_preview=True)
                break
            except BadRequest as e:  # broken HTML in a part: send it as plain text rather than lose it
                log.warning("HTML rejected (%s); sending plain text", e)
                plain = html.unescape(re.sub(r"<[^>]+>", "", part))
                await bot.send_message(chat_id, plain, disable_web_page_preview=True)
                break
            except RetryAfter as e:
                await asyncio.sleep(e.retry_after + 1)
            except (TimedOut, NetworkError) as e:
                log.warning("Telegram send failed (%s), retry %d", e, attempt + 1)
                await asyncio.sleep(3 * (attempt + 1))
        else:
            raise RuntimeError("Telegram send failed after retries")


def guard(fn):
    async def wrapper(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
        if not allowed(update):
            cid = update.effective_chat.id if update.effective_chat else "?"
            log.warning("Refused chat %s", cid)
            if update.message:
                await update.message.reply_html(
                    f"⛔ Chat này chưa được phép dùng bot.\nChat ID: <code>{cid}</code>\n"
                    "Chủ bot thêm ID này vào <code>TELEGRAM_ALLOWED_CHAT_IDS</code> trong file .env rồi khởi động lại.")
            return
        storage.register_chat(update.effective_chat.id)
        try:
            await fn(update, ctx)
        except Exception as e:
            log.exception("Command failed")
            await update.message.reply_html(f"⚠️ Lỗi: {html.escape(str(e))[:500]}")
    return wrapper


async def _with_progress(update: Update, text: str, coro):
    msg = await update.message.reply_html(f"⏳ {text}")
    try:
        result = await coro
    finally:
        try:
            await msg.delete()
        except Exception:
            pass
    return result


# ---- commands -----------------------------------------------------------------------------------------------------
@guard
async def cmd_start(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    days = ",".join(DAYS_VI[d] for d in settings.report_days)
    await update.message.reply_html(HELP.format(time=settings.report_time, days=days))


@guard
async def cmd_add(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    if not ctx.args:
        return await update.message.reply_html("Cú pháp: <code>/add FPT,HPG [nhóm]</code>")
    symbols = [s for s in re.split(r"[,;]", ctx.args[0]) if s.strip()]
    grp = " ".join(ctx.args[1:]).strip() or None
    out = []
    for raw in symbols:
        try:
            sym, mk, name = await asyncio.to_thread(market.resolve, raw)
        except (LookupError, ValueError) as e:
            out.append(f"❌ {html.escape(str(e))}")
            continue
        new = storage.add_symbol(update.effective_chat.id, sym, mk, name, grp or "Chung")
        where = "🇻🇳 VN" if mk == "VN" else "🇺🇸 Mỹ"
        out.append(f"{'✅ Đã thêm' if new else 'ℹ️ Đã có'} <b>{sym}</b> ({where}) {html.escape(name)}"
                   + (f" → nhóm <i>{html.escape(grp)}</i>" if grp else ""))
    await update.message.reply_html("\n".join(out))


@guard
async def cmd_remove(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    if not ctx.args:
        return await update.message.reply_html("Cú pháp: <code>/remove FPT</code>")
    out = []
    for raw in re.split(r"[,;\s]+", " ".join(ctx.args)):
        if not raw:
            continue
        sym = market.parse_symbol(raw)[0]
        n = storage.remove_symbol(update.effective_chat.id, sym)
        out.append(f"🗑 Đã xóa <b>{sym}</b>" if n else f"ℹ️ <b>{sym}</b> không có trong danh sách")
    await update.message.reply_html("\n".join(out))


@guard
async def cmd_list(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    grp = " ".join(ctx.args).strip() or None
    rows = storage.watchlist(update.effective_chat.id, grp)
    if not rows:
        return await update.message.reply_html("Danh sách trống. Thêm bằng <code>/add FPT,NVDA</code>.")
    alerts = {a["symbol"]: a["pct"] for a in storage.alerts(update.effective_chat.id)}
    lines, cur = ["📋 <b>Danh sách theo dõi</b>"], None
    for r in rows:
        if r["grp"] != cur:
            cur = r["grp"]
            lines.append(f"\n📁 <b>{html.escape(cur)}</b>")
        flag = "🇻🇳" if r["market"] == "VN" else "🇺🇸"
        extra = f" 🔔±{alerts[r['symbol']]:g}%" if r["symbol"] in alerts else ""
        note = f"\n   📝 {html.escape(r['note'])}" if r["note"] else ""
        lines.append(f"{flag} <b>{r['symbol']}</b> {html.escape(r['name'] or '')}{extra}{note}")
    await update.message.reply_html("\n".join(lines))


@guard
async def cmd_groups(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    rows = storage.watchlist(update.effective_chat.id)
    groups: dict[str, list[str]] = {}
    for r in rows:
        groups.setdefault(r["grp"], []).append(r["symbol"])
    if not groups:
        return await update.message.reply_html("Chưa có nhóm nào.")
    await update.message.reply_html("\n".join(f"📁 <b>{html.escape(g)}</b>: {', '.join(s)}" for g, s in groups.items()))


@guard
async def cmd_group(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    if len(ctx.args) < 2:
        return await update.message.reply_html("Cú pháp: <code>/group FPT Công nghệ</code>")
    sym, grp = market.parse_symbol(ctx.args[0])[0], " ".join(ctx.args[1:])
    n = storage.set_group(update.effective_chat.id, sym, grp)
    await update.message.reply_html(f"✅ {sym} → nhóm <i>{html.escape(grp)}</i>" if n else f"ℹ️ {sym} chưa có trong danh sách")


@guard
async def cmd_note(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    if not ctx.args:
        return await update.message.reply_html("Cú pháp: <code>/note FPT nội dung</code> (để trống nội dung để xóa)")
    sym, note = market.parse_symbol(ctx.args[0])[0], " ".join(ctx.args[1:])
    n = storage.set_note(update.effective_chat.id, sym, note)
    await update.message.reply_html(("✅ Đã lưu ghi chú" if note else "✅ Đã xóa ghi chú") if n
                                    else f"ℹ️ {sym} chưa có trong danh sách")


@guard
async def cmd_alert(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    chat = update.effective_chat.id
    if len(ctx.args) == 2 and ctx.args[0].lower() == "off":
        sym = market.parse_symbol(ctx.args[1])[0]
        n = storage.remove_alert(chat, sym)
        return await update.message.reply_html(f"🔕 Đã tắt cảnh báo {sym}" if n else f"ℹ️ {sym} không có cảnh báo")
    if len(ctx.args) != 2:
        return await update.message.reply_html("Cú pháp: <code>/alert FPT 3</code> hoặc <code>/alert off FPT</code>")
    try:
        pct = abs(float(ctx.args[1].replace(",", ".").rstrip("%")))
    except ValueError:
        return await update.message.reply_html("Ngưỡng phải là số, ví dụ 3")
    sym, mk, name = await asyncio.to_thread(market.resolve, ctx.args[0])
    storage.add_symbol(chat, sym, mk, name)  # an alerted symbol is part of the watchlist
    storage.set_alert(chat, sym, mk, pct)
    await update.message.reply_html(f"🔔 Sẽ báo khi <b>{sym}</b> biến động ≥ {pct:g}% trong phiên "
                                    f"(kiểm tra mỗi {settings.alert_check_minutes} phút).")


@guard
async def cmd_alerts(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    rows = storage.alerts(update.effective_chat.id)
    await update.message.reply_html("\n".join(f"🔔 <b>{a['symbol']}</b> ±{a['pct']:g}%" for a in rows)
                                    or "Chưa có cảnh báo nào.")


@guard
async def cmd_stock(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    if not ctx.args:
        return await update.message.reply_html("Cú pháp: <code>/stock FPT</code>")
    raw = ctx.args[0]
    item = next((r for r in storage.watchlist(update.effective_chat.id)
                 if r["symbol"] == market.parse_symbol(raw)[0]), None)
    text = await _with_progress(update, f"Đang tra cứu {html.escape(raw.upper())}...", report.stock_view(raw, item))
    await send_html(ctx.bot, update.effective_chat.id, text)


@guard
async def cmd_analyze(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    if not ctx.args:
        return await update.message.reply_html("Cú pháp: <code>/analyze NVDA</code>")
    raw = ctx.args[0]
    text = await _with_progress(update, f"AI đang nghiên cứu {html.escape(raw.upper())} (1–3 phút)...",
                                report.research(raw))
    await send_html(ctx.bot, update.effective_chat.id, text)


@guard
async def cmd_report(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    chat = update.effective_chat.id
    await _with_progress(update, "Đang thu thập dữ liệu và phân tích (2–4 phút)...",
                         produce_and_send(ctx.application, chat, kind="manual"))


@guard
async def cmd_history(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    chat = update.effective_chat.id
    if ctx.args:
        raw = ctx.args[0]
        try:
            if re.fullmatch(r"\d{1,2}/\d{1,2}(/\d{4})?", raw):
                parts = [int(x) for x in raw.split("/")]
                d = date(parts[2] if len(parts) == 3 else date.today().year, parts[1], parts[0])
            else:
                d = date.fromisoformat(raw)
        except ValueError:
            return await update.message.reply_html("Ngày không hợp lệ. Ví dụ: <code>/history 2026-12-04</code> hoặc 04/12")
        r = storage.get_report(chat, d.isoformat())
        if not r:
            return await update.message.reply_html(f"Không có báo cáo ngày {d:%d/%m/%Y}.")
        await update.message.reply_html(f"🗂 Báo cáo lưu ngày {d:%d/%m/%Y} (tạo lúc {r['created_at'][11:16]})")
        return await send_html(ctx.bot, chat, r["html"])
    rows = storage.list_reports(chat)
    if not rows:
        return await update.message.reply_html("Chưa có báo cáo nào được lưu.")
    lines = ["🗂 <b>Báo cáo đã lưu</b> (xem: <code>/history YYYY-MM-DD</code>)"]
    for r in rows:
        kind = "tự động" if r["kind"] == "daily" else "thủ công"
        lines.append(f"• {r['report_date']} — {kind}, tạo {r['created_at'][11:16]}" + (" ✅ đã gửi" if r["sent_at"] else ""))
    await update.message.reply_html("\n".join(lines))


@guard
async def cmd_daily(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    on = not ctx.args or ctx.args[0].lower() in ("on", "bật", "bat", "1")
    storage.set_daily(update.effective_chat.id, on)
    await update.message.reply_html(f"✅ Báo cáo tự động: <b>{'BẬT' if on else 'TẮT'}</b> ({settings.report_time})")


@guard
async def cmd_models(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    rows = await asyncio.to_thread(router.status)
    lines = [f"🧠 <b>Model AI không cần key</b> (từ BeanBot): {len(rows)} model"]
    for task, label in (("analysis", "Phân tích"), ("research", "Nghiên cứu"), ("news", "Tin tức")):
        top = [m.key for m in router.candidates(task)[:3]]
        lines.append(f"• {label}: {html.escape(', '.join(top))}")
    used = [r for r in rows if r["ok"] or r["fail"]]
    if used:
        lines.append("\n<b>Đã dùng</b> (thành công/lỗi):")
        for r in sorted(used, key=lambda r: -r["ok"])[:15]:
            lines.append(f"{'⏸' if r['cooling'] else '✅'} {html.escape(r['model'])}: {r['ok']}/{r['fail']}")
    await update.message.reply_html("\n".join(lines))


@guard
async def cmd_status(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    chat = update.effective_chat.id
    days = ",".join(DAYS_VI[d] for d in settings.report_days)
    today_sent = storage.was_sent(chat, datetime.now(settings.timezone).date().isoformat())
    await update.message.reply_html(
        f"⏰ Lịch: {settings.report_time} ({days}), múi giờ {settings.timezone.key}\n"
        f"📋 Đang theo dõi: {len(storage.watchlist(chat))} mã · 🔔 {len(storage.alerts(chat))} cảnh báo\n"
        f"📨 Báo cáo hôm nay: {'đã gửi' if today_sent else 'chưa gửi'}\n"
        f"🇻🇳 Phiên VN: {'đang giao dịch' if vn.in_session() else 'ngoài giờ giao dịch'}")


async def on_text(update: Update, ctx: ContextTypes.DEFAULT_TYPE):
    """A bare symbol (e.g. 'FPT' or 'nvda') is a lookup."""
    text = (update.message.text or "").strip()
    if re.fullmatch(r"[A-Za-z0-9.^]{2,8}(:(?i:vn|us))?", text):
        ctx.args = [text]
        await cmd_stock(update, ctx)
    elif allowed(update):
        await update.message.reply_html("Gửi một mã (vd <code>FPT</code>) hoặc /help để xem lệnh.")


# ---- report production ---------------------------------------------------------------------------------------------
async def produce_and_send(app: Application, chat_id: int, kind: str = "daily", attempts: int = 3) -> bool:
    """Build, archive and send one report, with retries. Daily reports are never sent twice for the same day."""
    today = datetime.now(settings.timezone).date().isoformat()
    async with _report_lock:
        if kind == "daily" and storage.was_sent(chat_id, today, "daily"):
            log.info("Daily report for %s already sent today, skipping", chat_id)
            return True
        items = storage.watchlist(chat_id)
        last_error = None
        for attempt in range(1, attempts + 1):
            try:
                log.info("Building %s report for %s (attempt %d, %d symbols)", kind, chat_id, attempt, len(items))
                html_text, raw = await report.build_daily(chat_id, items)
                storage.save_report(chat_id, today, kind, html_text, "")
                await asyncio.to_thread(report.archive, chat_id, f"{today}_{kind}", html_text, raw)
                await send_html(app.bot, chat_id, html_text)
                storage.mark_sent(chat_id, today, kind)
                log.info("%s report sent to %s", kind, chat_id)
                return True
            except Exception as e:
                last_error = e
                log.exception("Report attempt %d for %s failed", attempt, chat_id)
                await asyncio.sleep(60 * attempt)
        try:
            await app.bot.send_message(chat_id, f"⚠️ Không tạo được báo cáo sau {attempts} lần thử: {last_error}")
        except Exception:
            log.exception("Could not even send the failure notice")
        return False


async def job_daily(ctx: ContextTypes.DEFAULT_TYPE):
    for chat in [c for c in storage.daily_chats() if c in settings.allowed_chat_ids]:
        await produce_and_send(ctx.application, chat, "daily")


async def job_catch_up(ctx: ContextTypes.DEFAULT_TYPE):
    """After a restart (or the Mac waking up) past the report time, send today's report if it is missing."""
    now = datetime.now(settings.timezone)
    hh, mm = map(int, settings.report_time.split(":"))
    if now.weekday() in settings.report_days and now.time() >= dtime(hh, mm):
        for chat in storage.daily_chats():
            if chat in settings.allowed_chat_ids and not storage.was_sent(chat, now.date().isoformat()):
                log.info("Catching up on today's report for %s", chat)
                await produce_and_send(ctx.application, chat, "daily")


def _us_session(now: datetime) -> bool:
    from zoneinfo import ZoneInfo
    ny = now.astimezone(ZoneInfo("America/New_York"))
    return ny.weekday() < 5 and dtime(9, 30) <= ny.time() <= dtime(16, 0)


async def job_alerts(ctx: ContextTypes.DEFAULT_TYPE):
    now = datetime.now(settings.timezone)
    rows = [a for a in storage.alerts() if a["chat_id"] in settings.allowed_chat_ids]
    for a in rows:
        if (a["market"] == "VN" and not vn.in_session(now)) or (a["market"] == "US" and not _us_session(now)):
            continue
        key = now.date().isoformat()
        if a["last_fired"] == key:
            continue
        q = await asyncio.to_thread(market.quote, a["symbol"], a["market"])
        if q.pct_change is None or abs(q.pct_change) < a["pct"]:
            continue
        storage.mark_alert_fired(a["chat_id"], a["symbol"], key)
        text = (f"🔔 <b>{q.symbol}</b> biến động {report.pct(q.pct_change)} (ngưỡng ±{a['pct']:g}%)\n"
                f"Giá {report.price_str(q)} · KL {report.big(q.volume, q.market)}\n"
                f"<i>{report.freshness(q)} — {report.link(q.source_url, q.source)}</i>\nXem thêm: /stock {q.symbol}")
        await send_html(ctx.bot, a["chat_id"], text)


async def on_error(update: object, ctx: ContextTypes.DEFAULT_TYPE):
    log.error("Telegram error: %s", ctx.error, exc_info=ctx.error)


async def post_init(app: Application):
    await app.bot.set_my_commands([
        BotCommand("report", "Tạo báo cáo ngay"), BotCommand("stock", "Tra cứu một mã"),
        BotCommand("analyze", "AI phân tích tin doanh nghiệp"), BotCommand("list", "Danh sách theo dõi"),
        BotCommand("add", "Thêm mã"), BotCommand("remove", "Xóa mã"), BotCommand("history", "Báo cáo cũ"),
        BotCommand("alert", "Cảnh báo biến động"), BotCommand("groups", "Các nhóm"),
        BotCommand("daily", "Bật/tắt báo cáo tự động"), BotCommand("models", "Model AI"),
        BotCommand("status", "Trạng thái"), BotCommand("help", "Hướng dẫn"),
    ])


def run() -> None:
    if not settings.telegram_token:
        raise SystemExit("TELEGRAM_BOT_TOKEN chưa có trong .env (tạo bot mới với @BotFather).")
    if not settings.allowed_chat_ids:
        log.warning("TELEGRAM_ALLOWED_CHAT_IDS is empty: the bot will only tell each chat its ID.")
    for c in settings.allowed_chat_ids:  # allowed chats get the daily report even before they write to the bot
        storage.register_chat(c)
    app = Application.builder().token(settings.telegram_token).post_init(post_init).build()
    for name, fn in (("start", cmd_start), ("help", cmd_start), ("add", cmd_add), ("remove", cmd_remove),
                     ("list", cmd_list), ("groups", cmd_groups), ("group", cmd_group), ("note", cmd_note),
                     ("alert", cmd_alert), ("alerts", cmd_alerts), ("stock", cmd_stock), ("analyze", cmd_analyze),
                     ("report", cmd_report), ("history", cmd_history), ("daily", cmd_daily),
                     ("models", cmd_models), ("status", cmd_status)):
        app.add_handler(CommandHandler(name, fn, block=False))
    app.add_handler(MessageHandler(filters.TEXT & ~filters.COMMAND, on_text, block=False))
    app.add_error_handler(on_error)

    hh, mm = map(int, settings.report_time.split(":"))
    # python-telegram-bot counts days from Sunday = 0; settings use Monday = 0.
    ptb_days = tuple((d + 1) % 7 for d in settings.report_days)
    app.job_queue.run_daily(job_daily, time=dtime(hh, mm, tzinfo=settings.timezone), days=ptb_days, name="daily")
    app.job_queue.run_once(job_catch_up, when=20, name="catch-up")
    app.job_queue.run_repeating(job_alerts, interval=settings.alert_check_minutes * 60, first=60, name="alerts")
    log.info("Bot started; daily report at %s on days %s (%s)", settings.report_time, settings.report_days,
             settings.timezone.key)
    app.run_polling(allowed_updates=Update.ALL_TYPES, drop_pending_updates=True)
