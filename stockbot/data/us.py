"""US and other global symbols from Yahoo Finance (yfinance)."""
from __future__ import annotations

import logging
from datetime import date, datetime, timedelta, timezone

import yfinance as yf

from .types import CLOSE, DELAYED, Bar, Event, Fundamentals, IndexQuote, NewsItem, Quote

log = logging.getLogger(__name__)
PAGE = "https://finance.yahoo.com/quote/{}"
GLOBAL_INDICES = {"^GSPC": "S&P 500", "^IXIC": "Nasdaq Composite", "^NDX": "Nasdaq 100", "^DJI": "Dow Jones", "^N225": "Nikkei 225",
                  "^HSI": "Hang Seng", "DX-Y.NYB": "USD Index", "GC=F": "Vàng (USD/oz)", "CL=F": "Dầu WTI"}


def exists(symbol: str) -> bool:
    try:
        return not yf.Ticker(symbol).history(period="5d").empty
    except Exception:
        return False


def _bars(hist) -> list[Bar]:
    return [Bar(i.strftime("%Y-%m-%d"), r.Open, r.High, r.Low, r.Close, r.Volume) for i, r in hist.iterrows()]


def quote(symbol: str) -> Quote:
    q = Quote(symbol=symbol, market="US", source="Yahoo Finance", source_url=PAGE.format(symbol))
    try:
        t = yf.Ticker(symbol)
        hist = t.history(period="3mo", auto_adjust=False)
        if hist.empty:
            q.error = "Yahoo Finance không có dữ liệu cho mã này"
            return q
        q.history = _bars(hist)
        info = {}
        try:
            info = t.info or {}
        except Exception as e:
            log.info("yfinance info %s: %s", symbol, e)
        q.name = info.get("longName") or info.get("shortName") or ""
        q.exchange = info.get("exchange", "")
        q.currency = info.get("currency", "USD")
        state = info.get("marketState", "CLOSED")
        if state == "REGULAR" and info.get("regularMarketPrice"):
            q.price = float(info["regularMarketPrice"])
            q.change = float(info.get("regularMarketChange") or 0)
            q.pct_change = float(info.get("regularMarketChangePercent") or 0)
            q.volume = float(info.get("regularMarketVolume") or 0)
            ts = info.get("regularMarketTime")
            q.as_of = datetime.fromtimestamp(ts, timezone.utc) if ts else datetime.now(timezone.utc)
            q.session_date = q.as_of.date().isoformat()
            q.price_kind = DELAYED  # Yahoo may delay quotes; never call them real time
        else:
            last, prev = q.history[-1], q.history[-2] if len(q.history) > 1 else None
            q.price = float(last.close)
            q.change = float(last.close - prev.close) if prev else None
            q.pct_change = float((last.close / prev.close - 1) * 100) if prev else None
            q.volume = float(last.volume)
            q.session_date = last.date
            q.as_of = hist.index[-1].to_pydatetime()
            q.price_kind = CLOSE
        q.extra["info"] = {k: info.get(k) for k in ("sector", "industry", "marketCap", "trailingPE", "forwardPE",
                                                     "priceToBook", "returnOnEquity", "dividendYield", "beta")}
    except Exception as e:
        q.error = f"Yahoo Finance: {e}"
        log.warning("yfinance quote %s failed: %s", symbol, e)
    return q


def indices() -> list[IndexQuote]:
    out = []
    for code, name in GLOBAL_INDICES.items():
        try:
            h = yf.Ticker(code).history(period="7d")
            last, prev = h.iloc[-1], h.iloc[-2]
            out.append(IndexQuote(code, name, float(last.Close), float(last.Close - prev.Close),
                                  float((last.Close / prev.Close - 1) * 100), h.index[-1].strftime("%Y-%m-%d"),
                                  CLOSE, "Yahoo Finance", PAGE.format(code)))
        except Exception as e:
            out.append(IndexQuote(code, name, None, None, None, "", CLOSE, "Yahoo Finance", PAGE.format(code), error=str(e)))
    return out


def fundamentals(symbol: str, q: Quote | None = None) -> Fundamentals:
    f = Fundamentals(symbol=symbol, source="Yahoo Finance", source_url=PAGE.format(symbol) + "/financials")
    try:
        t = yf.Ticker(symbol)
        info = (q.extra.get("info") if q else None) or t.info or {}
        today = date.today().isoformat()
        for k, label in (("marketCap", "Vốn hóa"), ("trailingPE", "P/E"), ("forwardPE", "P/E dự phóng"),
                         ("priceToBook", "P/B"), ("returnOnEquity", "ROE"), ("dividendYield", "Tỷ suất cổ tức"),
                         ("beta", "Beta")):
            if info.get(k) is not None:
                v = float(info[k])
                if k == "dividendYield" and v > 0.25:  # yfinance gives this one in percent
                    v /= 100
                f.ratios[label] = (v, today)
        qi = t.quarterly_income_stmt
        if qi is not None and not qi.empty:
            for col in list(qi.columns)[:5]:
                row = {"period": col.strftime("%Y-%m-%d")}
                for key, names in (("revenue", ["Total Revenue"]), ("net_income", ["Net Income"]),
                                   ("eps", ["Diluted EPS", "Basic EPS"])):
                    for n in names:
                        if n in qi.index and qi.loc[n, col] == qi.loc[n, col]:  # not NaN
                            row[key] = float(qi.loc[n, col])
                            break
                f.quarters.append(row)
    except Exception as e:
        f.error = str(e)
    return f


def events(symbol: str, days_ahead: int = 45) -> list[Event]:
    out = []
    try:
        cal = yf.Ticker(symbol).calendar or {}
        today = date.today()
        for d in cal.get("Earnings Date", []) or []:
            if today <= d <= today + timedelta(days=days_ahead):
                est = cal.get("Earnings Average")
                out.append(Event(symbol, d.isoformat(), "Công bố KQKD" + (f" (EPS dự báo TB {est:.2f})" if est else ""),
                                 "Yahoo Finance", PAGE.format(symbol)))
        for key, label in (("Ex-Dividend Date", "Ngày GDKHQ cổ tức"), ("Dividend Date", "Ngày trả cổ tức")):
            d = cal.get(key)
            if d and today <= d <= today + timedelta(days=days_ahead):
                out.append(Event(symbol, d.isoformat(), label, "Yahoo Finance", PAGE.format(symbol)))
    except Exception as e:
        log.info("yfinance calendar %s: %s", symbol, e)
    return out


def news(symbol: str, limit: int = 8) -> list[NewsItem]:
    out = []
    try:
        for n in (yf.Ticker(symbol).news or [])[:limit]:
            c = n.get("content", n)
            url = (c.get("canonicalUrl") or {}).get("url") or (c.get("clickThroughUrl") or {}).get("url") or c.get("link")
            if not url or not c.get("title"):
                continue
            pub = c.get("pubDate") or c.get("displayTime")
            out.append(NewsItem(
                title=c["title"], url=url, source=(c.get("provider") or {}).get("displayName", "Yahoo Finance"),
                published=datetime.fromisoformat(pub.replace("Z", "+00:00")) if pub else None,
                summary=(c.get("summary") or "")[:400], symbols=[symbol],
            ))
    except Exception as e:
        log.info("yfinance news %s: %s", symbol, e)
    return out
