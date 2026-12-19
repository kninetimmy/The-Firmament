import assert from "node:assert/strict";
import test from "node:test";
import { receive } from "../src/observer/live.ts";

const rows = (...added) => ({ added, edits: {} });
const start = {
  revision: "one", from: null, world: { tick: 1 }, detail: { id: 0, memory: [1] },
  people: rows({ id: 0, memory: [] }, { id: 1, memory: [] }), moves: [],
  patches: rows({ id: 0, portions: 1 }), shelters: null, camps: null, fellings: rows(), rememberedSites: rows([], []),
};

test("the previous live view stays intact when the next person and hour arrive", () => {
  const old = receive(start);
  const next = receive({
    ...start, from: "one", revision: "two", world: { tick: 2 }, detail: { id: 1, memory: [2] },
    people: rows({id: 2}), moves: [{id: 0, hunger: 42}],
    rememberedSites: { added: [[]], edits: { 1: [{ x: 3, y: 5 }] } },
    patches: { added: [{id: 1}], edits: {0: {id: 0, portions: 0}} },
  }, old);
  assert.deepEqual(old.world.people[0].memory, [1]);
  assert.equal(old.world.patches[0].portions, 1);
  assert.equal(old.world.people.length, 2);
  assert.equal(next.world.people[0].hunger, 42);
  assert.deepEqual(next.world.people[0].memory, []);
  assert.deepEqual(next.world.people[1].memory, [2]);
  assert.equal(next.world.people[2].id, 2);
  assert.deepEqual(next.world.rememberedSites[1], [{ x: 3, y: 5 }]);
  assert.equal(next.world.patches[0].portions, 0);
  assert.equal(next.world.patches[1].id, 1);
  assert.equal(next.world.camps, undefined);
  assert.deepEqual(next.world.fellings, []);
});

test("reject an unrelated delta, accept a replacement host's complete frame", () => {
  const old = receive(start);
  assert.throws(() => receive({ ...start, from: "other" }, old), /map/i);
  assert.throws(() => receive({ ...start, from: "one", moves: [{ id: 22 }] }, old), /map/i);
  assert.equal(receive(start, old).world.people.length, 2);
});
