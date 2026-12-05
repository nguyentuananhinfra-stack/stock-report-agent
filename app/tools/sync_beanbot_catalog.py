#!/usr/bin/env python3
"""Copy the keyless providers of BeanBot's catalog into the app (BeanBot is only read).

Run from app/:  python3 tools/sync_beanbot_catalog.py [path/to/cloud-providers.json]
"""
import json
import pathlib
import sys

DEFAULT = pathlib.Path.home() / "Documents/Work Space 2/BeanBotWorkspace/BeanBot/BeanBot/BeanBot.Forms/Resources/Raw/cloud-providers.json"
src = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT
out = pathlib.Path(__file__).resolve().parent.parent / "StockReport.Core/Resources/keyless-catalog.json"

data = json.loads(src.read_text(encoding="utf-8"))
providers = []
for p in data["providers"]:
    if p.get("keyRequirement") not in ("optional", "none") or p.get("selectable") is False:
        continue
    providers.append({
        "id": p["id"], "name": p.get("name", p["id"]), "baseUrl": p["baseUrl"],
        "keylessModelFilter": p.get("keylessModelFilter"), "modelFilter": p.get("modelFilter"),
        "models": [{k: m[k] for k in ("id", "context", "modalities", "score", "released") if k in m}
                   for m in p.get("models", [])],
    })
out.parent.mkdir(parents=True, exist_ok=True)
out.write_text(json.dumps({"source": "BeanBot cloud-providers.json", "generatedAt": data.get("source", {}).get("generatedAt"),
                           "providers": providers}, ensure_ascii=False, indent=1), encoding="utf-8")
print(f"{len(providers)} keyless providers -> {out}")
