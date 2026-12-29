import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import test from "node:test";

function pair(...options) {
  return run(...options, "--seed", "2339", "--years", "1");
}

function run(...args) {
  const output = execFileSync("dotnet", ["run", "-c", "Release", "--no-build", "--", ...args], {
    cwd: import.meta.dirname,
    encoding: "utf8",
  });
  return output
    .trim()
    .split(/\r?\n/)
    .map((line) => JSON.parse(line));
}

test("Removing rows keeps the same founders, boats and orchard planting", () => {
  const runs = pair("--agriculture", "frontier-79");
  assert.deepEqual(
    runs.map((r) => r.rows),
    [true, false],
  );
  for (const run of runs) {
    assert.equal(run.rules, "frontier-79");
    assert.equal(run.seed, 2339);
    assert.equal(run.founders, 245);
    assert.equal(run.census.length, 1);
    const c = run.census[0];
    assert.equal(c.year, 1);
    assert.ok(c.launches > 0 && c.orchards > 0);
    assert.ok(c.hungryHours > 0 && c.hungryHours < c.personHours);
    assert.ok(c.shoreFruit > 0 && c.wildFruit > 0 && c.orchardFruit > 0);
  }

  // The ordinary headless journal at H672 includes child shares of field meals.
  const [normal, control] = runs.map((run) => run.census[0]);
  assert.equal(normal.incidents, 137796);
  assert.equal(normal.sown, 234);
  assert.equal(normal.ripened, 423);
  assert.equal(normal.eaten, 61);
  assert.equal(normal.lostRipe, 362);
  assert.equal(normal.starved, 7);
  assert.equal(normal.shoreFruit + normal.wildFruit + normal.orchardFruit, 3964);
  assert.equal(
    control.sown + control.replanted + control.ripened + control.eaten + control.fieldHours,
    0,
  );
});

test("Current rules suppress both kinds of sowing, not boats, orchards or granaries", () => {
  const runs = run("--agriculture", "frontier-106", "--seed", "2326", "--years", "3");
  assert.deepEqual(
    runs.map((r) => r.rows),
    [true, false],
  );
  for (const run of runs) {
    assert.equal(run.rules, "frontier-106");
    assert.equal(run.seed, 2326);
    assert.equal(run.founders, 127);
    const [c] = run.census;
    assert.equal(c.year, 3);
    assert.ok(c.launches > 0 && c.orchards > 0 && c.walks > 0);
    assert.ok(c.hungryHours > 0 && c.hungryHours < c.personHours);
    assert.equal(c.deposits, c.expired + c.roof + c.ruins + c.meals + c.packed + c.remaining);
    assert.equal(c.packed, c.travellingMeals + c.travellingLosses + c.inTransit);
  }
  const [on, off] = runs.map((r) => r.census[0]);
  assert.deepEqual(
    [on.sown, on.replanted, on.sownFields, on.storedRows, on.storedFields],
    [173, 1, 72, 30, 132],
  );
  assert.deepEqual([on.deposits, on.meals, on.travellingMeals, on.remaining], [411, 68, 6, 13]);
  assert.equal(
    off.sown + off.replanted + off.sownFields + off.rowMeals + off.fieldMeals +
      off.storedRows + off.storedFields,
    0,
  );
  assert.deepEqual([off.deposits, off.meals, off.travellingMeals, off.remaining], [335, 57, 16, 13]);
});

test("Crop storage counts each portion once after it leaves the field", () => {
  const [before, after] = pair("--crop-storage");
  assert.equal(before.rules, "frontier-79");
  assert.equal(after.rules, "frontier-80");
  assert.equal(before.founders, after.founders);
  assert.equal(before.census[0].incidents, 137796);
  const [c] = after.census;
  const [s] = after.storage;
  assert.equal(c.ripened, c.eaten + c.keptSeed + c.lostRipe + c.standing + s.deposited);
  assert.equal(s.deposited, s.meals + s.trailMeals + s.fodder + s.resown + s.losses + s.pending);
  assert.deepEqual([s.deposited, s.meals, s.losses, s.fodder], [28, 7, 18, 3]);
  assert.equal(c.shoreFruit + c.wildFruit + c.orchardFruit, 3974);
});

test("Waiting for the grower moves fewer portions and still accounts for each one", () => {
  const [before, after] = pair("--grower-first");
  assert.equal(before.rules, "frontier-80");
  assert.equal(after.rules, "frontier-81");
  assert.equal(before.founders, after.founders);
  assert.equal(before.census[0].incidents, 136374);
  for (const { census, storage } of [before, after]) {
    const [c] = census;
    const [s] = storage;
    assert.equal(c.ripened, c.eaten + c.keptSeed + c.lostRipe + c.standing + s.deposited);
    assert.equal(
      s.deposited,
      s.meals + s.trailMeals + s.fodder + s.resown + s.losses + s.pending,
    );
  }
  assert.deepEqual([before.storage[0].deposited, after.storage[0].deposited], [28, 23]);
});
