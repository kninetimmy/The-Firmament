import assert from "node:assert/strict";
import test from "node:test";
import { soilTrace } from "../src/observer/soil.ts";

const lastCrop = { personId: 1, tick: 149 };
const source = { personId: 0, tick: 207 };
const work = { personId: 1, tick: 231 };
const world = { people: [{ name: "Nell" }, { name: "Yara" }] };

function links(soil, field) {
  const trace = [];
  soilTrace(world, { soil, field }, (...link) => trace.push(link));
  return trace;
}

test("Soil records follow a growing cover crop through rotation and back to its grower", () => {
  assert.deepEqual(links(undefined), []);
  const cover = links({ lastCrop, fertility: 1, clover: source });
  assert.match(cover[0][3], /Clover growing/);
  assert.match(cover[1][3], /H231/);
  const turned = links({ lastCrop, fertility: 3, recovery: { code: "TurnedClover", work, source } });
  assert.deepEqual(turned.map(([, hour, id]) => [hour, id]), [[149, 1], [231, 1], [207, 0]]);
  assert.match(turned[1][0], /Clover dug in/);
  assert.match(turned[2][3], /Nell/);
});

test("The inspector distinguishes a feeding from a fallow recovery and shows thin rows", () => {
  const manure = links({ lastCrop, fertility: 3, recovery: { code: "SpreadManure", work, source } });
  assert.match(manure[2][0], /Goats fed/);
  assert.deepEqual(manure[2].slice(1), [207, 0, "Nell"]);
  const resting = links({ lastCrop, fertility: 1, bareSince: 231, recovery: { code: "FallowRecovery", work } });
  assert.match(resting[0][3], /Next recovery at H303/);
  assert.equal(resting.length, 2);
  assert.match(links({ lastCrop, fertility: 1 }, { portions: 0 })[0][3], /Thin soil/);
  assert.doesNotMatch(links({ lastCrop, fertility: 1 }, { portions: 2 })[0][3], /Thin soil/);
});
