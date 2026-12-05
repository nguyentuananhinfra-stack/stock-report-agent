"""Keyless models taken from BeanBot's provider catalog.

BeanBot's `cloud-providers.json` is only ever opened for reading. A copy is kept in our own data folder so the bot
still knows the providers if the BeanBot folder moves.
"""
from __future__ import annotations

import json
import logging
import re
import shutil
import time
from dataclasses import dataclass, field
from pathlib import Path

import httpx

from ..config import settings

log = logging.getLogger(__name__)

# Models that are not chat models (embeddings, speech, images, safety classifiers...).
NON_CHAT = re.compile(
    r"(embed|bge|whisper|tts|stable-diffusion|sdxl|diffusion|guard|rerank|moderation|ocr|translate|toolcall|image|audio-only)",
    re.I,
)
# Too small to analyse reliably (≤ 4B parameters).
TINY = re.compile(r"(?<![\d.])(0\.\d+|1(\.\d+)?|2(\.\d+)?|3(\.\d+)?|4)b(?![a-z])", re.I)


@dataclass
class Model:
    provider_id: str
    provider_name: str
    base_url: str
    id: str
    context: int = 0
    reasoning: bool = False
    score: float = 0.0
    released: str = ""
    live: bool = False  # seen in the provider's live /models list

    @property
    def key(self) -> str:
        return f"{self.provider_id}/{self.id}"


@dataclass
class Provider:
    id: str
    name: str
    base_url: str
    keyless_include: str | None
    model_exclude: str | None
    models: dict[str, dict] = field(default_factory=dict)  # catalog facts by model id


def _catalog_path() -> Path:
    src = settings.beanbot_catalog
    copy = settings.data_dir / "beanbot-catalog-copy.json"
    if src.exists():
        try:
            if not copy.exists() or copy.stat().st_mtime < src.stat().st_mtime:
                settings.ensure_dirs()
                shutil.copyfile(src, copy)  # read source, write only to our own folder
        except OSError as e:
            log.warning("Could not copy BeanBot catalog: %s", e)
        return src
    if copy.exists():
        log.warning("BeanBot catalog not found at %s, using the saved copy", src)
        return copy
    raise FileNotFoundError(f"BeanBot catalog not found: {src}. Set BEANBOT_CATALOG in .env.")


def load_keyless_providers() -> list[Provider]:
    with open(_catalog_path(), encoding="utf-8") as f:
        data = json.load(f)
    out = []
    for p in data.get("providers", []):
        if p.get("keyRequirement") not in ("optional", "none"):
            continue
        if p.get("selectable") is False:
            continue
        out.append(Provider(
            id=p["id"],
            name=p.get("name", p["id"]),
            base_url=p["baseUrl"].rstrip("/"),
            keyless_include=(p.get("keylessModelFilter") or {}).get("include"),
            model_exclude=(p.get("modelFilter") or {}).get("exclude"),
            models={m["id"]: m for m in p.get("models", [])},
        ))
    return out


def _usable(provider: Provider, model_id: str) -> bool:
    if provider.keyless_include and not re.search(provider.keyless_include, model_id):
        return False
    if provider.model_exclude and re.search(provider.model_exclude, model_id, re.I):
        return False
    if NON_CHAT.search(model_id) or TINY.search(model_id):
        return False
    if settings.model_exclude and re.search(settings.model_exclude, model_id, re.I):
        return False
    return True


def _to_model(p: Provider, model_id: str, live: bool) -> Model:
    facts = p.models.get(model_id, {})
    mods = [m.lower() for m in facts.get("modalities", [])]
    return Model(
        provider_id=p.id, provider_name=p.name, base_url=p.base_url, id=model_id,
        context=int(facts.get("context") or 0),
        reasoning="reasoning" in mods or bool(re.search(r"reason|think|r1\b|oss", model_id, re.I)),
        score=float(facts.get("score") or 0),
        released=str(facts.get("released") or ""),
        live=live,
    )


_cache: tuple[float, list[Model]] | None = None


def discover_models(max_age: float = 6 * 3600) -> list[Model]:
    """Every keyless chat model: the provider's live list when it answers, the catalog otherwise."""
    global _cache
    if _cache and time.time() - _cache[0] < max_age:
        return _cache[1]
    models: list[Model] = []
    for p in load_keyless_providers():
        live_ids: list[str] = []
        try:
            r = httpx.get(p.base_url + "/models", timeout=20, headers={"User-Agent": "StockBot/1.0"})
            r.raise_for_status()
            live_ids = [m["id"] for m in r.json().get("data", []) if "id" in m]
        except Exception as e:  # provider down: fall back to the catalog's list
            log.warning("Model list of %s unavailable (%s); using BeanBot catalog", p.id, e)
        ids = live_ids or list(p.models)
        for mid in ids:
            if _usable(p, mid):
                models.append(_to_model(p, mid, live=bool(live_ids)))
        log.info("Provider %s: %d usable keyless models", p.id, sum(1 for m in models if m.provider_id == p.id))
    _cache = (time.time(), models)
    return models
