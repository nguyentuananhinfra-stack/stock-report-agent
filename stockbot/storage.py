"""SQLite storage: watchlists, alerts, saved reports and the record of what was sent."""
from __future__ import annotations

import sqlite3
from contextlib import contextmanager
from datetime import datetime

from .config import settings

SCHEMA = """
CREATE TABLE IF NOT EXISTS watchlist (
    chat_id INTEGER NOT NULL, symbol TEXT NOT NULL, market TEXT NOT NULL, name TEXT DEFAULT '',
    grp TEXT DEFAULT 'Chung', note TEXT DEFAULT '', added_at TEXT NOT NULL,
    PRIMARY KEY (chat_id, symbol, market));
CREATE TABLE IF NOT EXISTS alerts (
    chat_id INTEGER NOT NULL, symbol TEXT NOT NULL, market TEXT NOT NULL, pct REAL NOT NULL,
    last_fired TEXT DEFAULT '', PRIMARY KEY (chat_id, symbol, market));
CREATE TABLE IF NOT EXISTS reports (
    chat_id INTEGER NOT NULL, report_date TEXT NOT NULL, kind TEXT NOT NULL, created_at TEXT NOT NULL,
    html TEXT NOT NULL, data TEXT DEFAULT '', sent_at TEXT DEFAULT '',
    PRIMARY KEY (chat_id, report_date, kind));
CREATE TABLE IF NOT EXISTS chats (chat_id INTEGER PRIMARY KEY, daily INTEGER DEFAULT 1, created_at TEXT);
"""


@contextmanager
def db():
    settings.ensure_dirs()
    con = sqlite3.connect(settings.db_path)
    con.row_factory = sqlite3.Row
    try:
        con.executescript(SCHEMA)
        yield con
        con.commit()
    finally:
        con.close()


def now() -> str:
    return datetime.now(settings.timezone).isoformat(timespec="seconds")


# ---- chats ---------------------------------------------------------------------------------------------------------
def register_chat(chat_id: int) -> None:
    with db() as c:
        c.execute("INSERT OR IGNORE INTO chats(chat_id, daily, created_at) VALUES (?,1,?)", (chat_id, now()))


def set_daily(chat_id: int, on: bool) -> None:
    register_chat(chat_id)
    with db() as c:
        c.execute("UPDATE chats SET daily=? WHERE chat_id=?", (1 if on else 0, chat_id))


def daily_chats() -> list[int]:
    with db() as c:
        return [r[0] for r in c.execute("SELECT chat_id FROM chats WHERE daily=1")]


# ---- watchlist -----------------------------------------------------------------------------------------------------
def add_symbol(chat_id: int, symbol: str, market: str, name: str = "", grp: str = "Chung") -> bool:
    with db() as c:
        cur = c.execute(
            "INSERT OR IGNORE INTO watchlist(chat_id,symbol,market,name,grp,added_at) VALUES (?,?,?,?,?,?)",
            (chat_id, symbol, market, name, grp or "Chung", now()))
        if cur.rowcount == 0 and grp:
            c.execute("UPDATE watchlist SET grp=? WHERE chat_id=? AND symbol=? AND market=?",
                      (grp, chat_id, symbol, market))
        return cur.rowcount > 0


def remove_symbol(chat_id: int, symbol: str) -> int:
    with db() as c:
        c.execute("DELETE FROM alerts WHERE chat_id=? AND symbol=?", (chat_id, symbol))
        return c.execute("DELETE FROM watchlist WHERE chat_id=? AND symbol=?", (chat_id, symbol)).rowcount


def set_group(chat_id: int, symbol: str, grp: str) -> int:
    with db() as c:
        return c.execute("UPDATE watchlist SET grp=? WHERE chat_id=? AND symbol=?", (grp, chat_id, symbol)).rowcount


def set_note(chat_id: int, symbol: str, note: str) -> int:
    with db() as c:
        return c.execute("UPDATE watchlist SET note=? WHERE chat_id=? AND symbol=?", (note, chat_id, symbol)).rowcount


def watchlist(chat_id: int, grp: str | None = None) -> list[dict]:
    q = "SELECT * FROM watchlist WHERE chat_id=?" + (" AND grp=? COLLATE NOCASE" if grp else "") + " ORDER BY grp, symbol"
    with db() as c:
        return [dict(r) for r in c.execute(q, (chat_id, grp) if grp else (chat_id,))]


# ---- alerts --------------------------------------------------------------------------------------------------------
def set_alert(chat_id: int, symbol: str, market: str, pct: float) -> None:
    with db() as c:
        c.execute("INSERT OR REPLACE INTO alerts(chat_id,symbol,market,pct,last_fired) VALUES (?,?,?,?,'')",
                  (chat_id, symbol, market, pct))


def remove_alert(chat_id: int, symbol: str) -> int:
    with db() as c:
        return c.execute("DELETE FROM alerts WHERE chat_id=? AND symbol=?", (chat_id, symbol)).rowcount


def alerts(chat_id: int | None = None) -> list[dict]:
    with db() as c:
        if chat_id is None:
            return [dict(r) for r in c.execute("SELECT * FROM alerts")]
        return [dict(r) for r in c.execute("SELECT * FROM alerts WHERE chat_id=?", (chat_id,))]


def mark_alert_fired(chat_id: int, symbol: str, key: str) -> None:
    with db() as c:
        c.execute("UPDATE alerts SET last_fired=? WHERE chat_id=? AND symbol=?", (key, chat_id, symbol))


# ---- reports -------------------------------------------------------------------------------------------------------
def save_report(chat_id: int, report_date: str, kind: str, html: str, data: str = "") -> None:
    with db() as c:
        c.execute("""INSERT INTO reports(chat_id,report_date,kind,created_at,html,data) VALUES (?,?,?,?,?,?)
                     ON CONFLICT(chat_id,report_date,kind) DO UPDATE SET html=excluded.html, data=excluded.data,
                     created_at=excluded.created_at""", (chat_id, report_date, kind, now(), html, data))


def mark_sent(chat_id: int, report_date: str, kind: str) -> None:
    with db() as c:
        c.execute("UPDATE reports SET sent_at=? WHERE chat_id=? AND report_date=? AND kind=?",
                  (now(), chat_id, report_date, kind))


def was_sent(chat_id: int, report_date: str, kind: str = "daily") -> bool:
    with db() as c:
        r = c.execute("SELECT sent_at FROM reports WHERE chat_id=? AND report_date=? AND kind=?",
                      (chat_id, report_date, kind)).fetchone()
        return bool(r and r[0])


def get_report(chat_id: int, report_date: str) -> dict | None:
    with db() as c:
        r = c.execute("SELECT * FROM reports WHERE chat_id=? AND report_date=? ORDER BY kind='daily' DESC LIMIT 1",
                      (chat_id, report_date)).fetchone()
        return dict(r) if r else None


def list_reports(chat_id: int, limit: int = 15) -> list[dict]:
    with db() as c:
        return [dict(r) for r in c.execute(
            "SELECT report_date, kind, created_at, sent_at FROM reports WHERE chat_id=? ORDER BY report_date DESC, kind "
            "LIMIT ?", (chat_id, limit))]
