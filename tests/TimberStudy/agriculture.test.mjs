import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { readFileSync } from "node:fs";
import test from "node:test";
import { fileURLToPath } from "node:url";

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
  const archive = new URL("../../docs/studies/granary/access.jsonl", import.meta.url);
  const first = JSON.parse(readFileSync(archive, "utf8").split(/\r?\n/)[0]);
  assert.deepEqual(
    runs.map((r) => r.rows),
    [true, false],
  );
  for (const run of runs) {
    assert.equal(run.rules, "frontier-106");
    assert.equal(run.seed, 2326);
    assert.equal(run.founders, 127);
    const [c] = run.census;
    assert.deepEqual(Object.keys(c), Object.keys(first.census[0]));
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

test("The sowing census follows one history, counting teachers and pupils separately", () => {
  const runs = run("--sowing", "frontier-109", "--seed", "9006", "--years", "1");
  assert.equal(runs.length, 1);
  const [c] = runs[0].census;
  assert.ok(c.firstFind > 0 && c.firstFind < c.firstRow && c.firstRow < c.firstLesson);
  assert.ok(c.sown > 0 && c.teachers > 0 && c.teachers <= c.pupils);
  assert.ok(c.pupilGrowers <= c.pupils && c.knowers <= c.finds + c.pupils);
  assert.ok(c.rediscoveries <= c.losses && c.occupiedRoofs > 0);
  assert.ok(c.hungryHours > 0 && c.hungryHours < c.personHours);
});

test("Technology outcomes reconcile with the frontier-126 journal and shelf observations", () => {
  const [{ census: [c] }] = run("--sowing", "frontier-126", "--seed", "9006", "--years", "3");
  assert.deepEqual([c.incidents, c.living, c.starved, c.hungryHours], [260207, 237, 9, 12401]);
  const { cooling, freight, votes, illnesses, sea } = c.outcomes;
  assert.equal(c.practices.CooledFruit.uses, 177);
  assert.equal(Object.values(cooling).reduce((a, b) => a + b, 0), 177);
  assert.deepEqual([cooling.eatenAfter, cooling.expired, cooling.withdrawn], [66, 74, 23]);
  assert.deepEqual([freight.attempts, freight.deliveries, freight.empty], [22, 22, 0]);
  assert.deepEqual([freight.lanesUsed, freight.railLoads, freight.fullRailLoads], [1, 3, 3]);
  assert.equal(freight.portions, 48);
  assert.deepEqual([sea.voyages, sea.provisions, sea.occupiedPorts], [2, 6, 0]);
  assert.deepEqual([votes, illnesses], [300, 14]);
});

test("The published technology comparison includes all pairs and reproduces Finn's world", () => {
  const folder = new URL("../../docs/studies/technology/", import.meta.url);
  const rows = readFileSync(new URL("census.jsonl", folder), "utf8")
    .trim()
    .split(/\r?\n/)
    .map((line) => JSON.parse(line));
  const keys = new Set(rows.map(({ rules, seed, year }) => `${rules}/${seed}/${year}`));
  assert.equal(rows.length, 60);
  for (const seed of [9006, 2339, 46879613, 2473])
    for (let version = 126; version <= 132; version++)
      assert.ok(keys.has(`frontier-${version}/${seed}/40`));
  for (let seed = 24001; seed <= 24016; seed++)
    for (const version of [126, 132]) assert.ok(keys.has(`frontier-${version}/${seed}/4`));

  const [history] = run("--sowing", "frontier-132", "--seed", "24001", "--years", "4");
  const actual = execFileSync(process.execPath, [fileURLToPath(new URL("collect.mjs", folder))], {
    input: JSON.stringify(history),
    encoding: "utf8",
  });
  const expected = rows.find((row) => row.rules === "frontier-132" && row.seed === 24001);
  assert.deepEqual(JSON.parse(actual), expected);
});

test("The four access pairs reconcile with the independent 40-year granary counts", () => {
  const path = new URL("../../docs/studies/granary/access.jsonl", import.meta.url);
  const runs = readFileSync(path, "utf8")
    .trim()
    .split(/\r?\n/)
    .map((line) => JSON.parse(line));
  const sum = (values) => values.reduce((a, b) => a + b, 0);
  const total = (table) => sum(Object.values(table).flatMap(Object.values));
  const column = (table, key) => sum(Object.values(table).map((row) => row[key] ?? 0));
  let deposits = 0, lost = 0, farm = 0, farmLost = 0;
  assert.deepEqual(
    runs.map((r) => [r.seed, r.rows]),
    [1667, 2326, 2330, 11608202].flatMap((seed) => [
      [seed, true],
      [seed, false],
    ]),
  );
  for (const [i, r] of runs.entries()) {
    assert.equal(r.rules, "frontier-106");
    if (!r.rows) assert.equal(r.founders, runs[i - 1].founders);
    const c = r.census.at(-1);
    const { choices, distances, gates, outcomes, missed } = r.access;
    assert.equal(c.year, 40);
    assert.equal(r.access.entryThrough, 2688);
    assert.equal(r.census[0].year, 4);
    assert.equal(total(r.access.entryHours), r.census[0].deposits);
    for (const histogram of Object.values(r.access.entryHours))
      assert.ok(Object.keys(histogram).every((hours) => Number(hours) > 1));
    assert.equal(sum(Object.values(distances)), choices);
    assert.equal(total(gates), choices);
    assert.equal(sum(Object.values(gates.here)), distances[0]);
    assert.equal(sum(Object.values(gates.next)), distances[1]);
    assert.equal(column(gates, "meal"), c.meals);
    assert.equal(column(gates, "walk"), c.walks);
    assert.equal(total(missed), c.expired + c.roof + c.ruins);
    assert.equal(total(outcomes), c.deposits);
    assert.equal(c.travellingMeals + c.travellingLosses + c.inTransit, c.packed);
    for (const key of ["expired", "roof", "ruins", "packed", "remaining", "meal"])
      assert.equal(column(outcomes, key), key === "meal" ? c.meals : c[key]);
    for (const [source, row] of Object.entries(outcomes)) {
      if (!/^(row|field)\./.test(source)) continue;
      assert.ok(r.rows);
      farm += sum(Object.values(row));
      farmLost += (row.expired ?? 0) + (row.roof ?? 0) + (row.ruins ?? 0);
    }
    if (r.rows) {
      deposits += c.deposits;
      lost += c.expired + c.roof + c.ruins;
    }
  }
  assert.deepEqual([deposits, lost, farm, farmLost], [49556, 44909, 17407, 16980]);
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
