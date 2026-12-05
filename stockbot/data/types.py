"""Data shared by the collectors. Every figure carries where and when it came from."""
from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime

# How fresh a price is. Shown next to every price in the report.
REALTIME = "realtime"      # in-session price from a live board
DELAYED = "delayed"        # in-session price that the source publishes with a delay
CLOSE = "close"            # closing price of a finished session
PRICE_KIND_VI = {REALTIME: "giá trong phiên (gần thời gian thực)", DELAYED: "giá trễ", CLOSE: "giá đóng cửa"}


@dataclass
class Bar:
    date: str  # YYYY-MM-DD
    open: float
    high: float
    low: float
    close: float
    volume: float


@dataclass
class Quote:
    symbol: str
    market: str  # VN | US
    name: str = ""
    exchange: str = ""
    currency: str = ""
    price: float | None = None
    change: float | None = None
    pct_change: float | None = None
    volume: float | None = None
    value: float | None = None  # traded value
    price_kind: str = CLOSE
    as_of: datetime | None = None  # time of the price (exchange time)
    session_date: str = ""  # trading session the price belongs to
    source: str = ""
    source_url: str = ""
    history: list[Bar] = field(default_factory=list)
    extra: dict = field(default_factory=dict)  # foreign flows, ceiling/floor...
    error: str = ""


@dataclass
class IndexQuote:
    code: str
    name: str
    close: float | None
    change: float | None
    pct_change: float | None
    session_date: str
    price_kind: str
    source: str
    source_url: str
    extra: dict = field(default_factory=dict)
    error: str = ""


@dataclass
class Fundamentals:
    symbol: str
    ratios: dict[str, tuple[float, str]] = field(default_factory=dict)  # name -> (value, as-of date)
    quarters: list[dict] = field(default_factory=list)  # [{period, revenue, net_income, eps}]
    source: str = ""
    source_url: str = ""
    error: str = ""


@dataclass
class Event:
    symbol: str
    date: str
    title: str
    source: str
    source_url: str


@dataclass
class NewsItem:
    title: str
    url: str
    source: str
    published: datetime | None
    summary: str = ""
    symbols: list[str] = field(default_factory=list)
    id: str = ""  # short id the AI cites, e.g. N12
