"""Chooses a keyless model for each task and moves to the next one when a model fails.

Nothing here names a fixed model: candidates come from `catalog.discover_models()` and are ranked by what their
names and catalog facts say (size, reasoning, speed), then by how they behaved recently.
"""
from __future__ import annotations

import asyncio
import json
import logging
import re
import time
from dataclasses import dataclass
from typing import Any, Callable

import httpx

from ..config import settings
from .catalog import Model, discover_models

log = logging.getLogger(__name__)

TASKS = ("research", "news", "analysis")
_BIG = re.compile(r"ultra|large|super|pro\b|max\b|opus|397b|235b|405b|550b|480b|120b", re.I)
_FAST = re.compile(r"flash|lightning|mini|nano|small|lite|fast|turbo|haiku", re.I)
_AUTO = re.compile(r"(^|/)(auto|free)(/free|:free)?$|openrouter/free|kilo-auto", re.I)


def _params_b(model_id: str) -> float:
    """Total parameter count in billions read from the name ("nemotron-3-ultra-550b-a55b" -> 550)."""
    nums = [float(x) for x in re.findall(r"(?<![a\d.])(\d+(?:\.\d+)?)b(?![a-z])", model_id.lower())]
    return max(nums) if nums else 0.0


def task_score(m: Model, task: str) -> float:
    size = _params_b(m.id)
    size_s = min(size, 600) ** 0.5 / 5 if size else (2.0 if _BIG.search(m.id) else 1.2)
    big = 1.5 if _BIG.search(m.id) else 0.0
    fast = 1.0 if _FAST.search(m.id) else 0.0
    ctx = min(m.context, 1_000_000) / 250_000 if m.context else 0.5
    s = m.score / 25 + (0.3 if m.live else 0)
    if task == "analysis":
        s += size_s * 2 + big + (2.0 if m.reasoning else 0) - fast * 0.5
    elif task == "research":
        s += size_s * 1.5 + ctx + big * 0.5 + (1.0 if m.reasoning else 0)
    else:  # news: many small calls, speed and plain JSON matter more than depth
        s += size_s + fast * 2.5 + ctx * 0.3 - (0.5 if m.reasoning else 0)
    pref = settings.model_prefer.get(task)
    if pref and re.search(pref, m.key, re.I):
        s += 10
    if _AUTO.search(m.id):  # provider-side routers: useful as a last resort only
        s -= 5
    return s


@dataclass
class Health:
    ok: int = 0
    fail: int = 0
    streak: int = 0
    cooldown_until: float = 0.0
    last_error: str = ""
    last_latency: float = 0.0


class ModelRouter:
    def __init__(self) -> None:
        self.path = settings.data_dir / "model_health.json"
        self.health: dict[str, Health] = {}
        self.provider_cooldown: dict[str, float] = {}
        self._load()

    # ---- persistence -------------------------------------------------------------------------------------------
    def _load(self) -> None:
        try:
            raw = json.loads(self.path.read_text())
            self.health = {k: Health(**v) for k, v in raw.get("models", {}).items()}
            self.provider_cooldown = raw.get("providers", {})
        except (OSError, ValueError, TypeError):
            pass

    def _save(self) -> None:
        settings.ensure_dirs()
        data = {"models": {k: vars(v) for k, v in self.health.items()}, "providers": self.provider_cooldown}
        self.path.write_text(json.dumps(data, indent=1))

    # ---- ranking -------------------------------------------------------------------------------------------------
    def candidates(self, task: str) -> list[Model]:
        now = time.time()
        models = discover_models()
        ranked = []
        for m in models:
            h = self.health.get(m.key, Health())
            cooling = h.cooldown_until > now or self.provider_cooldown.get(m.provider_id, 0) > now
            reliability = (h.ok + 1) / (h.ok + h.fail + 2)
            ranked.append((cooling, -(task_score(m, task) + 3 * reliability - h.streak), m))
        ranked.sort(key=lambda t: (t[0], t[1]))
        # Interleave providers so one provider's shared limit does not use up every attempt.
        ordered, seen_per_provider = [], {}
        for cooling, _, m in ranked:
            n = seen_per_provider.get(m.provider_id, 0)
            seen_per_provider[m.provider_id] = n + 1
            ordered.append((cooling, n, m))
        ordered.sort(key=lambda t: (t[0], t[1]))
        return [m for _, _, m in ordered]

    def _record(self, m: Model, ok: bool, latency: float = 0, error: str = "", provider_wide: bool = False,
                cooldown: float = 0) -> None:
        h = self.health.setdefault(m.key, Health())
        if ok:
            h.ok += 1
            h.streak = 0
            h.cooldown_until = 0
            h.last_latency = round(latency, 1)
        else:
            h.fail += 1
            h.streak += 1
            h.last_error = error[:200]
            h.cooldown_until = time.time() + (cooldown or min(300 * 2 ** (h.streak - 1), 6 * 3600))
            if provider_wide:
                self.provider_cooldown[m.provider_id] = time.time() + (cooldown or 600)
        self._save()

    # ---- calling -------------------------------------------------------------------------------------------------
    async def _call(self, client: httpx.AsyncClient, m: Model, messages: list[dict], max_tokens: int,
                    temperature: float) -> str:
        r = await client.post(
            m.base_url + "/chat/completions",
            json={"model": m.id, "messages": messages, "max_tokens": max_tokens, "temperature": temperature},
            headers={"User-Agent": "StockBot/1.0", "Content-Type": "application/json"},
        )
        body = r.text
        if r.status_code >= 400 or '"error"' in body[:200]:
            raise ProviderError(r.status_code, body)
        data = r.json()
        choice = (data.get("choices") or [{}])[0]
        content = (choice.get("message") or {}).get("content") or ""
        content = re.sub(r"<think>.*?</think>", "", content, flags=re.S).strip()
        if not content:
            raise ProviderError(r.status_code, f"empty answer (finish_reason={choice.get('finish_reason')})")
        return content

    async def complete(self, task: str, system: str, user: str, *, max_tokens: int = 2000,
                       temperature: float = 0.2, validate: Callable[[str], Any] | None = None,
                       max_attempts: int = 12) -> tuple[Any, Model]:
        """Ask the best available model for `task`; move on to the next on any error or invalid answer.

        Returns (answer or validate(answer), model used). Raises AllModelsFailed if none worked.
        """
        assert task in TASKS
        messages = [{"role": "system", "content": system}, {"role": "user", "content": user}]
        errors = []
        attempts = 0
        async with httpx.AsyncClient(timeout=settings.ai_timeout) as client:
            ranked = self.candidates(task)
            fresh = [m for m in ranked if not self.is_cooling(m)]
            # Models that are cooling down are tried only when every other one failed (a quota may have reset).
            for m in fresh + [m for m in ranked if m not in fresh][:3]:
                if attempts >= max_attempts:
                    break
                if m in fresh and self.is_cooling(m):  # its provider hit a shared limit during this call
                    continue
                attempts += 1
                t0 = time.time()
                try:
                    try:
                        text = await self._call(client, m, messages, max_tokens, temperature)
                    except ProviderError as e:
                        if "finish_reason=length" not in str(e):
                            raise
                        # A reasoning model spent its budget thinking: give it room once.
                        text = await self._call(client, m, messages, max_tokens * 3, temperature)
                    result = validate(text) if validate else text
                    self._record(m, True, time.time() - t0)
                    log.info("AI %s answered by %s in %.1fs", task, m.key, time.time() - t0)
                    return result, m
                except ProviderError as e:
                    wide, cd = e.classify()
                    self._record(m, False, error=str(e), provider_wide=wide, cooldown=cd)
                    errors.append(f"{m.key}: {e}")
                except (httpx.HTTPError, asyncio.TimeoutError) as e:
                    self._record(m, False, error=f"network: {e!r}")
                    errors.append(f"{m.key}: network {e!r}")
                except (ValueError, KeyError, TypeError) as e:  # answer was not what we asked for
                    self._record(m, False, error=f"invalid answer: {e}", cooldown=120)
                    errors.append(f"{m.key}: invalid answer {e}")
                log.warning("AI %s: %s failed, trying next model", task, m.key)
        raise AllModelsFailed(errors)

    def is_cooling(self, m: Model) -> bool:
        now = time.time()
        h = self.health.get(m.key)
        return bool(h and h.cooldown_until > now) or self.provider_cooldown.get(m.provider_id, 0) > now

    def status(self) -> list[dict]:
        now = time.time()
        rows = []
        for m in discover_models():
            h = self.health.get(m.key)
            rows.append({
                "model": m.key, "ok": h.ok if h else 0, "fail": h.fail if h else 0,
                "cooling": bool(h and h.cooldown_until > now) or self.provider_cooldown.get(m.provider_id, 0) > now,
                "last_error": h.last_error if h else "",
            })
        return rows


class ProviderError(Exception):
    def __init__(self, status: int, body: str):
        super().__init__(f"HTTP {status}: {body[:200]}")
        self.status = status
        self.body = body

    def classify(self) -> tuple[bool, float]:
        """(affects the whole provider?, cooldown seconds)."""
        b = self.body.lower()
        if "freeusagelimit" in b or "quota" in b or "insufficient" in b:
            return True, 6 * 3600
        if self.status == 429 or "rate limit" in b:
            return True, 600
        if self.status in (401, 403):
            return False, 24 * 3600  # model now needs a key
        if self.status == 404 or "not found" in b or "no endpoints" in b:
            return False, 24 * 3600
        return False, 0


class AllModelsFailed(Exception):
    def __init__(self, errors: list[str]):
        super().__init__("Every keyless model failed:\n" + "\n".join(errors))
        self.errors = errors


def parse_json(text: str) -> Any:
    """JSON from a model's answer, tolerating ```json fences and text around it."""
    t = text.strip()
    t = re.sub(r"^```(?:json)?\s*|\s*```$", "", t)
    try:
        return json.loads(t)
    except ValueError:
        pass
    starts = [i for i in (t.find("{"), t.find("[")) if i >= 0]
    if not starts:
        raise ValueError("no JSON in answer")
    start = min(starts)
    end = max(t.rfind("}"), t.rfind("]"))
    try:
        return json.loads(t[start:end + 1])
    except ValueError:
        # Free models often slip (a missing comma, a cut-off tail): repair instead of discarding the answer.
        import json_repair
        d = json_repair.loads(t[start:])
        if not isinstance(d, (dict, list)) or not d:
            raise ValueError("answer is not valid JSON")
        return d


router = ModelRouter()
