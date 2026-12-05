"""AI steps of the report. The AI only reads data gathered by code and cites it by id.

Guards against made-up content:
- news is cited by id (N1, M3...): links are attached by code, so the AI cannot invent a URL;
- citations to unknown ids and unknown symbols are dropped;
- sentences holding a figure that is not in the input are dropped (`strip_unsupported_numbers`).
"""
from __future__ import annotations

import asyncio
import json
import logging
import re
from typing import Any

from .router import AllModelsFailed, parse_json, router

log = logging.getLogger(__name__)

RULES = """Quy tắc bắt buộc:
- Chỉ dùng dữ liệu trong phần INPUT. Không bịa số liệu, tin tức, sự kiện hay báo cáo tài chính.
- Không viết số liệu nào không có trong INPUT. Nếu thiếu dữ liệu, ghi rõ "chưa đủ dữ liệu".
- Mỗi nhận xét dựa trên tin tức phải ghi id của tin (ví dụ N3, M2) trong trường "ids".
- Phân biệt: fact = sự kiện/số liệu đã xảy ra; opinion = nhận định của người viết; forecast = dự báo.
- Không khuyến nghị mua/bán. Viết tiếng Việt, ngắn gọn, trung lập.
- Chỉ trả về JSON hợp lệ đúng cấu trúc yêu cầu, không thêm chữ nào khác."""

NEWS_SYSTEM = "Bạn là chuyên viên phân tích tin tức chứng khoán, đánh giá tác động của tin tới giá cổ phiếu.\n" + RULES
NEWS_SCHEMA = """{"stocks":[{"symbol":"MÃ","sentiment":"positive|negative|mixed|neutral|no_news",
 "summary":"1-2 câu tóm tắt tác động của tin tới mã này",
 "news":[{"id":"N1","impact":"positive|negative|neutral","kind":"fact|opinion|forecast","note":"vì sao, ≤25 từ"}]}]}"""

ANALYSIS_SYSTEM = "Bạn là chuyên viên phân tích thị trường chứng khoán, tổng hợp báo cáo cuối ngày.\n" + RULES
ANALYSIS_SCHEMA = """{"market_overview":{"text":"3-4 câu về tình hình chung","ids":["M1"]},
 "macro_events":[{"text":"sự kiện kinh tế đáng chú ý","ids":["M2"]}],
 "positive":[{"symbol":"MÃ","reason":"...","ids":["N1"]}],
 "negative":[{"symbol":"MÃ","reason":"...","ids":["N2"]}],
 "unusual":[{"symbol":"MÃ","reason":"chỉ dựa trên phần anomalies/technicals"}],
 "opportunities":[{"text":"...","symbols":["MÃ"],"ids":[]}],
 "risks":[{"text":"...","symbols":["MÃ"],"ids":[]}],
 "short_term_outlook":"2-4 câu nhận định xu hướng ngắn hạn, nêu rõ là nhận định",
 "upcoming":[{"text":"sự kiện sắp tới / thông tin cần theo dõi phiên tới","ids":[]}],
 "key_takeaways":["điểm quan trọng nhất trong ngày"],
 "watch_symbols":[{"symbol":"MÃ","why":"..."}],
 "watch_risks":["rủi ro cần quan sát"]}"""

RESEARCH_SYSTEM = "Bạn là chuyên viên nghiên cứu doanh nghiệp niêm yết.\n" + RULES
RESEARCH_SCHEMA = """{"summary":"3-5 câu tổng quan doanh nghiệp và tình hình gần đây",
 "news":[{"id":"N1","impact":"positive|negative|neutral","kind":"fact|opinion|forecast","note":"..."}],
 "financials":"nhận xét về kết quả kinh doanh/định giá, chỉ từ số liệu INPUT",
 "positives":[{"text":"...","ids":[]}], "negatives":[{"text":"...","ids":[]}],
 "watch":["điều cần theo dõi tiếp"], "outlook":"nhận định ngắn hạn, nêu rõ là nhận định"}"""


# ---- guards ------------------------------------------------------------------------------------------------------
_NUM = re.compile(r"(?<![\w.])[-+]?\d+(?:[.,]\d+)*(?:\s?%)?")


def _numbers(text: str) -> set[str]:
    out = set()
    for raw in _NUM.findall(text):
        s = raw.replace("%", "").replace(" ", "").lstrip("+")
        # Accept both 1,234.5 and 1.234,5 spellings.
        for cand in {s.replace(",", ""), s.replace(".", "").replace(",", "."), s.replace(",", ".")}:
            try:
                v = abs(float(cand))
            except ValueError:
                continue
            out.update({f"{v:.0f}", f"{v:.1f}", f"{v:.2f}"})
    return out


_DATE = re.compile(r"\b(\d{1,2})/(\d{1,2})(?:/(\d{4}))?\b")
_ISO = re.compile(r"\b(\d{4})-(\d{2})-(\d{2})")


def _dates(text: str) -> set[str]:
    """Day/month pairs ('4/12') found in the input, from both 2026-12-04 and 04/12 spellings."""
    out = {f"{int(d)}/{int(m)}" for d, m, _ in _DATE.findall(text)}
    out |= {f"{int(d)}/{int(m)}" for _, m, d in _ISO.findall(text)}
    return out


def strip_unsupported_numbers(text: str, allowed: set[str], allowed_dates: set[str] | None = None) -> str:
    """Drop sentences that contain a figure (decimal, %, ≥3 digits) or a date absent from the input."""
    if not text:
        return text
    kept = []
    for sent in re.split(r"(?<=[.!?;])\s+", text):
        if allowed_dates is not None and any(f"{int(d)}/{int(m)}" not in allowed_dates
                                             for d, m, _ in _DATE.findall(sent)):
            continue
        sent_wo_dates = _DATE.sub(" ", sent)
        bad = False
        for raw in _NUM.findall(sent_wo_dates):
            plain = raw.replace("%", "").strip()
            if not ("%" in raw or re.search(r"\d[.,]\d", plain)) and len(re.sub(r"\D", "", plain)) < 3:
                continue  # small integers such as "2 phiên", "MA20"
            if not (_numbers(raw) & allowed):
                bad = True
                break
        if not bad:
            kept.append(sent)
    return " ".join(kept).strip()


def _clean(obj: Any, allowed_nums: set[str], ids: set[str], symbols: set[str], dates: set[str] | None = None) -> Any:
    """Walk the AI's JSON: remove unknown ids and symbols and unsupported figures."""
    if isinstance(obj, dict):
        out = {}
        for k, v in obj.items():
            if k == "ids":
                out[k] = [i for i in (v or []) if isinstance(i, str) and i in ids]
            elif k == "symbols":
                out[k] = [s for s in (v or []) if isinstance(s, str) and s.upper() in symbols]
            elif k in ("id", "symbol", "impact", "kind", "sentiment"):
                out[k] = v
            else:
                out[k] = _clean(v, allowed_nums, ids, symbols, dates)
        if "symbol" in out and symbols and str(out["symbol"]).upper() not in symbols:
            return None
        if "id" in out and str(out["id"]) not in ids:
            return None
        return out
    if isinstance(obj, list):
        return [x for x in (_clean(v, allowed_nums, ids, symbols, dates) for v in obj) if x not in (None, "", {})]
    if isinstance(obj, str):
        # Ids belong in "ids"; inside prose they mean nothing to the reader.
        obj = re.sub(r"\s*[\(\[]?\b(?:tin\s+)?[NM]\d{1,3}(?:\s*,\s*[NM]\d{1,3})*\b[\)\]]?", "", obj, flags=re.I)
        return strip_unsupported_numbers(obj.strip(), allowed_nums, dates)
    return obj


def _validator(required: list[str]):
    def check(text: str) -> dict:
        d = parse_json(text)
        if not isinstance(d, dict) or any(k not in d for k in required):
            raise ValueError(f"missing keys {required}")
        return d
    return check


# ---- steps -------------------------------------------------------------------------------------------------------
async def analyze_news(stocks: list[dict], chunk: int = 4) -> tuple[dict[str, dict], list[str]]:
    """stocks: [{symbol, name, price facts..., news:[{id,title,source,published,summary}]}].

    Returns ({symbol: analysis}, models used)."""
    results: dict[str, dict] = {}
    used: list[str] = []
    with_news = [s for s in stocks if s.get("news")]
    sem = asyncio.Semaphore(3)

    async def run(group: list[dict]) -> None:
        payload = json.dumps(group, ensure_ascii=False, default=str)
        ids = {n["id"] for s in group for n in s["news"]}
        syms = {s["symbol"] for s in group}
        user = f"Đánh giá tác động của từng tin tới cổ phiếu tương ứng.\nTrả về JSON dạng:\n{NEWS_SCHEMA}\n\nINPUT:\n{payload}"
        async with sem:
            try:
                d, m = await router.complete("news", NEWS_SYSTEM, user, max_tokens=3000, validate=_validator(["stocks"]))
            except AllModelsFailed as e:
                log.error("News analysis failed for %s: %s", syms, e)
                return
        used.append(m.key)
        d = _clean(d, _numbers(payload), ids, syms, _dates(payload))
        for s in d.get("stocks", []):
            if s and s.get("symbol") in syms:
                results[s["symbol"]] = s

    await asyncio.gather(*(run(with_news[i:i + chunk]) for i in range(0, len(with_news), chunk)))
    return results, used


async def analyze_market(context: dict) -> tuple[dict | None, str | None]:
    payload = json.dumps(context, ensure_ascii=False, default=str)
    ids = {n["id"] for n in context.get("macro_news", [])} | {
        n["id"] for s in context.get("stocks", []) for n in s.get("news", [])}
    syms = {s["symbol"] for s in context.get("stocks", [])}
    user = (f"Viết phần phân tích cho báo cáo chứng khoán hằng ngày.\nTrả về JSON dạng:\n{ANALYSIS_SCHEMA}\n\n"
            f"INPUT:\n{payload}")
    try:
        d, m = await router.complete("analysis", ANALYSIS_SYSTEM, user, max_tokens=6000,
                                     validate=_validator(["market_overview", "short_term_outlook"]))
    except AllModelsFailed as e:
        log.error("Market analysis failed: %s", e)
        return None, None
    return _clean(d, _numbers(payload), ids, syms, _dates(payload)), m.key


async def research_company(context: dict) -> tuple[dict | None, str | None]:
    payload = json.dumps(context, ensure_ascii=False, default=str)
    ids = {n["id"] for n in context.get("news", [])}
    user = (f"Nghiên cứu doanh nghiệp {context.get('symbol')} và phân tích các tin liên quan.\nTrả về JSON dạng:\n"
            f"{RESEARCH_SCHEMA}\n\nINPUT:\n{payload}")
    try:
        d, m = await router.complete("research", RESEARCH_SYSTEM, user, max_tokens=3500,
                                     validate=_validator(["summary"]))
    except AllModelsFailed as e:
        log.error("Research failed: %s", e)
        return None, None
    return _clean(d, _numbers(payload), ids, {context.get("symbol", "")}, _dates(payload)), m.key
