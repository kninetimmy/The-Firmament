"""Validate one run folder; export compact census rows and selected journal entries."""
import csv
import json
from pathlib import Path
import sys

from run import HERE, LEVELS, SEEDS

YEARS = (1, 2, 4, 8, 12, 16, 25, 40)
BASE_FIELDS = (
    "living", "personHours", "hungryHours", "starved", "sown", "replanted", "sownFields",
    "rowMeals", "fieldMeals", "storedRows", "storedFields", "orchards", "deposits",
    "expired", "roof", "ruins", "meals", "packed", "travellingMeals", "travellingLosses",
    "inTransit", "remaining", "firstFind", "firstRow", "firstLesson", "knowers",
    "occupiedRoofs", "towns", "ports", "incidents",
)
GROWING = (
    "FoundSeedling", "Sowed", "Harvested", "SowedField", "AteFieldCrop",
    "PlantedOrchard", "OrchardFruited", "FoundedTown", "FoundedPort", "dependentStarved",
    "independentStarved",
)
# Rounded endpoints in TECHNICAL.md: living, starved, hungry %, granary use %.
REFERENCE = {
    19368018: ((371, 96, 5.30, 2.9), (362, 80, 5.75, 65.5)),
    9002: ((336, 269, 3.28, 20.8), (585, 53, 3.64, 42.8)),
    9008: ((336, 189, 6.22, 29.9), (440, 95, 6.28, 42.3)),
}


def require(condition, where):
    if not condition:
        raise ValueError(where)


def ratio(n, d):
    return 100 * n / d if d else None


def collect(scratch):
    archived = {}
    for line in (HERE.parent.parent / "sowing-census.jsonl").read_text(encoding="utf-8").splitlines():
        run = json.loads(line)
        archived[run["seed"], run["rules"]] = run
    expected = {f"{seed}-{level}" for seed in SEEDS for level in LEVELS}
    require({p.stem for p in scratch.glob("*.json")} == expected, "Incomplete or extra trials")
    rows = []
    traces = []
    for seed in SEEDS:
        founders = set()
        for level in sorted(LEVELS):
            path = scratch / f"{seed}-{level}.json"
            run = json.loads(path.read_text(encoding="utf-8"))
            rule = f"frontier-{level}"
            require((run["seed"], run["rules"], run["rows"]) == (seed, rule, True), path)
            founders.add(run["founders"])
            require(tuple(c["year"] for c in run["census"]) == YEARS, path)
            previous = None
            for c in run["census"]:
                s = c["survival"]
                row = {key: c[key] for key in BASE_FIELDS}
                row.update(s)
                row.update(c["townHomes"])
                row["hungryPct"] = round(ratio(c["hungryHours"], c["personHours"]), 6)
                use = ratio(c["meals"] + c["travellingMeals"], c["deposits"])
                row["granaryUsePct"] = round(use, 6) if use is not None else None
                rows.append(dict(seed=seed, rules=rule, year=c["year"], founders=run["founders"], **row))
                where = f"{path.name} year {c['year']}"
                require(c["deposits"] == sum(c[k] for k in ("meals", "packed", "expired", "roof", "ruins", "remaining")),
                        f"Granary stock: {where}")
                require(c["packed"] == sum(c[k] for k in ("travellingMeals", "travellingLosses", "inTransit")),
                        f"March rations: {where}")
                require(run["founders"] + s["births"] == c["living"] + c["starved"] + s["oldAge"], f"Lives: {where}")
                require(c["hungryHours"] == s["moderate"] + s["high"] + s["capped"] <= c["personHours"],
                        f"Hunger bands: {where}")
                require(0 <= s["childStarved"] <= c["starved"] and 0 <= s["dependentHungry"] <= c["hungryHours"],
                        f"Dependents: {where}")
                require(s["drinks"] <= s["turns"] and s["recovered"] <= s["strands"], f"Journeys: {where}")
                require(s["orchardFirstFruit"] <= c["orchards"], f"Orchard ripening: {where}")
                require(s["driedForSpoilage"] <= s["handDried"] and
                        (level >= 115 or s["driedForSpoilage"] == 0), f"Drying: {where}")
                if previous is not None:
                    cumulative = (
                        "personHours", "hungryHours", "starved", "orchards", "deposits",
                        "incidents", "births", "oldAge", "moderate", "high", "capped", "turns",
                    )
                    require(all(previous[k] <= row[k] for k in cumulative), f"Cumulative totals: {where}")
                previous = row

            if old := archived.get((seed, rule)):
                original = [{k: v for k, v in c.items() if k != "survival"}
                            for c in run["census"] if c["year"] in (4, 8, 12, 16, 25, 40)]
                require((run["founders"], original) == (old["founders"], old["census"]), f"Archived census: {path.name}")
            if level in (109, 115):
                endpoint = rows[-1]
                comparison = (
                    endpoint["living"], endpoint["starved"], round(endpoint["hungryPct"], 2),
                    round(endpoint["granaryUsePct"], 1),
                )
                require(comparison == REFERENCE[seed][int(level == 115)], f"Published endpoint: {path.name}")

            first = {e["label"]: e["tick"] for e in run["trace"] if e["label"] != "Wren"}
            final = run["census"][-1]
            require(first.get("Sowed") == final["firstRow"] and first.get("FoundSeedling") == final["firstFind"],
                    f"First journal entries: {path.name}")
            for event in run["trace"]:
                label = event["label"]
                require(1 <= event["tick"] <= 26880 and event["detail"], f"Journal entry: {path.name}")
                crop_case = level in (108, 109) and seed in (9002, 9008) and label in GROWING
                return_case = seed == 19368018 and level in (109, 111, 115) and label == "Wren"
                founding_case = seed == 9002 and level == 113 and label in (
                    "foundingMealRelease", "waitedForFoundingMeal",
                )
                access_case = level == 115 and label in ("driedForSpoilage", "recoveredFromStranding")
                if crop_case or return_case or founding_case or access_case:
                    traces.append(dict(seed=seed, rules=rule, **event))
        require(len(founders) == 1, f"Different founders for {seed}")
    return rows, traces


def main():
    if len(sys.argv) != 3:
        raise SystemExit("Usage: python -B collect.py RUN_FOLDER OUTPUT_FOLDER")
    scratch, out = map(Path, sys.argv[1:])
    rows, traces = collect(scratch)
    with (out / "census.csv").open("x", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    with (out / "journal.jsonl").open("x", encoding="utf-8", newline="\n") as stream:
        for event in traces:
            print(json.dumps(event, ensure_ascii=False, separators=(",", ":")), file=stream)
    print(f"Verified {len(rows)} census rows and exported {len(traces)} journal entries.")


if __name__ == "__main__":
    main()
