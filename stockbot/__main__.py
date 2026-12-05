"""Command line.

  python -m stockbot run                         start the Telegram bot and the daily schedule
  python -m stockbot report FPT HPG NVDA          build a report for these symbols and print it (no Telegram)
  python -m stockbot stock FPT | research NVDA    one symbol, printed
  python -m stockbot models [--probe]             keyless models found in BeanBot's catalog and their health
"""
from __future__ import annotations

import argparse
import asyncio
import logging
import re
import sys
from logging.handlers import RotatingFileHandler

from .config import settings


def setup_logging(verbose: bool = False) -> None:
    settings.ensure_dirs()
    fmt = logging.Formatter("%(asctime)s %(levelname)s %(name)s: %(message)s")
    root = logging.getLogger()
    root.setLevel(logging.INFO)
    fh = RotatingFileHandler(settings.logs_dir / "stockbot.log", maxBytes=5_000_000, backupCount=5, encoding="utf-8")
    fh.setFormatter(fmt)
    sh = logging.StreamHandler()
    sh.setFormatter(fmt)
    sh.setLevel(logging.INFO if verbose else logging.WARNING)
    root.handlers = [fh, sh]
    for noisy in ("httpx", "httpcore", "yfinance", "peewee", "apscheduler"):
        logging.getLogger(noisy).setLevel(logging.WARNING)


def plain(html_text: str) -> str:
    t = re.sub(r'<a href="([^"]+)">(.*?)</a>', r"\2 (\1)", html_text)
    t = re.sub(r"<[^>]+>", "", t)
    return t.replace("&amp;", "&").replace("&lt;", "<").replace("&gt;", ">").replace("&quot;", '"').replace("&#x27;", "'")


async def _report(symbols: list[str], out: str | None) -> None:
    from . import report
    from .data import market
    items = []
    for raw in symbols:
        sym, mk, name = await asyncio.to_thread(market.resolve, raw)
        items.append({"symbol": sym, "market": mk, "name": name, "grp": "Việt Nam" if mk == "VN" else "Mỹ (Nasdaq/NYSE)"})
    html_text, raw = await report.build_daily(0, items)
    if out:
        with open(out, "w", encoding="utf-8") as f:
            f.write(html_text)
    print(plain(html_text))
    print(f"\n[{len(report.split_messages(html_text))} Telegram message(s)]")


def main() -> None:
    ap = argparse.ArgumentParser(prog="stockbot")
    ap.add_argument("-v", "--verbose", action="store_true")
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("run")
    r = sub.add_parser("report")
    r.add_argument("symbols", nargs="+")
    r.add_argument("--out")
    for name in ("stock", "research"):
        sub.add_parser(name).add_argument("symbol")
    m = sub.add_parser("models")
    m.add_argument("--probe", action="store_true", help="send one short message to the top models of each task")
    a = ap.parse_args()
    setup_logging(a.verbose)

    if a.cmd == "run":
        from .bot import run
        run()
    elif a.cmd == "report":
        asyncio.run(_report(a.symbols, a.out))
    elif a.cmd in ("stock", "research"):
        from . import report
        fn = report.stock_view if a.cmd == "stock" else report.research
        print(plain(asyncio.run(fn(a.symbol))))
    elif a.cmd == "models":
        from .ai.router import TASKS, router
        for t in TASKS:
            print(f"{t}: " + ", ".join(m.key for m in router.candidates(t)[:6]))
        if a.probe:
            async def probe():
                for t in TASKS:
                    try:
                        ans, mdl = await router.complete(t, "Trả lời ngắn.", "Nói 'ok'.", max_tokens=200, max_attempts=6)
                        print(f"  {t}: OK via {mdl.key}: {ans[:40]!r}")
                    except Exception as ex:
                        print(f"  {t}: FAILED {ex}")
            asyncio.run(probe())
        print()
        for row in router.status():
            if row["ok"] or row["fail"]:
                print(f"{row['model']}: ok={row['ok']} fail={row['fail']} cooling={row['cooling']} {row['last_error'][:80]}")


if __name__ == "__main__":
    sys.exit(main())
