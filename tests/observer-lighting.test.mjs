import assert from "node:assert/strict";
import test from "node:test";
import { ambientBeat, fireStage, skyAt } from "../src/observer/lighting.ts";

test("Fire dwindles during the final two hours and stays cold after burnout", () => {
  assert.deepEqual([5, 3, 2, 1, 0, -1].map(fireStage), ["flame", "flame", "embers", "embers", "ash", "ash"]);
});

test("Pause, replay and reduced motion hold a steady pose", () => {
  for (const now of [0, 124, 125, 940]) {
    assert.equal(ambientBeat(now, true, false), 0);
    assert.equal(ambientBeat(now, false, true), 0);
  }
  assert.equal(ambientBeat(0, false, false), ambientBeat(124, false, false));
  assert.notEqual(ambientBeat(124, false, false), ambientBeat(125, false, false));
});

test("Local light follows the recorded hour, without flashing through days at fast speeds", () => {
  const live = { paused: false, secondsPerDay: 60 };
  const noon = skyAt(6, live, false);
  const night = skyAt(18, live, false);
  assert.ok(night.night > noon.night);
  assert.ok(skyAt(12, live, false).dusk > noon.dusk);
  for (const secondsPerDay of [null, 1]) {
    const fast = { paused: false, secondsPerDay };
    for (let hour = 0; hour < 24; hour++) assert.deepEqual(skyAt(hour, fast, false), noon);
    assert.deepEqual(skyAt(42, { ...fast, paused: true }, false), night);
  }
  assert.deepEqual(skyAt(18, live, true), noon);
});
