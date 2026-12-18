import assert from "node:assert/strict";
import test from "node:test";
import { regionIndex } from "../src/observer/regions.ts";

test("The regional survey maps negative coordinates, the equator and the date line", () => {
  const grid = { regionSize: 2048, columns: 32, regions: Array(512) };
  assert.equal(regionIndex(grid, { x: -32768, y: -16384 }), 0);
  assert.equal(regionIndex(grid, { x: 32767, y: 16383 }), 511);
  assert.equal(regionIndex(grid, { x: -1, y: -1 }), 239);
  assert.equal(regionIndex(grid, { x: 0, y: 0 }), 272);
  assert.equal(regionIndex(grid, { x: 16384, y: -16384 }), 24);
});
