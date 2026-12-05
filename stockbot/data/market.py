"""One entry point for any symbol, Vietnamese or global."""
from __future__ import annotations

import re

from . import us, vn
from .types import Event, Fundamentals, Quote


def parse_symbol(raw: str) -> tuple[str, str | None]:
    """'fpt' -> ('FPT', None); 'AAPL:US' -> ('AAPL', 'US'); 'VCB:VN' -> ('VCB', 'VN'); '^GSPC' -> ('^GSPC', 'US')."""
    s = raw.strip().upper()
    m = re.fullmatch(r"([A-Z0-9.^=\-]{1,15})(?::(VN|US))?", s)
    if not m:
        raise ValueError(f"Mã không hợp lệ: {raw}")
    sym, market = m.group(1), m.group(2)
    if market is None and any(c in sym for c in ".^=-"):
        market = "US"
    return sym, market


def _try_vn(sym: str) -> tuple[str, str, str] | None:
    info = vn.lookup(sym)
    if info and info.get("status", "listed") == "listed" and info.get("type", "STOCK") in ("STOCK", "ETF", "IFC"):
        return sym, "VN", info.get("companyName", "")
    return None


def _try_us(sym: str) -> tuple[str, str, str] | None:
    return (sym, "US", "") if us.exists(sym) else None


def resolve(raw: str) -> tuple[str, str, str]:
    """(symbol, market, name), checking that the symbol exists.

    Vietnamese stock codes have 3 characters, so those are looked up on HOSE/HNX/UPCoM first; longer codes
    (AAPL, NVDA, MSFT...) on Nasdaq/NYSE first. 'XYZ:VN' or 'XYZ:US' forces the market.
    """
    sym, market = parse_symbol(raw)
    if market == "VN":
        order = [_try_vn]
    elif market == "US":
        order = [_try_us]
    elif len(sym) == 3:
        order = [_try_vn, _try_us]
    else:
        order = [_try_us, _try_vn]
    for attempt in order:
        if found := attempt(sym):
            return found
    where = {"VN": "HOSE/HNX/UPCoM", "US": "Nasdaq/NYSE (Yahoo Finance)"}.get(market or "", "sàn Việt Nam hoặc Mỹ")
    raise LookupError(f"Không tìm thấy mã {sym} trên {where}")


def quote(symbol: str, market: str) -> Quote:
    return vn.quote(symbol) if market == "VN" else us.quote(symbol)


def fundamentals(symbol: str, market: str, q: Quote | None = None) -> Fundamentals:
    return vn.fundamentals(symbol) if market == "VN" else us.fundamentals(symbol, q)


def events(symbol: str, market: str) -> list[Event]:
    return vn.events(symbol) if market == "VN" else us.events(symbol)
