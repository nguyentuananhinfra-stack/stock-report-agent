"""Offline checks: no network. Run: .venv/bin/python -m pytest -q tests"""
import asyncio
import os
import tempfile

os.environ["DATA_DIR"] = tempfile.mkdtemp()

from stockbot import report, storage  # noqa: E402
from stockbot.ai import analyst, router as router_mod  # noqa: E402
from stockbot.ai.catalog import _usable, Provider  # noqa: E402
from stockbot.analysis.technical import compute  # noqa: E402
from stockbot.data.market import parse_symbol  # noqa: E402
from stockbot.data.types import Bar  # noqa: E402


def test_parse_symbol():
    assert parse_symbol("fpt") == ("FPT", None)
    assert parse_symbol("AAPL:us") == ("AAPL", "US")
    assert parse_symbol("^GSPC") == ("^GSPC", "US")


def test_keyless_filter():
    p = Provider("kilo", "Kilo", "https://x", r"(:free|/free)$", None)
    assert _usable(p, "nvidia/nemotron-3-ultra-550b-a55b:free")
    assert not _usable(p, "anthropic/claude:paid")
    assert not _usable(p, "liquid/lfm-3-1.7b:free")  # too small
    assert not _usable(Provider("o", "o", "https://x", None, None), "bge-m3")  # embeddings


def test_guard_drops_made_up_numbers_ids_and_dates():
    payload = "giá 46800, tăng 2.63, phiên 2026-12-04"
    out = analyst._clean(
        {"text": "Phiên 4/12 tăng 2,63%. Lãi 999 tỷ. Ngày 20/10 có tin.", "ids": ["N1", "N9"],
         "positive": [{"symbol": "FPT", "reason": "ok"}, {"symbol": "XXX", "reason": "bịa"}]},
        analyst._numbers(payload), {"N1"}, {"FPT"}, analyst._dates(payload))
    assert out["text"] == "Phiên 4/12 tăng 2,63%."
    assert out["ids"] == ["N1"]
    assert [r["symbol"] for r in out["positive"]] == ["FPT"]


def test_parse_json_repairs_broken_answers():
    assert router_mod.parse_json('```json\n{"a": 1}\n```') == {"a": 1}
    assert router_mod.parse_json('Here: {"a": [1, 2 "b": 3') == {"a": [1, 2], "b": 3}


def test_technicals_flag_volume_spike():
    bars = [Bar(f"2026-11-{i:02d}", 10, 10, 10, 10 + (i % 2) * 0.1, 1000) for i in range(1, 30)]
    bars[-1].volume = 5000
    t = compute(bars)
    assert t.vol_ratio and t.vol_ratio > 4
    assert any("Khối lượng" in a for a in t.anomalies)


def test_split_messages_counts_visible_text_only():
    line = '<a href="https://example.com/' + "x" * 500 + '">tin</a>'
    parts = report.split_messages("\n".join([line] * 50))
    assert len(parts) == 1


def test_daily_report_not_sent_twice():
    from stockbot import bot

    class FakeBot:
        sent = []

        async def send_message(self, chat_id, text, **kw):
            self.sent.append(text)

    class App:
        bot = FakeBot()

    async def fake_build(chat_id, items):
        return "<b>Báo cáo</b>", {}

    report.build_daily = fake_build
    storage.add_symbol(1, "FPT", "VN", "FPT")
    assert asyncio.run(bot.produce_and_send(App(), 1, "daily"))
    assert asyncio.run(bot.produce_and_send(App(), 1, "daily"))
    assert len(FakeBot.sent) == 1
    assert storage.was_sent(1, storage.now()[:10])
