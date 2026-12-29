"""Check all four harvest policies against the same founders and account for every portion."""
import json
from pathlib import Path

if not __debug__:
    raise RuntimeError("Run this check with Python assertions enabled.")

arms = ["base", "grow", "market", "share"]
seeds = [2339, 1432, 2326, 94832131]
source = Path(__file__).with_name("evidence.jsonl")
data = [json.loads(line) for line in source.read_text(encoding="utf-8").splitlines()]
assert [(r["seed"], r["arm"]) for r in data] == [(s, a) for s in seeds for a in arms]

for r in data:
    def total(*keys):
        return sum(r[k] for k in keys)

    assert r["hours"] == 672 and r["founders"] == next(x["founders"] for x in data if x["seed"] == r["seed"])
    assert r["ripe"] == total("rowsEaten", "fieldsEaten", "packed", "sent", "kept", "standing", "unpicked")
    assert r["liveHours"] >= r["hungry"] >= r["severe"] and r["unpicked"] >= r["expired"]
    assert r["cropLoss"] >= r["cropExpired"] and r["unresolved"] == 0
    assert total("packed", "sent") == total(
        "afterStorage", "cropLoss", "fedHerd", "resown", "pending")
    assert r["sent"] >= total("deliveredMeals", "deliveredLoss")
    assert r["possible"] == total("sent", "noPole", "noSpace", "noTrader")
    assert r["hungryDelivered"] <= r["deliveredMeals"]
    for key, trace in r["examples"].items():
        assert trace["sown"] + 24 == trace["ready"] <= trace["tick"] <= 672
        assert trace["before"] >= 40 and trace["after"] < trace["before"]
        if key == "transfer":
            assert trace["ready"] <= trace["packed"] <= trace["tick"]
            assert sum(abs(trace["site"][d] - trace["destination"][d]) for d in ("X", "Y")) == 1
    r["largest"] = r["town"]["largest"]
    r["meals"] = total("rowsEaten", "fieldsEaten", "afterStorage")
    r["spoil"] = total("expired", "cropExpired")
    r["rate"] = round(1000 * r["hungry"] / r["liveHours"], 3)

columns = "seed arm meals spoil hungry rate largest workerHours possible sent deliveredMeals"
print(columns)
for row in data:
    print(*(row[k] for k in columns.split()))
for arm in arms:
    rows = [r for r in data if r["arm"] == arm]
    sums = {k: sum(r[k] for r in rows) for k, v in rows[0].items()
            if type(v) is int and k not in ("seed", "hours")}
    print(arm, sums, "hungry per 1000", round(1000 * sums["hungry"] / sums["liveHours"], 3))
