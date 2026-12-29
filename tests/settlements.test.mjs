import assert from "node:assert/strict";
import test from "node:test";
import { campConnections, campLabel, campStatus, households, orchardAt } from "../src/observer/model.ts";

test("Founding journeys link each camp to its source and direct branches, even after decay", () => {
  const first = { site: { x: 3, y: -2 }, lastUsed: 50, decayHours: 48 };
  const branch = (x, y, source) => ({ site: { x, y }, origin: { from: { ...source.site } } });
  const second = branch(3, 17, first);
  const third = branch(-8, 17, second);
  const sibling = branch(25, -2, first);
  const unrelated = { site: { x: 25, y: 17 }, origin: null };
  const world = { tick: 150, camps: [first, second, third, sibling, unrelated] };
  assert.deepEqual(campConnections(world, first), { source: undefined, branches: [second, sibling] });
  assert.deepEqual(campConnections(world, second), { source: first, branches: [third] });
  assert.deepEqual(campConnections(world, third), { source: second, branches: [] });
  assert.deepEqual(campConnections(world, unrelated), { source: undefined, branches: [] });
});

test("A camp includes absent residents and children in their care, but not visitors", () => {
  const site = { x: 10, y: -6 };
  const other = { x: 10, y: -9 };
  const person = { goal: { code: "Ate", action: "Ate" }, at: site };
  const world = {
    tick: 100,
    careHours: 50,
    people: [
      { ...person, id: 0, at: other, base: { site } },
      { ...person, id: 1, base: { site: other } },
      { ...person, id: 2, bornAt: 60, parentId: 1, caregiver: { personId: 0 } },
      { ...person, id: 3, bornAt: 51, parentId: 0 },
      { ...person, id: 4, bornAt: 50, parentId: 0 },
      { ...person, id: 5, bornAt: 60, parentId: 0, goal: { code: "Starved", action: "Died", since: 85 } },
    ],
  };
  assert.deepEqual(households(world, site).map((p) => p.id), [0, 2, 3]);
  assert.deepEqual(households(world, other).map((p) => p.id), [1]);
});

test("A well can predate a bed and outlast it without becoming a ruined settlement", () => {
  const well = { diggerId: 0, dugAt: 10 };
  const marker = { uses: 0, lastUsed: 10, decayHours: 48, well };
  assert.equal(campLabel(marker, 80), "Standalone well");
  assert.equal(campStatus(marker, 80, false), "camps");
  const bed = { ...marker, uses: 1, lastUsed: 80, shelter: { covered: true } };
  assert.equal(campLabel(bed, 80), "Shared roof with well");
  assert.equal(campLabel(bed, 128), "Stone ring with well");
  assert.equal(campLabel({ ...bed, well: undefined }, 128), "Stone ring");
});

test("A well is named for its condition, alone or beside a bed", () => {
  const marker = { uses: 0, lastUsed: 10, decayHours: 48 };
  const names = { hole: "Water hole", lined: "Stone well", maintained: "Maintained well", silted: "Silted well" };
  for (const [stage, name] of Object.entries(names)) {
    const well = { diggerId: 0, dugAt: 10, stage };
    assert.equal(campLabel({ ...marker, well }, 80), name);
    assert.equal(campLabel({ ...marker, uses: 1, well }, 80), `Stone ring with ${name.toLowerCase()}`);
    assert.equal(campLabel({ ...marker, uses: 1, well, debris: {} }, 80), `Fallen frame with ${name.toLowerCase()}`);
  }
});
test("Only the orchard planted on this site belongs in its settlement record", () => {
  const site = { x: 3, y: -2 };
  const orchard = { growerId: 2, seedPatchId: 0, sownAt: 12, ripeAt: 36 };
  const planted = { site: { ...site }, orchard, portions: 0 };
  const world = { patches: [{ site: { x: 4, y: -2 }, orchard }, planted, { site: { x: 2, y: -2 } }] };
  assert.equal(orchardAt(world, site), planted);
  assert.equal(orchardAt(world, { x: 2, y: -2 }), undefined);
});
