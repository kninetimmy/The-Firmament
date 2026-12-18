import assert from "node:assert/strict";
import test from "node:test";
import { households } from "../src/observer/model.ts";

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
