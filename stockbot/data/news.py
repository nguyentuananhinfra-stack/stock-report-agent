"""News from public RSS feeds. Every item keeps its source and link so the reader can check it."""
from __future__ import annotations

import html
import logging
import re
import urllib.parse
from datetime import datetime, timedelta, timezone

import feedparser
import httpx

from ..config import settings
from .types import NewsItem

log = logging.getLogger(__name__)
H = {"User-Agent": "Mozilla/5.0 (StockBot)"}

MACRO_FEEDS_VN = {
    "CafeF – Chứng khoán": "https://cafef.vn/thi-truong-chung-khoan.rss",
    "CafeF – Vĩ mô": "https://cafef.vn/vi-mo-dau-tu.rss",
    "VnExpress – Kinh doanh": "https://vnexpress.net/rss/kinh-doanh.rss",
    "Vietstock – Chứng khoán": "https://vietstock.vn/830/chung-khoan/co-phieu.rss",
}
MACRO_QUERIES_VN = ["chứng khoán VN-Index", "lãi suất tỷ giá ngân hàng nhà nước", "kinh tế vĩ mô Việt Nam"]
MACRO_QUERIES_US = ["stock market Fed", "Wall Street stocks"]


def _clean(s: str) -> str:
    return re.sub(r"\s+", " ", html.unescape(re.sub(r"<[^>]+>", " ", s or ""))).strip()


def _parse_feed(url: str, source_name: str | None = None) -> list[NewsItem]:
    try:
        r = httpx.get(url, headers=H, timeout=20, follow_redirects=True)
        r.raise_for_status()
    except httpx.HTTPError as e:
        log.warning("Feed %s failed: %s", url, e)
        return []
    feed = feedparser.parse(r.content)
    items = []
    for e in feed.entries:
        pub = None
        if e.get("published_parsed"):
            pub = datetime(*e.published_parsed[:6], tzinfo=timezone.utc)
        src = source_name or (e.get("source") or {}).get("title") or feed.feed.get("title", "")
        title = _clean(e.get("title", ""))
        # Google News appends " - Source" to titles.
        if src and title.endswith(" - " + src):
            title = title[: -len(src) - 3]
        if title and e.get("link"):
            items.append(NewsItem(title=title, url=e.link, source=src, published=pub,
                                  summary=_clean(e.get("summary", ""))[:300]))
    return items


def google_news(query: str, lang: str = "vi") -> list[NewsItem]:
    region = {"vi": "hl=vi&gl=VN&ceid=VN:vi", "en": "hl=en-US&gl=US&ceid=US:en"}[lang]
    url = f"https://news.google.com/rss/search?q={urllib.parse.quote(query)}&{region}"
    return _parse_feed(url)


def _recent(items: list[NewsItem], max_age_days: int) -> list[NewsItem]:
    cutoff = datetime.now(timezone.utc) - timedelta(days=max_age_days)
    fresh = [i for i in items if i.published and i.published >= cutoff]
    return sorted(fresh, key=lambda i: i.published, reverse=True)


def dedupe(items: list[NewsItem]) -> list[NewsItem]:
    seen, out = set(), []
    for i in items:
        key = re.sub(r"[^\w]", "", i.title.lower())[:70]
        if key in seen or i.url in seen:
            continue
        seen.update({key, i.url})
        out.append(i)
    return out


def stock_news(symbol: str, market: str, company: str = "", limit: int | None = None,
               max_age_days: int | None = None) -> list[NewsItem]:
    limit = limit or settings.news_per_stock
    age = max_age_days or settings.news_max_age_days
    if market == "VN":
        items = google_news(f"cổ phiếu {symbol}") + google_news(f'"{symbol}" chứng khoán')
        # Keep items that really mention the symbol (Google also returns loose matches).
        pat = re.compile(rf"\b{re.escape(symbol)}\b", re.I)
        items = [i for i in items if pat.search(i.title) or pat.search(i.summary)]
    else:
        from . import us
        items = us.news(symbol) + google_news(f"{symbol} stock {company}".strip(), "en")
    for i in items:
        i.symbols = [symbol]
    return dedupe(_recent(items, age))[:limit]


def macro_news(markets: set[str], limit: int = 12) -> list[NewsItem]:
    items: list[NewsItem] = []
    if "VN" in markets or not markets:
        # Market-focused searches first, broad business feeds after.
        for q in MACRO_QUERIES_VN:
            items += google_news(q)[:8]
        for name, url in MACRO_FEEDS_VN.items():
            items += _parse_feed(url, name)[:10]
    if "US" in markets:
        for q in MACRO_QUERIES_US:
            items += google_news(q, "en")[:10]
    fresh = dedupe([i for i in items if i in _recent(items, 2)])  # keep the order above, drop old items
    return fresh[:limit * 2]
