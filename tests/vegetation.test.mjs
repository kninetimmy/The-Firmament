import assert from "node:assert/strict";
import test from "node:test";
import { grain, growingSeason, growth, meadowPlant, vegetation } from "../src/observer/vegetation.ts";

test("Adjacent terrain shares a patch, but another seed changes the layout", () => {
  const band = Array.from({ length: 24 }, (_, x) => growth(1427, x - 12, 9));
  assert.deepEqual(band, Array.from({ length: 24 }, (_, x) => growth(1427, x - 12, 9)));
  assert.notDeepEqual(band, Array.from({ length: 24 }, (_, x) => growth(1430, x - 12, 9)));
  assert.ok(band.every((density, i) => i === 0 || Math.abs(density - band[i - 1]) < 0.19));
  assert.ok(Math.max(...band) - Math.min(...band) > 0.2);
});

test("Longitude repeats the patch field without a break in growth at the seam", () => {
  const period = 65_536;
  const east = period / 2;
  assert.equal(growth(1427, east - 0.5, -19, period), growth(1427, -east - 0.5, -19, period));
  const at = growth(1427, east, 26, period);
  assert.equal(at, growth(1427, -east, 26, period));
  assert.ok(Math.abs(at - growth(1427, east - 1, 26, period)) < 0.05);
  assert.ok(Math.abs(at - growth(1427, -east + 1, 26, period)) < 0.05);
  assert.notEqual(grain(1427, -32, 7), grain(1427, 32, 7));
});

test("The same meadow flowers in spring and goes quiet in winter", () => {
  assert.equal(growingSeason(undefined), "Summer");
  assert.deepEqual(vegetation(undefined), vegetation("Summer"));
  const density = 0.5;
  assert.equal(meadowPlant("Spring", density), "flowers");
  assert.equal(meadowPlant("Winter", density), "grass");
  assert.equal(meadowPlant("Spring", density), "flowers");
  assert.notDeepEqual(vegetation("Autumn").leaves, vegetation("Summer").leaves);
});
