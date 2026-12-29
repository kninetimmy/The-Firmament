import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";

// Compare unrounded shares. A missing denominator is neither a win nor a tie.
function change(before, base, after, trial) {
  if (base === 0 || trial === 0) return "undefined";
  const delta = BigInt(after) * BigInt(base) - BigInt(before) * BigInt(trial);
  return delta > 0n ? "higher" : delta < 0n ? "lower" : "tie";
}

test("A strict comparison keeps close results, ties and empty bins distinct", () => {
  assert.equal(change(1, 3, 2, 6), "tie");
  assert.equal(change(100000000, 100000001, 100000001, 100000002), "higher");
  assert.equal(change(1, 2, 2, 5), "lower");
  assert.equal(change(0, 0, 1, 2), "undefined");
  assert.equal(change(1, 2, 0, 0), "undefined");
  assert.equal(change(0, 0, 0, 0), "undefined");
});

test("Score all ten pairs without counting packed food twice", () => {
  const runs = readFileSync(new URL("earlier.jsonl", import.meta.url), "utf8")
    .trim()
    .split(/\r?\n/)
    .map((line) => JSON.parse(line));
  assert.equal(runs.length, 20);

  for (const [i, r] of runs.entries()) {
    assert.equal(r.seed, 9001 + Math.floor(i / 2));
    assert.equal(r.arm, i % 2 ? "earlier" : "shipped");
    assert.equal(r.rules, "frontier-106");
    assert.equal(r.rows, true);
    const c = r.final;
    assert.equal(c.year, 40);
    assert.ok(c.sown > 0 && c.sownFields > 0 && c.orchards > 0 && c.launches > 0);
    for (const n of [r.earlierMeals, r.overPot, r.householdRequests, r.refused, ...Object.values(c)])
      assert.ok(Number.isSafeInteger(n) && n >= 0);
    if (r.arm === "shipped") assert.equal(r.earlierMeals, 0);
    assert.ok(r.overPot <= r.earlierMeals && r.earlierMeals <= c.meals);
    assert.ok(r.refused <= r.householdRequests);
    assert.ok(c.personHours > 0 && c.hungryHours <= c.personHours);
    assert.equal(c.deposits, c.expired + c.roof + c.ruins + c.meals + c.packed + c.remaining);
    assert.equal(c.packed, c.travellingMeals + c.travellingLosses + c.inTransit);
  }

  const eaten = (c) => c.meals + c.travellingMeals;
  let improvedFood = 0;
  let improvedHunger = 0;
  let deathsBefore = 0;
  let deathsAfter = 0;
  for (let i = 0; i < runs.length; i += 2) {
    const [before, after] = runs.slice(i, i + 2);
    assert.equal(before.founders, after.founders);
    const a = before.final;
    const b = after.final;
    const meals = change(eaten(a), a.deposits, eaten(b), b.deposits);
    const hungry = change(a.hungryHours, a.personHours, b.hungryHours, b.personHours);
    if (meals === "higher") improvedFood++;
    if (hungry === "lower") improvedHunger++;
    deathsBefore += a.starved;
    deathsAfter += b.starved;
    console.log(before.seed, "eaten", meals, "hungry", hungry, "starved", a.starved, b.starved);
  }
  console.log({
    improvedFood,
    improvedHunger,
    deathsBefore,
    deathsAfter,
    meetsTargets: improvedFood >= 8 && improvedHunger >= 8 && deathsAfter <= deathsBefore,
  });
});
