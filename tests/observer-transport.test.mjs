import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { townTrace } = await import("../src/observer/towns.ts");
hooks.deregister();

const site = { x: 4, y: 9 };
const people = [{ name: "Mina" }, { name: "Vale" }, { name: "Rae" }];
const plain = {
  site, lastUsed: 60, decayHours: 168, shelter: { covered: true },
  freight: { trips: 3, wheelAt: 8, builtAt: 10, loads: 1, repairedAt: 23 },
  roadworks: {
    gradedAt: 12, stationAt: null,
    bridge: { builtAt: 14, deck: { x: 5, y: 9 }, landing: { x: 6, y: 9 } },
  },
};
const { freight, roadworks } = plain;
const improved = {
  ...plain,
  freight: { ...freight, tendedAt: 40 },
  roadworks: { ...roadworks, bridge: { ...roadworks.bridge, bracedAt: 45 }, wagonwayAt: 50 },
};
const events = [
  [14, 0, "BuiltBridge"], [23, 1, "RepairedCart"], [30, 0, "TendedAxle"], [40, 2, "TendedAxle"],
  [45, 1, "BracedBridge"], [50, 0, "LaidWagonway"],
].map(([tick, personId, code]) => ({ tick, personId, code, detail: `${code} at ${tick}`, campSite: site }));
const world = { tick: 60, people, events };

function summary(camp) {
  let row;
  townTrace(world, camp, assert.fail, (...records) => { row = records; });
  return row;
}
function journal(camp, record = events) {
  const links = [];
  townTrace({ ...world, events: record }, camp, (...link) => links.push(link));
  return links;
}

test("a serviced axle counts its loads from the service until the axle is replaced", () => {
  assert.match(summary(improved)[1], /1\/3 loads since axle service H40/);
  assert.doesNotMatch(summary(improved)[1], /on this axle/);
  const split = { ...improved, freight: { ...improved.freight, loads: 3 } };
  assert.match(summary(split)[1], /3\/3 loads since axle service H40 · Split axle needs timber/);
  // An older service leaves its event behind, but the new axle hasn't been turned.
  const replaced = { ...improved, freight: { ...freight, repairedAt: 55, loads: 0 } };
  assert.match(summary(replaced)[1], /0\/3 loads on this axle/);
  assert.ok(!journal(replaced).some(([label]) => label.startsWith("Axle serviced")));
});

test("axle service, bridge braces and wooden rails link to the workers who did them", () => {
  const [tags, condition] = summary(improved);
  assert.match(tags, /Graded road · Bridge · Wooden rails/);
  assert.match(condition, /Bridge braced H45 · Wooden rails laid H50/);
  const links = journal(improved);
  for (const expected of [
    ["Axle serviced · Rae · H40", 40, 2, "TendedAxle at 40"],
    ["Bridge braced · Vale · H45", 45, 1, "BracedBridge at 45"],
    ["Wooden rails · Mina · H50", 50, 0, "LaidWagonway at 50"],
  ]) assert.deepEqual(links.find(([label]) => label === expected[0]), expected);
  // A founding cart can arrive already serviced. Its old camp keeps that entry.
  const elsewhere = events.map((e) => ({ ...e, campSite: { x: 0, y: 0 } }));
  assert.deepEqual(journal(improved, elsewhere), []);
});

test("a world without the new transport work keeps its old records", () => {
  assert.deepEqual(summary(plain), [
    "Freight · Wheels · Cart · Graded road · Bridge",
    "3+ deliveries · 1/3 loads on this axle",
  ]);
  assert.deepEqual(journal(plain).map(([label]) => label), [
    "Axle replaced · Vale · H23", "Bridge · Mina · H14",
  ]);
});
