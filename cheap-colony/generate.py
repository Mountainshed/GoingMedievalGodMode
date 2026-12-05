"""
Cheap Colony - data-only Going Medieval Workshop mod generator.

Reads the base game's JSON (StreamingAssets) from your install and writes *minimal* override files: each entry has only
its id (or first key) and the changed fields. The game's MultipleJsonPreprocessors deep-merges mod files into base
data (array elements are matched by "id", or by their first property), so untouched fields stay vanilla and other
mods that change different fields keep working.

Changes ("Extreme" preset):
  * Buildings   (Constructables/BaseBuildingRepository.json): every material cost -> 1, buildTime -> 1 (int field)
  * Research    (Research/Research.json): every required research book -> 1
  * Crafting    (Resources/Production.json): every productionSteps[].productionTime -> 1 (float, kept > 0)
  * XP cap      (StatsSystem/Attributes.json): XpCapMultiplier 1 -> 1000, so the daily XP cap (1600 x multiplier,
                after which XP drops to 10%) is never reached. Attribute base values are read live from data, so
                existing settlers are affected too.
  * Growth      (Resources/PlantMapResource.json): only the phases BEFORE a plant's harvest phase (crops) or
                cut phase (trees) -> 0.05 days. Ripe/mature/flowering/dead phases keep vanilla length, so crops
                don't rot and trees don't die early.

Usage:  python cheap-colony/generate.py [--game-dir "<Going Medieval folder>"] [--out "<output Data folder>"]
"""
import argparse
import json
import os
import sys

BUILD_TIME = 1          # BaseBuildingBlueprint.buildTime is an int
MATERIAL_AMOUNT = 1
RESEARCH_BOOKS = 1
PRODUCTION_TIME = 1.0   # ProductionStep.productionTime (float); never 0
GROWTH_DAYS = 0.05      # PlantLifePhases.durationDays (float)
XP_CAP_MULTIPLIER = 1000  # Attribute "XpCapMultiplier" base value (vanilla 1): daily cap 1600 -> 1,600,000 XP per skill


def load(streaming, rel):
    with open(os.path.join(streaming, rel), encoding="utf-8-sig") as f:
        return json.load(f)["repository"]


def write(out_dir, name, entries):
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, name)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"repository": entries}, f, indent=2, ensure_ascii=False)
        f.write("\n")
    return path


def keyed_values(obj, amount):
    """Patch a {"keys": [...], "values": [...]} cost dictionary; returns None if nothing to change."""
    if not isinstance(obj, dict):
        return None
    keys, values = obj.get("keys") or [], obj.get("values") or []
    if not keys or len(keys) != len(values):
        return None
    new_values = [min(v, amount) if isinstance(v, (int, float)) and v > 0 else v for v in values]
    if new_values == values:
        return None
    return {"keys": keys, "values": new_values}


def buildings(streaming):
    out = []
    for b in load(streaming, "Constructables/BaseBuildingRepository.json"):
        patch = {}
        bt = b.get("buildTime")
        if isinstance(bt, (int, float)) and bt > BUILD_TIME:
            patch["buildTime"] = BUILD_TIME
        mats = keyed_values(b.get("materials"), MATERIAL_AMOUNT)
        if mats:
            patch["materials"] = mats
        if patch:
            out.append({"id": b["id"], **patch})
    return out


def research(streaming):
    out = []
    for r in load(streaming, "Research/Research.json"):
        req = keyed_values(r.get("requiredResources"), RESEARCH_BOOKS)
        if req:
            out.append({"id": r["id"], "requiredResources": req})
    return out


def production(streaming):
    out = []
    for p in load(streaming, "Resources/Production.json"):
        steps = []
        for s in p.get("productionSteps") or []:
            t = s.get("productionTime")
            if "devName" in s and isinstance(t, (int, float)) and t > PRODUCTION_TIME:
                # Steps have no "id": the merger matches them by their first property (devName), so it leads.
                steps.append({"devName": s["devName"], "productionTime": PRODUCTION_TIME})
        if steps:
            out.append({"id": p["id"], "productionSteps": steps})
    return out


def plants(streaming):
    out = []
    for p in load(streaming, "Resources/PlantMapResource.json"):
        phases = p.get("lifePhases") or []
        harvest, cut = p.get("harvestPhase", -1), p.get("cutPhase", -1)
        target = harvest if isinstance(harvest, int) and harvest > 0 else cut if isinstance(cut, int) and cut > 0 else -1
        if target <= 0:
            continue
        patched = []
        for ph in phases[:target]:
            d = ph.get("durationDays")
            if "phaseName" in ph and isinstance(d, (int, float)) and d > GROWTH_DAYS:
                patched.append({"phaseName": ph["phaseName"], "durationDays": GROWTH_DAYS})
        if patched:
            out.append({"id": p["id"], "lifePhases": patched})
    return out


def attributes(streaming):
    for a in load(streaming, "StatsSystem/Attributes.json"):
        if a.get("id") == "XpCapMultiplier":
            return [{"id": "XpCapMultiplier", "value": XP_CAP_MULTIPLIER}]
    print("WARNING: attribute XpCapMultiplier not found; XP cap left unchanged")
    return []


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--game-dir", default=r"C:\Program Files (x86)\Steam\steamapps\common\Going Medieval")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "dist",
                                                   "Workshop", "CheapColony", "Data", "Models"))
    args = ap.parse_args()

    streaming = os.path.join(args.game_dir, "Going Medieval_Data", "StreamingAssets")
    if not os.path.isdir(streaming):
        sys.exit(f"Game data not found: {streaming}")

    out = os.path.abspath(args.out)
    # The game picks the repository from the FILE NAME, so names must match the base files exactly.
    for name, entries in (
        ("BaseBuildingRepository.json", buildings(streaming)),
        ("Research.json", research(streaming)),
        ("Production.json", production(streaming)),
        ("PlantMapResource.json", plants(streaming)),
        ("Attributes.json", attributes(streaming)),
    ):
        path = write(out, name, entries)
        print(f"{name:<30} {len(entries):>4} entries  ({os.path.getsize(path) // 1024 + 1} KB)")
    print(f"Written to {out}")


if __name__ == "__main__":
    main()
