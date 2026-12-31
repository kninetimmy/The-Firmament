// Read one TimberStudy --sowing result per line; keep the final census.
import assert from "node:assert/strict";
import { createInterface } from "node:readline";

const seen = new Set();
for await (const line of createInterface({ input: process.stdin })) {
  if (!line.trim()) continue;
  const { seed, rules, census } = JSON.parse(line);
  const {
    year, living, starved, hungryHours, personHours, ports, practices, outcomes,
  } = census.at(-1);
  const key = `${seed}/${rules}/${year}`;
  assert.ok(!seen.has(key), `Duplicate census: ${key}`);
  seen.add(key);

  const { cooling, freight, sea, votes, illnesses, commonHarvests, earlyMeals } = outcomes;
  const wraps = practices.CooledFruit.uses;
  const laid = practices.LaidWagonway.uses;
  const caulked = practices.CaulkedHull.uses;
  assert.equal(Object.values(cooling).reduce((sum, n) => sum + n, 0), wraps, key);
  assert.equal(freight.attempts, freight.deliveries + freight.empty, key);
  assert.ok(freight.lanesUsed <= laid && freight.fullRailLoads <= freight.railLoads, key);
  assert.ok(earlyMeals <= cooling.eatenAfter && hungryHours <= personHours, key);
  assert.equal(sea.provisions, 3 * sea.voyages, key);

  console.log(JSON.stringify({
    seed, rules, year, living, starved, hungryHours, personHours, illnesses, votes, commonHarvests,
    wraps, earlyMeals, cooling, laid, freight, ports, caulked, sea,
  }));
}
assert.ok(seen.size, "Expected at least one --sowing census");
