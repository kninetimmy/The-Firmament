import assert from "node:assert/strict";
import test from "node:test";
import { lifeStory } from "../src/observer/life-story.ts";

const bank = { x: 15088, y: -7627 };
const fiber = { bank, cutAt: 504, wovenAt: null, hoursLeft: 0, lastWornAt: null, timberAt: null };
const cloak = { ...fiber, wovenAt: 505, hoursLeft: 7, lastWornAt: 544, timberAt: 544 };
const story = (cloak) => lifeStory({ events: [] }, { id: 85, cloak }, true);

test("A bundle is not yet insulation, and older journals need no clothing entry", () => {
  assert.deepEqual(story(undefined), []);
  const [entry] = story(fiber);
  assert.match(entry.notes[0].detail, /hour of weaving/);
  assert.match(entry.notes[0].links[0].label, /Cut reeds at \(15088, -7627\) · H504/);
  assert.equal(entry.notes[0].links.length, 1);
});

test("Ari's timber work links back to the reeds and weaving without the full event trail", () => {
  const [entry] = story(cloak);
  assert.equal(entry.heading, "Reed cloak");
  assert.match(entry.notes[0].detail, /7 hours of insulation/);
  assert.deepEqual(entry.notes[0].links.map(l => l.hour), [504, 505, 544]);
  assert.match(entry.notes[0].links[2].label, /timber trail/);
  const [worn] = story({ ...cloak, hoursLeft: 0, lastWornAt: 551 });
  assert.match(worn.notes[0].detail, /Snow costs extra fatigue/);
  assert.deepEqual(worn.notes[0].links.map(l => l.hour), [504, 505, 544, 551]);
});
