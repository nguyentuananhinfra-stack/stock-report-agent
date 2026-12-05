"""Price and volume figures computed from the price history. These come from code, never from the AI."""
from __future__ import annotations

from dataclasses import dataclass, field
from statistics import mean, pstdev

from ..data.types import Bar


@dataclass
class Technicals:
    pct_5d: float | None = None
    pct_20d: float | None = None
    ma20: float | None = None
    ma50: float | None = None
    rsi14: float | None = None
    vol_ratio: float | None = None  # last session volume / 20-session average
    trend: str = "không đủ dữ liệu"
    anomalies: list[str] = field(default_factory=list)


def _rsi(closes: list[float], n: int = 14) -> float | None:
    if len(closes) <= n:
        return None
    gains, losses = [], []
    for a, b in zip(closes[-n - 1:-1], closes[-n:]):
        d = b - a
        gains.append(max(d, 0))
        losses.append(max(-d, 0))
    ag, al = mean(gains), mean(losses)
    if al == 0:
        return 100.0
    return 100 - 100 / (1 + ag / al)


def compute(history: list[Bar], last_price: float | None = None, last_volume: float | None = None) -> Technicals:
    t = Technicals()
    if len(history) < 6:
        return t
    closes = [float(b.close) for b in history]
    vols = [float(b.volume) for b in history]
    price = float(last_price or closes[-1])
    # History closes may be in thousand VND while the quote is in VND: rescale if so.
    if closes[-1] and price / closes[-1] > 500:
        closes = [c * 1000 for c in closes]
    t.pct_5d = (price / closes[-6] - 1) * 100
    if len(closes) >= 21:
        t.pct_20d = (price / closes[-21] - 1) * 100
        t.ma20 = mean(closes[-20:])
    if len(closes) >= 50:
        t.ma50 = mean(closes[-50:])
    t.rsi14 = _rsi(closes)

    if len(vols) >= 21:
        avg = mean(vols[-21:-1])
        lv = last_volume if last_volume is not None else vols[-1]
        if avg > 0:
            t.vol_ratio = lv / avg
    rets = [(b / a - 1) * 100 for a, b in zip(closes[:-1], closes[1:]) if a]
    if len(rets) >= 20:
        sd = pstdev(rets[-21:-1]) or 0
        last_ret = rets[-1]
        if sd and abs(last_ret) > 2.5 * sd and abs(last_ret) > 2:
            t.anomalies.append(f"Biến động giá {last_ret:+.1f}% (≈{abs(last_ret) / sd:.1f} lần độ lệch chuẩn 20 phiên)")
    if t.vol_ratio and t.vol_ratio >= 2:
        t.anomalies.append(f"Khối lượng gấp {t.vol_ratio:.1f} lần trung bình 20 phiên")
    if t.vol_ratio is not None and t.vol_ratio <= 0.35:
        t.anomalies.append(f"Khối lượng chỉ bằng {t.vol_ratio:.0%} trung bình 20 phiên")
    if t.rsi14 is not None and (t.rsi14 >= 75 or t.rsi14 <= 25):
        t.anomalies.append(f"RSI14 = {t.rsi14:.0f} ({'quá mua' if t.rsi14 >= 75 else 'quá bán'})")

    if t.ma20 and t.ma50:
        if price > t.ma20 > t.ma50:
            t.trend = "tăng (giá > MA20 > MA50)"
        elif price < t.ma20 < t.ma50:
            t.trend = "giảm (giá < MA20 < MA50)"
        else:
            t.trend = "đi ngang / chưa rõ xu hướng"
    elif t.ma20:
        t.trend = "trên MA20" if price > t.ma20 else "dưới MA20"
    return t
