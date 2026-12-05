"""Builds the daily report, the single-stock view and the company research, as Telegram HTML."""
from __future__ import annotations

import asyncio
import html
import json
import logging
import re
from dataclasses import asdict
from datetime import date, datetime, timedelta

from .ai import analyst
from .analysis.technical import Technicals, compute
from .config import settings
from .data import market, news, us, vn
from .data.types import CLOSE, PRICE_KIND_VI, Event, Fundamentals, IndexQuote, NewsItem, Quote

log = logging.getLogger(__name__)
DISCLAIMER = ("<i>⚠️ Nhận định của AI chỉ mang tính tham khảo, không đảm bảo lợi nhuận và không thay thế quyết định "
              "đầu tư của bạn. Hãy kiểm tra lại thông tin qua các đường dẫn nguồn.</i>")
IMPACT = {"positive": "🟢 Tích cực", "negative": "🔴 Tiêu cực", "neutral": "⚪ Trung tính"}
KIND = {"fact": "sự kiện", "opinion": "nhận định", "forecast": "dự báo"}
SENT = {"positive": "🟢 tích cực", "negative": "🔴 tiêu cực", "mixed": "🟡 trái chiều", "neutral": "⚪ trung tính",
        "no_news": "không có tin"}
STALE_DAYS = 5


# ---- formatting ----------------------------------------------------------------------------------------------------
def e(s) -> str:
    return html.escape(str(s or ""), quote=True)


def link(url: str, text: str) -> str:
    return f'<a href="{e(url)}">{e(text)}</a>' if url else e(text)


def num(v: float | None, dec: int = 0, vn_style: bool = True) -> str:
    if v is None:
        return "—"
    s = f"{v:,.{dec}f}"
    return s.replace(",", "X").replace(".", ",").replace("X", ".") if vn_style else s


def pct(v: float | None) -> str:
    if v is None:
        return "—"
    icon = "🟢" if v > 0.005 else "🔴" if v < -0.005 else "⚪"
    return f"{icon} {v:+.2f}%".replace(".", ",")


def big(v: float | None, market_: str = "VN") -> str:
    if v is None:
        return "—"
    if market_ == "VN":
        for div, unit in ((1e12, "nghìn tỷ"), (1e9, "tỷ"), (1e6, "tr"), (1e3, "nghìn")):
            if abs(v) >= div:
                return f"{num(v / div, 2)} {unit}"
        return num(v)
    for div, unit in ((1e12, "T"), (1e9, "B"), (1e6, "M"), (1e3, "K")):
        if abs(v) >= div:
            return f"{v / div:.2f}{unit}"
    return f"{v:.0f}"


def price_str(q: Quote) -> str:
    if q.price is None:
        return "—"
    return f"{num(q.price)} ₫" if q.market == "VN" else f"{q.price:,.2f} {q.currency or 'USD'}"


def ddmm(d: str) -> str:
    try:
        return date.fromisoformat(d[:10]).strftime("%d/%m/%Y")
    except ValueError:
        return d


def is_stale(session_date: str) -> bool:
    try:
        return (date.today() - date.fromisoformat(session_date[:10])).days > STALE_DAYS
    except ValueError:
        return True


def freshness(q: Quote | IndexQuote) -> str:
    kind = PRICE_KIND_VI.get(q.price_kind, q.price_kind)
    if q.price_kind == CLOSE:
        s = f"{kind} phiên {ddmm(q.session_date)}"
    else:
        t = q.as_of.astimezone(settings.timezone).strftime("%H:%M %d/%m") if getattr(q, "as_of", None) else ""
        s = f"{kind}, cập nhật {t}"
    if q.session_date and is_stale(q.session_date):
        s += " ⚠️ dữ liệu cũ"
    return s


def visible_len(s: str) -> int:
    return len(html.unescape(re.sub(r"<[^>]+>", "", s)))


def split_messages(text: str, limit: int = 3800) -> list[str]:
    """Telegram allows 4096 visible characters per message (link targets do not count).

    Lines are self-contained HTML, so messages are cut between lines."""
    parts, cur, cur_len = [], "", 0
    for line in text.split("\n"):
        n = visible_len(line) + 1
        if cur and (cur_len + n > limit or len(cur) + len(line) > 30000):
            parts.append(cur)
            cur, cur_len = "", 0
        while visible_len(line) > limit:  # one huge line (rare): cut it; the sender falls back to plain text
            parts.append(line[:limit])
            line = line[limit:]
        cur += line + "\n"
        cur_len += n
    if cur.strip():
        parts.append(cur)
    return [p.strip() for p in parts if p.strip()]


# ---- data gathering ------------------------------------------------------------------------------------------------
async def _thread(fn, *args, sem: asyncio.Semaphore):
    async with sem:
        return await asyncio.to_thread(fn, *args)


async def gather_stock(item: dict, sem: asyncio.Semaphore, with_fundamentals: bool = False) -> dict:
    sym, mk = item["symbol"], item["market"]
    q = await _thread(market.quote, sym, mk, sem=sem)
    t = compute(q.history, q.price, q.volume) if q.history else Technicals()
    ns, evs = await asyncio.gather(
        _thread(news.stock_news, sym, mk, q.name or item.get("name", ""), sem=sem),
        _thread(market.events, sym, mk, sem=sem),
    )
    f = await _thread(market.fundamentals, sym, mk, q, sem=sem) if with_fundamentals else None
    return {"item": item, "quote": q, "tech": t, "news": ns, "events": evs, "fund": f}


def _news_payload(items: list[NewsItem]) -> list[dict]:
    return [{"id": n.id, "title": n.title, "source": n.source,
             "published": n.published.astimezone(settings.timezone).strftime("%Y-%m-%d %H:%M") if n.published else "",
             "summary": n.summary[:240]} for n in items]


def _stock_payload(s: dict) -> dict:
    q: Quote = s["quote"]
    t: Technicals = s["tech"]
    r = lambda v, d=2: None if v is None else round(float(v), d)
    return {
        "symbol": q.symbol, "market": q.market, "name": q.name, "group": s["item"].get("grp"),
        "price": r(q.price), "pct_change": r(q.pct_change), "volume": r(q.volume, 0),
        "price_kind": q.price_kind, "session_date": q.session_date, "stale": is_stale(q.session_date) if q.session_date else True,
        "data_error": q.error or None,
        "technicals": {"pct_5d": r(t.pct_5d), "pct_20d": r(t.pct_20d), "ma20": r(t.ma20), "ma50": r(t.ma50),
                       "rsi14": r(t.rsi14, 1), "vol_vs_avg20": r(t.vol_ratio), "trend": t.trend,
                       "anomalies": t.anomalies},
        "events": [{"date": ev.date, "title": ev.title} for ev in s["events"]],
        "news": _news_payload(s["news"]),
    }


# ---- daily report --------------------------------------------------------------------------------------------------
async def build_daily(chat_id: int, items: list[dict]) -> tuple[str, dict]:
    """Returns (Telegram HTML, raw data for the archive)."""
    started = datetime.now(settings.timezone)
    sem = asyncio.Semaphore(6)
    markets = {i["market"] for i in items} or {"VN"}

    stocks_task = asyncio.gather(*(gather_stock(i, sem) for i in items))
    vn_idx_task = _thread(vn.indices, sem=sem)
    gl_idx_task = _thread(us.indices, sem=sem)
    macro_task = _thread(news.macro_news, markets, sem=sem)
    stocks, vn_idx, gl_idx, macro = await asyncio.gather(stocks_task, vn_idx_task, gl_idx_task, macro_task)

    # Give every news item a short id the AI can cite.
    by_id: dict[str, NewsItem] = {}
    for k, n in enumerate(macro, 1):
        n.id = f"M{k}"
        by_id[n.id] = n
    k = 0
    for s in stocks:
        for n in s["news"]:
            k += 1
            n.id = f"N{k}"
            by_id[n.id] = n

    stock_payloads = [_stock_payload(s) for s in stocks]
    news_ai, news_models = await analyst.analyze_news(stock_payloads)
    for p in stock_payloads:
        p["news_assessment"] = {"sentiment": (news_ai.get(p["symbol"]) or {}).get("sentiment"),
                                "summary": (news_ai.get(p["symbol"]) or {}).get("summary")}
    context = {
        "report_date": started.date().isoformat(),
        "generated_at": started.strftime("%Y-%m-%d %H:%M"),
        "vn_indices": [{"name": i.name, "close": i.close and round(i.close, 2), "change": i.change and round(i.change, 2),
                        "pct_change": i.pct_change and round(i.pct_change, 2), "session_date": i.session_date,
                        "advances": i.extra.get("advances"), "declines": i.extra.get("declines")}
                       for i in vn_idx if not i.error],
        "global_indices": [{"name": i.name, "close": i.close and round(i.close, 2),
                            "pct_change": i.pct_change and round(i.pct_change, 2), "session_date": i.session_date}
                           for i in gl_idx if not i.error],
        "macro_news": _news_payload(macro),
        "stocks": stock_payloads,
    }
    ai, ai_model = await analyst.analyze_market(context)

    html_text = render_daily(started, items, stocks, vn_idx, gl_idx, macro, by_id, news_ai, ai,
                             sorted(set(news_models)) + ([ai_model] if ai_model else []))
    raw = {"context": context, "news_ai": news_ai, "ai": ai, "models": {"news": news_models, "analysis": ai_model}}
    return html_text, raw


def _cite(ids: list[str] | None, by_id: dict[str, NewsItem]) -> str:
    out = [link(by_id[i].url, by_id[i].source or i) for i in (ids or []) if i in by_id]
    return f" [{', '.join(out)}]" if out else ""


def _news_line(n: NewsItem, a: dict | None) -> str:
    when = n.published.astimezone(settings.timezone).strftime("%d/%m %H:%M") if n.published else ""
    line = f"  • {link(n.url, n.title)} <i>— {e(n.source)}, {when}</i>"
    if a:
        tag = IMPACT.get(a.get("impact"), "🟡 Chưa rõ")
        kind = KIND.get(a.get("kind"), "")
        line += f"\n     {tag}{' · ' + kind if kind else ''}{': ' + e(a.get('note')) if a.get('note') else ''}"
    return line


def _index_line(i: IndexQuote) -> str:
    if i.error or i.close is None:
        return f"• {e(i.name)}: ⚠️ không lấy được dữ liệu"
    extra = ""
    if i.extra.get("advances") is not None:
        extra = f" · ↑{i.extra['advances']:.0f} ↓{i.extra['declines']:.0f}"
    if i.extra.get("accumulatedVal"):
        extra += f" · GTGD {big(i.extra['accumulatedVal'])}"
    return (f"• <b>{e(i.name)}</b>: {num(i.close, 2)} ({pct(i.pct_change)}){extra}"
            f" <i>— {freshness(i)}, {link(i.source_url, i.source)}</i>")


def stock_block(s: dict, a: dict | None, detailed: bool = True) -> list[str]:
    q: Quote = s["quote"]
    t: Technicals = s["tech"]
    head = f"<b>{e(q.symbol)}</b>"
    if q.exchange:
        head += f" ({e(q.exchange)})"
    if q.error and q.price is None:
        return [head + f" ⚠️ Không thu thập được dữ liệu giá: {e(q.error)}"]
    lines = [f"{head} {price_str(q)} {pct(q.pct_change)} · KL {big(q.volume, q.market)}",
             f"  <i>{freshness(q)} — {link(q.source_url, q.source)}</i>"]
    tech = [f"Xu hướng: {e(t.trend)}"]
    if t.pct_5d is not None:
        tech.append(f"5 phiên {t.pct_5d:+.1f}%".replace(".", ","))
    if t.pct_20d is not None:
        tech.append(f"20 phiên {t.pct_20d:+.1f}%".replace(".", ","))
    if t.rsi14 is not None:
        tech.append(f"RSI14 {t.rsi14:.0f}")
    if t.vol_ratio is not None:
        tech.append(f"KL/TB20 {t.vol_ratio:.1f}x".replace(".", ","))
    lines.append("  " + " · ".join(tech))
    for an in t.anomalies:
        lines.append(f"  ⚡ {e(an)}")
    note = s["item"].get("note")
    if note:
        lines.append(f"  📝 Ghi chú: {e(note)}")
    if not detailed:
        return lines
    assess = {x["id"]: x for x in (a or {}).get("news", []) if isinstance(x, dict) and "id" in x}
    if s["news"]:
        lines.append("  📰 Tin mới nhất:")
        lines += [_news_line(n, assess.get(n.id)) for n in s["news"]]
        if a and a.get("summary"):
            lines.append(f"  🧠 Đánh giá ({SENT.get(a.get('sentiment'), '')}): {e(a['summary'])}")
        elif a is None:
            lines.append("  🧠 <i>Chưa có đánh giá AI cho tin của mã này.</i>")
    else:
        lines.append(f"  📰 Không tìm thấy tin mới trong {settings.news_max_age_days} ngày qua.")
    return lines


def render_daily(started, items, stocks, vn_idx, gl_idx, macro, by_id, news_ai, ai, models) -> str:
    L: list[str] = [
        f"📊 <b>BÁO CÁO CHỨNG KHOÁN — {started.strftime('%d/%m/%Y')}</b>",
        f"<i>Tạo lúc {started.strftime('%H:%M')} ({settings.timezone.key}). Giá ghi rõ loại: trong phiên / trễ / "
        f"đóng cửa, kèm phiên và nguồn.</i>",
        "",
        "<b>A. TỔNG QUAN THỊ TRƯỜNG</b>",
        "🇻🇳 <u>Việt Nam</u>",
        *[_index_line(i) for i in vn_idx],
        "🌎 <u>Quốc tế</u>",
        *[_index_line(i) for i in gl_idx],
    ]
    if ai and ai.get("market_overview", {}).get("text"):
        mo = ai["market_overview"]
        L += ["", f"🧠 {e(mo['text'])}{_cite(mo.get('ids'), by_id)}"]
    L += ["", "📌 <u>Sự kiện kinh tế đáng chú ý</u>"]
    macro_rows = [x for x in (ai or {}).get("macro_events") or [] if x and x.get("text")]
    if macro_rows:
        L += [f"• {e(x.get('text'))}{_cite(x.get('ids'), by_id)}" for x in macro_rows]
    else:
        L += [f"• {link(n.url, n.title)} <i>— {e(n.source)}</i>" for n in macro[:6]] or ["• Không thu thập được tin vĩ mô."]

    L += ["", "<b>B. DANH SÁCH CỔ PHIẾU THEO DÕI</b>"]
    if not stocks:
        L.append("Danh sách trống. Thêm mã bằng /add FPT hoặc /add NVDA.")
    groups: dict[str, list[dict]] = {}
    for s in stocks:
        groups.setdefault(s["item"].get("grp") or "Chung", []).append(s)
    for g, ss in groups.items():
        L += ["", f"📁 <b>{e(g)}</b>"]
        for s in ss:
            L += stock_block(s, news_ai.get(s["quote"].symbol)) + [""]

    L += ["<b>C. PHÂN TÍCH AI</b>"]
    if ai:
        def section(title, rows, fmt):
            nonlocal L
            rows = [r for r in (rows or []) if r]
            if rows:
                L += [title] + [fmt(r) for r in rows]
        section("🟢 <u>Tin tích cực</u>", ai.get("positive"),
                lambda r: f"• <b>{e(r.get('symbol'))}</b>: {e(r.get('reason'))}{_cite(r.get('ids'), by_id)}")
        section("🔴 <u>Tin tiêu cực</u>", ai.get("negative"),
                lambda r: f"• <b>{e(r.get('symbol'))}</b>: {e(r.get('reason'))}{_cite(r.get('ids'), by_id)}")
    unusual = [(s["quote"].symbol, an) for s in stocks for an in s["tech"].anomalies]
    if unusual:
        L += ["⚡ <u>Biến động bất thường</u> (tính từ dữ liệu giá/khối lượng)"]
        L += [f"• <b>{e(sym)}</b>: {e(an)}" for sym, an in unusual]
    if ai:
        extra_unusual = [r for r in ai.get("unusual") or [] if r and r.get("reason")]
        if extra_unusual and not unusual:
            L += ["⚡ <u>Diễn biến kỹ thuật đáng chú ý</u> (AI đọc từ chỉ báo; không có biến động vượt ngưỡng)"]
            L += [f"• <b>{e(r.get('symbol'))}</b>: {e(r.get('reason'))}" for r in extra_unusual]
        section("💡 <u>Cơ hội đáng chú ý</u>", ai.get("opportunities"),
                lambda r: f"• {e(r.get('text'))}{_cite(r.get('ids'), by_id)}")
        section("⚠️ <u>Rủi ro đáng chú ý</u>", ai.get("risks"),
                lambda r: f"• {e(r.get('text'))}{_cite(r.get('ids'), by_id)}")
        if ai.get("short_term_outlook"):
            L += ["📈 <u>Nhận định xu hướng ngắn hạn</u> (nhận định, không phải dữ kiện)", e(ai["short_term_outlook"])]
    else:
        L.append("⚠️ Không có phân tích AI hôm nay: tất cả model miễn phí đều không phản hồi. "
                 "Số liệu và tin tức ở trên vẫn do bot thu thập trực tiếp từ nguồn.")

    L += ["", "<b>D. SỰ KIỆN SẮP TỚI</b>"]
    evs: list[Event] = sorted((ev for s in stocks for ev in s["events"]), key=lambda x: x.date)
    if evs:
        L += [f"• {ddmm(ev.date)} — <b>{e(ev.symbol)}</b>: {e(ev.title)} <i>({link(ev.source_url, ev.source)})</i>"
              for ev in evs]
    else:
        L.append("• Không có lịch sự kiện doanh nghiệp nào trong 45 ngày tới từ nguồn dữ liệu.")
    if ai and ai.get("upcoming"):
        L += ["🔭 <u>Cần theo dõi các phiên tới</u>"]
        L += [f"• {e(x.get('text'))}{_cite(x.get('ids'), by_id)}" for x in ai["upcoming"] if x.get("text")]

    L += ["", "<b>E. TỔNG KẾT</b>"]
    if ai:
        if ai.get("key_takeaways"):
            L += ["🔑 <u>Quan trọng nhất hôm nay</u>"] + [f"• {e(x)}" for x in ai["key_takeaways"] if x]
        if ai.get("watch_symbols"):
            L += ["👀 <u>Mã cần chú ý</u>"] + [f"• <b>{e(x.get('symbol'))}</b>: {e(x.get('why'))}"
                                             for x in ai["watch_symbols"] if x]
        if ai.get("watch_risks"):
            L += ["🚨 <u>Rủi ro cần quan sát</u>"] + [f"• {e(x)}" for x in ai["watch_risks"] if x]
    else:
        movers = sorted((s for s in stocks if s["quote"].pct_change is not None),
                        key=lambda s: abs(s["quote"].pct_change), reverse=True)[:3]
        if movers:
            L += ["Biến động mạnh nhất: " + ", ".join(f"{s['quote'].symbol} {pct(s['quote'].pct_change)}" for s in movers)]
    L += ["", f"<i>🤖 Model AI đã dùng: {e(', '.join(models)) if models else 'không có'}</i>", DISCLAIMER]
    return "\n".join(L)


# ---- single stock and research -------------------------------------------------------------------------------------
async def stock_view(raw: str, item: dict | None = None) -> str:
    sym, mk, name = await asyncio.to_thread(market.resolve, raw)
    item = item or {"symbol": sym, "market": mk, "name": name}
    s = await gather_stock(item, asyncio.Semaphore(4), with_fundamentals=True)
    k = 0
    for n in s["news"]:
        k += 1
        n.id = f"N{k}"
    news_ai, _ = await analyst.analyze_news([_stock_payload(s)])
    L = [f"🔎 <b>{e(sym)}</b> — {e(s['quote'].name or name)}"]
    L += stock_block(s, news_ai.get(sym))
    L += fundamentals_lines(s["fund"], mk)
    if s["events"]:
        L += ["📅 Sự kiện sắp tới:"] + [f"  • {ddmm(ev.date)}: {e(ev.title)}" for ev in s["events"]]
    L += ["", DISCLAIMER]
    return "\n".join(L)


def fundamentals_lines(f: Fundamentals | None, mk: str) -> list[str]:
    if not f:
        return []
    if f.error and not f.ratios:
        return [f"📑 ⚠️ Không lấy được số liệu tài chính: {e(f.error)}"]
    L = [f"📑 Chỉ số tài chính <i>({link(f.source_url, f.source)})</i>:"]
    for k, (v, d) in f.ratios.items():
        if k == "Vốn hóa":
            vs = big(v, mk) + (" ₫" if mk == "VN" else "")
        elif k in ("ROE", "Tỷ suất cổ tức"):
            vs = f"{num(v * 100, 1)}%"
        elif k.startswith("EPS"):
            vs = num(v) + (" ₫" if mk == "VN" else "")
        else:
            vs = num(v, 2)
        L.append(f"  • {e(k)}: {vs} <i>({ddmm(d)})</i>")
    if f.quarters:
        L.append("  Kết quả kinh doanh theo quý (doanh thu / LNST công ty mẹ / EPS):")
        for qq in f.quarters[:4]:
            L.append(f"  • {ddmm(qq['period'])}: {big(qq.get('revenue'), mk)} / {big(qq.get('net_income'), mk)} / "
                     f"{num(qq.get('eps') or None, 0 if mk == 'VN' else 2)}")
    return L


async def research(raw: str) -> str:
    sym, mk, name = await asyncio.to_thread(market.resolve, raw)
    s = await gather_stock({"symbol": sym, "market": mk, "name": name}, asyncio.Semaphore(4), with_fundamentals=True)
    # Research looks further back than the daily report.
    more = await asyncio.to_thread(news.stock_news, sym, mk, s["quote"].name or name, 12, 14)
    s["news"] = news.dedupe(s["news"] + more)[:12]
    for k, n in enumerate(s["news"], 1):
        n.id = f"N{k}"
    by_id = {n.id: n for n in s["news"]}
    f: Fundamentals = s["fund"]
    ctx = _stock_payload(s)
    # Figures go to the AI already written the way the reader sees them, so it quotes them as is.
    ratios = {}
    for k, (v, d) in f.ratios.items():
        if k == "Vốn hóa":
            ratios[k] = big(v, mk) + (" đồng" if mk == "VN" else " USD")
        elif k in ("ROE", "Tỷ suất cổ tức"):
            ratios[k] = f"{v * 100:.1f}%"
        else:
            ratios[k] = f"{v:.2f}"
        ratios[k] += f" (ngày {d})"
    unit = " đồng" if mk == "VN" else " USD"
    quarters = [{"quý kết thúc": qq["period"],
                 "doanh thu": big(qq.get("revenue"), mk) + unit if qq.get("revenue") else "không có",
                 "LNST công ty mẹ": big(qq.get("net_income"), mk) + unit if qq.get("net_income") else "không có",
                 "EPS": qq.get("eps") or "không có"} for qq in f.quarters]
    ctx["fundamentals"] = {"ratios": ratios, "quarters": quarters}
    d, model = await analyst.research_company(ctx)
    L = [f"🧪 <b>NGHIÊN CỨU {e(sym)}</b> — {e(s['quote'].name or name)}"]
    L += stock_block(s, None, detailed=False)
    L += fundamentals_lines(f, mk)
    if not d:
        L += ["", "⚠️ Tất cả model AI miễn phí đều không phản hồi. Tin tức thu thập được:"]
        L += [_news_line(n, None) for n in s["news"]]
        return "\n".join(L + ["", DISCLAIMER])
    assess = {x["id"]: x for x in d.get("news", []) if isinstance(x, dict) and "id" in x}
    L += ["", f"🧠 <b>Tổng quan</b>: {e(d.get('summary'))}"]
    if s["news"]:
        L += ["", "📰 <b>Tin tức và tác động</b>"] + [_news_line(n, assess.get(n.id)) for n in s["news"]]
    else:
        L += ["", "📰 Không tìm thấy tin trong 14 ngày qua."]
    if d.get("financials"):
        L += ["", f"📑 <b>Tài chính</b>: {e(d['financials'])}"]
    for title, key in (("🟢 <b>Điểm tích cực</b>", "positives"), ("🔴 <b>Điểm tiêu cực</b>", "negatives")):
        rows = [r for r in d.get(key) or [] if r and r.get("text")]
        if rows:
            L += ["", title] + [f"• {e(r['text'])}{_cite(r.get('ids'), by_id)}" for r in rows]
    if d.get("watch"):
        L += ["", "👀 <b>Cần theo dõi</b>"] + [f"• {e(x)}" for x in d["watch"] if x]
    if d.get("outlook"):
        L += ["", f"📈 <b>Nhận định ngắn hạn</b> (nhận định): {e(d['outlook'])}"]
    L += ["", f"<i>🤖 Model: {e(model)}</i>", DISCLAIMER]
    return "\n".join(L)


def archive(chat_id: int, report_date: str, html_text: str, raw: dict) -> None:
    """Also keep each report as files, so it can be read without the bot."""
    settings.ensure_dirs()
    base = settings.reports_dir / f"{report_date}_{chat_id}"
    base.with_suffix(".html").write_text(html_text, encoding="utf-8")
    base.with_suffix(".json").write_text(json.dumps(raw, ensure_ascii=False, indent=1, default=str), encoding="utf-8")
