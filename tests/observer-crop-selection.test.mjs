import assert from "node:assert/strict";
import test from "node:test";
import { seedTrace } from "../src/observer/crop-selection.ts";

const site = { x: -2002, y: 7789 };
const twinSeed = { growerId: 0, seedPatchId: 0, sownAt: 433, keptAt: 465 };

function trace(camp, events = []) {
  const people = [{ name: "Esme Hill" }, { name: "Lio Brook" }];
  const patches = [{ name: "Bank pears" }];
  const links = [];
  seedTrace({ people, patches, events }, { site, ...camp }, (...link) => links.push(link));
  return links;
}

test("The seed portion links to selection and the parent row, not a second meal", () => {
  assert.deepEqual(trace({}), []);
  const kept = trace({ twinSeed });
  assert.deepEqual(kept.map(([, hour, id]) => [hour, id]), [[465, 0], [433, 0]]);
  assert.match(kept[0][0], /Seed kept by Esme Hill/);
  assert.match(kept[0][3], /not a meal.*Frost/);
  assert.match(kept[1][3], /Bank pears/);
  const planted = trace({ field: { growerId: 1, twinSeed } });
  assert.equal(planted.length, 1);
  assert.match(planted[0][0], /Paired fruit.*Esme Hill/);
  assert.deepEqual(planted[0].slice(1, 3), [465, 0]);
  assert.match(planted[0][3], /H433.*extra portion/);
  const ripe = trace({ field: { growerId: 1, twinSeed, yield: 3, portions: 2 } });
  assert.match(ripe[0][3], /added one of the 3 portions/);
});

test("A lost lot no longer appears as stored and the loss links to this camp only", () => {
  const loss = {
    campSite: site, code: "LostSeed", kind: "Lost the saved seed", tick: 504,
    personId: 0, detail: "Winter frost ruined the paired-fruit seed kept at hour 465.", twinSeed,
  };
  const nearby = { ...loss, personId: 1, campSite: { ...site, x: site.x + 1 } };
  const ordinary = { ...loss, code: "CropFailed", twinSeed: undefined };
  assert.deepEqual(trace({}, [nearby, ordinary]), []);
  assert.deepEqual(trace({ lastSeedLoss: loss }, [nearby, ordinary]), [
    ["Lost the saved seed · H504", 504, 0, loss.detail],
  ]);
  assert.deepEqual(trace({ lastSeedLoss: loss }, []), trace({ lastSeedLoss: loss }, [loss]));
});
