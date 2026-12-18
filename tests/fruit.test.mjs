import assert from "node:assert/strict";
import test from "node:test";
import { foodWalkTarget, fruitLabel, fruitStock } from "../src/observer/fruit.ts";

test("The comparison and map follow the food walk even when its label changes", () => {
  assert.equal(foodWalkTarget({ code: "SeekFood", patchId: 0, action: "Heading for the bank" }), 0);
  for (const code of ["CheckFood", "SeekWood", "SeekRiver", "SeekWater", "Ate"]) {
    assert.equal(foodWalkTarget({ code, patchId: 4, action: "Seeking Bend pears" }), undefined);
  }
  assert.equal(foodWalkTarget({ code: "SeekFood", patchId: null }), undefined);
});

test("Gwen remembers fruit Hale ate, and has no view of Bend pears", () => {
  const world = { patches: [{ id: 0, portions: 0 }, { id: 4, portions: 4 }] };
  const gwen = { memory: [{ patchId: 0, portions: 1, tick: 52 }] };
  const remembered = fruitStock(world, gwen);
  assert.equal(remembered.has(4), false);
  assert.equal(fruitLabel("Redcurrant bank", remembered.get(0), 56), "Redcurrant bank · 1 · last seen H52");
  const actual = fruitStock(world);
  assert.equal(fruitLabel("Redcurrant bank", actual.get(0), 56), "Redcurrant bank · empty · H56");
  assert.equal(actual.get(4).portions, 4);
});

test("A sighting of an empty patch remains distinct from no sighting, even at hour zero", () => {
  const world = { patches: [{ id: 0, portions: 1 }] };
  const witness = { memory: [{ patchId: 0, portions: 0, tick: 0 }] };
  assert.equal(fruitLabel("Bank", fruitStock(world, witness).get(0), 24), "Bank · empty · last seen H0");
  assert.equal(fruitStock(world, { memory: [] }).size, 0);
  assert.equal(fruitStock(world).get(0).portions, 1);
});

test("Only actual, renewing blackberries show the summer schedule", () => {
  const bush = { id: 7, isBlackberry: true, regrowHours: 24, portions: 0 };
  const world = { patches: [bush] };
  const mara = { memory: [{ patchId: 7, portions: 4, tick: 179 }] };
  const label = (stock) => fruitLabel("Blackberries", stock.get(7), 622);
  assert.equal(label(fruitStock(world)), "Blackberries · empty · H622 · Regrows in summer");
  assert.equal(label(fruitStock(world, mara)), "Blackberries · 4 · last seen H179");
  bush.regrowHours = 0;
  assert.equal(label(fruitStock(world)), "Blackberries · empty · H622");
});
