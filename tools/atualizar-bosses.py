"""Gera src/App/bosses.json a partir do catálogo do NinScroll (https://ninscroll.app, feito por Maiq).

Uso: python tools/atualizar-bosses.py catalogo.json
O catalogo.json é o arquivo /dados/catalogo.json que o site carrega.
"""
import json
import sys
from pathlib import Path

entries = json.load(open(sys.argv[1], encoding="utf-8"))["entries"]
places = {e["id"]: e["name"] for e in entries if e["category"] == "places"}
rows = {}
for e in entries:
    seconds = (e.get("stats") or {}).get("respawnSeconds") or 0
    if e["category"] != "bestiary" or e.get("group") != "bosses" or seconds <= 0:
        continue
    en, pt = e["name"]["en"], e["name"].get("pt", "")
    place = places.get(((e.get("points") or [{}])[0]).get("place"), {})
    rows.setdefault(en, []).append({"Name": en, "OtherNames": "" if pt == en else pt, "Place": place.get("pt") or place.get("en", ""), "Minutes": round(seconds / 60, 3)})
out = []
for name, group in sorted(rows.items()):
    if len({r["Minutes"] for r in group}) > 1:
        print("Mesmo nome com tempos diferentes:", group)
    out.append(group[0])
lines = ",\n".join("  " + json.dumps(r, ensure_ascii=False) for r in out)
Path(__file__).parent.parent.joinpath("src/App/bosses.json").write_text("[\n" + lines + "\n]\n", encoding="utf-8")
print(len(out), "bosses")
