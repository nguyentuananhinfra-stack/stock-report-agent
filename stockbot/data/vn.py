"""Vietnamese market (HOSE, HNX, UPCoM) from public APIs.

- VNDirect finfo (api-finfo.vndirect.com.vn): daily prices, indices, ratios, financial statements, corporate events.
- SSI iBoard (iboard-query.ssi.com.vn): the in-session price board.
"""
from __future__ import annotations

import logging
from datetime import date, datetime, time as dtime, timedelta

import httpx

from ..config import settings
from .types import CLOSE, REALTIME, Bar, Event, Fundamentals, IndexQuote, Quote

log = logging.getLogger(__name__)
VND = "https://api-finfo.vndirect.com.vn/v4"
SSI = "https://iboard-query.ssi.com.vn"
H = {"User-Agent": "Mozilla/5.0 (StockBot)", "Accept": "application/json"}
INDEX_NAMES = {"VNINDEX": "VN-Index", "VN30": "VN30", "HNX": "HNX-Index", "UPCOM": "UPCoM-Index"}
VND_PAGE = "https://dstock.vndirect.com.vn/tong-quan/{}"
SSI_PAGE = "https://iboard.ssi.com.vn/"


def _get(client: httpx.Client, url: str, params: dict | None = None) -> dict:
    r = client.get(url, params=params, headers=H, timeout=20)
    r.raise_for_status()
    return r.json()


def in_session(now: datetime | None = None) -> bool:
    now = now or datetime.now(settings.timezone)
    if now.weekday() >= 5:
        return False
    t = now.time()
    return dtime(9, 0) <= t <= dtime(11, 30) or dtime(13, 0) <= t <= dtime(14, 46)


def lookup(symbol: str) -> dict | None:
    with httpx.Client() as c:
        try:
            d = _get(c, f"{VND}/stocks", {"q": f"code:{symbol}"}).get("data", [])
        except httpx.HTTPError as e:
            log.warning("VN lookup %s failed: %s", symbol, e)
            return None
    return d[0] if d else None


def _bars(c: httpx.Client, symbol: str, n: int = 60) -> list[Bar]:
    rows = _get(c, f"{VND}/stock_prices", {"sort": "date", "q": f"code:{symbol}", "size": n}).get("data", [])
    bars = [Bar(r["date"], r["adOpen"], r["adHigh"], r["adLow"], r["adClose"], r.get("nmVolume") or 0) for r in rows]
    return sorted(bars, key=lambda b: b.date)


def quote(symbol: str) -> Quote:
    q = Quote(symbol=symbol, market="VN", currency="VND", source="VNDirect", source_url=VND_PAGE.format(symbol))
    with httpx.Client() as c:
        try:
            rows = _get(c, f"{VND}/stock_prices", {"sort": "date", "q": f"code:{symbol}", "size": 1}).get("data", [])
            info = lookup(symbol) or {}
            q.name = info.get("companyName", "")
            q.exchange = info.get("floor", "")
            q.history = _bars(c, symbol)
            if rows:
                r = rows[0]
                # VNDirect prices are in thousand VND.
                q.price, q.change, q.pct_change = r["close"] * 1000, r["change"] * 1000, r["pctChange"]
                q.volume, q.value = r.get("nmVolume"), r.get("nmValue")
                q.session_date = r["date"]
                q.as_of = datetime.fromisoformat(f"{r['date']}T{r.get('time') or '15:00:00'}").replace(tzinfo=settings.timezone)
                q.price_kind = CLOSE
        except (httpx.HTTPError, KeyError, ValueError) as e:
            q.error = f"VNDirect: {e}"
            log.warning("VNDirect quote %s failed: %s", symbol, e)

        # During the session the SSI board is fresher than VNDirect's end-of-day row.
        try:
            d = _get(c, f"{SSI}/stock/{symbol}").get("data") or {}
            today = datetime.now(settings.timezone).strftime("%Y%m%d")
            if d.get("matchedPrice") and d.get("tradingDate") == today and in_session():
                q.price = float(d["matchedPrice"])
                q.change = float(d.get("priceChange") or 0)
                q.pct_change = float(d.get("priceChangePercent") or 0)
                q.volume = float(d.get("nmTotalTradedQty") or 0)
                q.value = float(d.get("nmTotalTradedValue") or 0)
                q.price_kind = REALTIME
                q.session_date = datetime.now(settings.timezone).date().isoformat()
                q.as_of = datetime.now(settings.timezone)
                q.source, q.source_url = "SSI iBoard", SSI_PAGE
                q.error = ""
            if d:
                q.name = q.name or d.get("companyNameVi", "")
                q.extra.update({
                    "ceiling": d.get("ceiling"), "floor": d.get("floor"), "ref": d.get("refPrice"),
                    "foreign_buy_value": d.get("buyForeignValue"), "foreign_sell_value": d.get("sellForeignValue"),
                    "foreign_date": d.get("tradingDate"),
                })
        except (httpx.HTTPError, ValueError) as e:
            log.info("SSI board %s unavailable: %s", symbol, e)
    if q.price is None and not q.error:
        q.error = "Không có dữ liệu giá"
    return q


def indices(codes=("VNINDEX", "VN30", "HNX", "UPCOM")) -> list[IndexQuote]:
    out = []
    with httpx.Client() as c:
        for code in codes:
            try:
                r = _get(c, f"{VND}/vnmarket_prices", {"sort": "date:desc", "q": f"code:{code}", "size": 1})["data"][0]
                out.append(IndexQuote(
                    code=code, name=INDEX_NAMES.get(code, code), close=r["close"], change=r["change"],
                    pct_change=r["pctChange"], session_date=r["date"], price_kind=CLOSE, source="VNDirect",
                    source_url="https://dstock.vndirect.com.vn/",
                    extra={k: r.get(k) for k in ("accumulatedVal", "accumulatedVol", "advances", "declines", "noChange")},
                ))
            except (httpx.HTTPError, KeyError, IndexError, ValueError) as e:
                out.append(IndexQuote(code, INDEX_NAMES.get(code, code), None, None, None, "", CLOSE, "VNDirect", "",
                                      error=str(e)))
    return out


RATIOS = {
    "MARKETCAP": "Vốn hóa", "PRICE_TO_EARNINGS": "P/E", "PRICE_TO_BOOK": "P/B", "ROAE_TR_AVG5Q": "ROE",
    "EPS_TR": "EPS (4 quý)", "DIVIDEND_YIELD": "Tỷ suất cổ tức", "BETA": "Beta",
}
# Income statement items (modelType 2) in VNDirect's financial models.
ITEMS = {21001: "revenue", 23000: "net_income", 23001: "eps"}


def fundamentals(symbol: str) -> Fundamentals:
    f = Fundamentals(symbol=symbol, source="VNDirect", source_url=VND_PAGE.format(symbol))
    since = (date.today() - timedelta(days=400)).isoformat()
    with httpx.Client() as c:
        try:
            rows = _get(c, f"{VND}/ratios/latest", {
                "order": "reportDate", "filter": "ratioCode:" + ",".join(RATIOS),
                "where": f"code:{symbol}~reportDate:gt:{since}", "fields": "ratioCode,value,reportDate",
            }).get("data", [])
            for r in rows:
                f.ratios[RATIOS[r["ratioCode"]]] = (r["value"], r["reportDate"])
            rows = _get(c, f"{VND}/financial_statements", {
                "q": f"code:{symbol}~reportType:QUARTER~modelType:2~itemCode:" + ",".join(map(str, ITEMS)),
                "sort": "fiscalDate:desc", "size": 40,
            }).get("data", [])
            by_period: dict[str, dict] = {}
            for r in rows:
                p = by_period.setdefault(r["fiscalDate"], {"period": r["fiscalDate"]})
                p[ITEMS[int(r["itemCode"])]] = r["numericValue"]
            f.quarters = sorted(by_period.values(), key=lambda x: x["period"], reverse=True)[:5]
        except (httpx.HTTPError, KeyError, ValueError) as e:
            f.error = str(e)
    return f


def events(symbol: str, days_ahead: int = 45) -> list[Event]:
    today = date.today()
    out = []
    with httpx.Client() as c:
        try:
            rows = _get(c, f"{VND}/events", {
                "q": f"code:{symbol}~locale:VN~effectiveDate:gte:{today.isoformat()}",
                "sort": "effectiveDate:asc", "size": 20,
            }).get("data", [])
        except httpx.HTTPError as e:
            log.info("VN events %s: %s", symbol, e)
            return out
    for r in rows:
        d = r.get("effectiveDate") or r.get("registerStartDate") or ""
        try:
            if not d or date.fromisoformat(d) > today + timedelta(days=days_ahead):
                continue
        except ValueError:
            continue
        title = r.get("typeDesc") or r.get("type") or "Sự kiện"
        if r.get("note"):
            title += f" — {r['note']}"
        out.append(Event(symbol, d, title, "VNDirect", VND_PAGE.format(symbol)))
    return out
