"""Settings, read from the environment (.env in the project folder)."""
from __future__ import annotations

import os
from dataclasses import dataclass, field
from pathlib import Path
from zoneinfo import ZoneInfo

from dotenv import load_dotenv

ROOT = Path(__file__).resolve().parent.parent
load_dotenv(ROOT / ".env")

DEFAULT_BEANBOT_CATALOG = (
    Path.home()
    / "Documents/Work Space 2/BeanBotWorkspace/BeanBot/BeanBot/BeanBot.Forms/Resources/Raw/cloud-providers.json"
)


def _list(name: str) -> list[str]:
    return [x.strip() for x in os.getenv(name, "").split(",") if x.strip()]


@dataclass
class Settings:
    telegram_token: str = os.getenv("TELEGRAM_BOT_TOKEN", "")
    allowed_chat_ids: list[int] = field(default_factory=lambda: [int(x) for x in _list("TELEGRAM_ALLOWED_CHAT_IDS")])
    report_time: str = os.getenv("REPORT_TIME", "16:00")  # HH:MM, local time of TIMEZONE
    report_days: list[int] = field(default_factory=lambda: [int(x) for x in (_list("REPORT_DAYS") or "0,1,2,3,4".split(","))])
    timezone: ZoneInfo = ZoneInfo(os.getenv("TIMEZONE", "Asia/Ho_Chi_Minh"))
    beanbot_catalog: Path = Path(os.getenv("BEANBOT_CATALOG", str(DEFAULT_BEANBOT_CATALOG))).expanduser()
    data_dir: Path = Path(os.getenv("DATA_DIR", str(ROOT / "data"))).expanduser()
    news_max_age_days: int = int(os.getenv("NEWS_MAX_AGE_DAYS", "3"))
    news_per_stock: int = int(os.getenv("NEWS_PER_STOCK", "5"))
    alert_check_minutes: int = int(os.getenv("ALERT_CHECK_MINUTES", "15"))
    # Optional regex lists that move matching models up for a task, e.g. MODEL_PREFER_ANALYSIS="ultra|397b".
    # Never a single fixed model: they only reorder what was discovered.
    model_prefer: dict[str, str] = field(default_factory=lambda: {
        t: os.getenv(f"MODEL_PREFER_{t.upper()}", "") for t in ("research", "news", "analysis")
    })
    model_exclude: str = os.getenv("MODEL_EXCLUDE", "")
    ai_timeout: float = float(os.getenv("AI_TIMEOUT_SECONDS", "90"))

    @property
    def reports_dir(self) -> Path:
        return self.data_dir / "reports"

    @property
    def logs_dir(self) -> Path:
        return self.data_dir / "logs"

    @property
    def db_path(self) -> Path:
        return self.data_dir / "stockbot.db"

    def ensure_dirs(self) -> None:
        for d in (self.data_dir, self.reports_dir, self.logs_dir):
            d.mkdir(parents=True, exist_ok=True)


settings = Settings()
