import assert from "node:assert/strict";
import test from "node:test";
import { lifeStory } from "../src/observer/life-story.ts";
import { campStatus, shelterLesson } from "../src/observer/model.ts";

const bank = { x: 3, y: -2 };
const water = { x: 3, y: -3 };
const teacher = { id: 0, name: "Ari", pursuit: { aim: "Teach", since: 0 } };

test("A camp lesson follows the recorded discovery even after moving home", () => {
  const person = { id: 1, lesson: { teacherId: null, tick: 20 } };
  const study = { personId: 1, tick: 20, code: "Study", detail: "Traced the beam at camp." };
  const events = [{ ...study, personId: 0, detail: "Studied two tree forks." }, study];
  assert.equal(shelterLesson({ events }, person), study.detail);
  assert.equal(shelterLesson({ events: [] }, person), "Worked out how two supports can carry a roof.");
});

test("The bank that sparked a question remains accessible after a change of aim", () => {
  const person = {
    ...teacher,
    pursuit: { aim: "Provide", since: 57, curiosity: { water, seenAt: 24 } },
  };
  const [aim] = lifeStory({ people: [person] }, person, true);
  assert.match(aim.notes[1].detail, /\(3, -3\)/);
  assert.deepEqual(aim.notes.map((n) => n.links[0].hour), [57, 24]);
});

test("A pupil links to the lesson and the teacher's own practice; the teacher links back", () => {
  const pupil = {
    id: 1,
    name: "Uma",
    pursuit: {
      aim: "Build",
      since: 1,
      building: {
        practice: 0,
        practicedAt: null,
        lesson: { teacherId: 0, tick: 9, practicedAt: 7 },
      },
    },
  };
  const world = { people: [teacher, pupil] };
  const [aim, skills] = lifeStory(world, pupil, true);
  assert.equal(aim.notes[0].detail, "Get a roof up before it’s time to sleep.");
  assert.match(skills.notes[0].detail, /hasn’t tried/);
  assert.deepEqual(
    skills.notes[0].links.map(({ hour, person }) => [hour, person]),
    [[9, undefined], [7, 0]],
  );
  const [teacherAim, taught] = lifeStory(world, teacher, true);
  assert.equal(teacherAim.notes[0].links[0].hour, 0);
  assert.deepEqual(taught.notes[0].links[0], {
    label: "Uma · Roof building · H9",
    hour: 9,
    person: 1,
  });
});

test("Pressure remembers the old scene, and a member revisits the leader's departure", () => {
  const pressure = { since: 8, site: bank, witnesses: 2, portions: 0 };
  const pupil = { id: 1, at: water, pressure };
  const world = { people: [teacher, pupil], patches: [{ name: "Bank pears" }] };
  assert.match(
    lifeStory(world, pupil, true)[0].notes[0].detail,
    /At \(3, -2\), saw 2 other people and 0 portions/,
  );
  const trek = {
    since: 12,
    from: bank,
    leaderId: 0,
    partnerId: 0,
    food: { patchId: 0, packedAt: 12, spoilsAt: 24 },
    lastWater: null,
  };
  const [expedition] = lifeStory(world, { ...pupil, pressure: undefined, trek }, true);
  assert.match(expedition.notes[0].detail, /With Ari, who leads.*Bank pears.*H24/);
  assert.deepEqual(
    expedition.notes[0].links.map(({ hour, person }) => [hour, person]),
    [[12, 0], [undefined, 0]],
  );
});

test("A trek from camp distinguishes a carried drink from the last sighting of water", () => {
  const trek = { since: 12, from: bank, fromCamp: true, leaderId: 0, partnerId: 1, lastWater: 14 };
  const world = { people: [teacher, { id: 1, name: "Uma" }] };
  const detail = (trek) => lifeStory(world, { ...teacher, trek }, true)[0].notes[0].detail;
  assert.match(
    detail({ ...trek, waterFrom: water }),
    /Set out from camp at \(3, -2\).*Carrying one drink from \(3, -3\)/,
  );
  assert.doesNotMatch(detail(trek), /Carrying one drink/);
  assert.match(detail(trek), /Last saw fresh water at H14/);
});

test("An explorer can retrace the decision to turn for a bed away from the packing site", () => {
  const exploration = { home: bank, trailAtDeparture: 1, turnedAt: null };
  const trek = { since: 12, from: { x: 5, y: 2 }, leaderId: 0, exploration };
  const person = { id: 0, trek, trail: [bank, { x: 4, y: -2 }] };
  const [out] = lifeStory({}, person, true);
  assert.equal(out.heading, "Exploring on foot");
  assert.match(out.notes[0].detail, /from \(5, 2\).*Added 1 new step /);
  const live = { id: 0, trek, trailLength: person.trail.length };
  assert.deepEqual(lifeStory({}, live, true), [out]);
  assert.deepEqual(out.notes[0].links.map((link) => link.hour), [12]);
  exploration.turnedAt = 72;
  const [back] = lifeStory({}, person, true);
  assert.equal(back.heading, "Returning to (3, -2)");
  assert.deepEqual(back.notes[0].links.map((link) => link.hour), [12, 72]);
});

test("A returning boat stays afloat at route index zero; absent records leave older journals alone", () => {
  const old = { id: 0, at: water };
  assert.deepEqual(lifeStory({ people: [old] }, old, true), []);
  const sailor = {
    ...old,
    boat: { launch: bank, timber: true },
    voyage: { since: 32, returnIndex: 0, fishFrom: water, waterFrom: null },
  };
  const [voyage] = lifeStory({ people: [sailor] }, sailor, true);
  assert.equal(voyage.heading, "Aboard a dugout");
  assert.match(voyage.notes[0].detail, /Heading back to shore.*One fish aboard/);
  assert.equal(voyage.notes[0].links[0].hour, 32);
  assert.deepEqual(lifeStory({ people: [sailor] }, sailor, false), []);
});

test("A reasonably fresh camp can have residents; a decayed camp counts as a ruin", () => {
  const camp = { lastUsed: 10, decayHours: 16 };
  assert.equal(campStatus(camp, 25, true), "inhabited");
  assert.equal(campStatus(camp, 25, false), "camps");
  assert.equal(campStatus(camp, 26, true), "ruins");
});

test("An ashore sailor keeps the mooring and cargo separate from their own position", () => {
  const cargo = { patchId: 0, packedAt: 35, spoilsAt: 59 };
  const sailor = { at: bank, voyage: { since: 31, course: [water], ashore: 0, cargo } };
  const [story] = lifeStory({ patches: [{ name: "Far pears" }] }, sailor, true);
  assert.equal(story.heading, "On the far bank");
  assert.match(story.notes[0].detail, /moored at \(3, -3\).*Far pears.*H59/);
  assert.deepEqual(story.notes[0].links.map((l) => l.hour), [31, 35]);
});

test("A caravan reports dried and fresh food separately and can revisit the coast and planting", () => {
  const caravan = {
    course: [bank, water],
    stores: [{ patchId: 0, packedAt: 12, driedAt: 13, spoilsAt: 348 }],
    drinks: 0,
    coastAt: 15,
    orchard: 1,
  };
  const trek = { since: 12, from: bank, leaderId: 0, caravan, food: { patchId: 0, packedAt: 18 } };
  const person = { id: 0, at: water, trek, knownWells: [bank] };
  const patches = [{ name: "Bank pears" }, { orchard: { sownAt: 16, growerId: 0, ripeAt: 40 } }];
  const [trip, wells] = lifeStory({ tick: 18, patches }, person, true);
  assert.equal(trip.heading, "Overland caravan");
  assert.match(trip.notes[0].detail, /From \(3, -2\).*Now \(3, -3\).*1 step/);
  assert.match(trip.notes[0].detail, /1 dried portion.*0 drinks.*Fresh portion from Bank pears/);
  assert.match(trip.notes[0].detail, /Next spoilage H348.*Fruit due H40/);
  assert.deepEqual(trip.notes[0].links.map((l) => l.hour), [12, 18, 13, 15, 16]);
  assert.match(wells.notes[0].detail, /1 well.*\(3, -2\)/);
  assert.equal(wells.notes[0].links[0].history, "Found groundwater");
});

test("Trade follows the road in reverse, and links the original mapper and later teacher", () => {
  const road = { course: [bank, water], mapperId: 1, mappedAt: 8, teacherId: 0, learnedAt: 16 };
  const caravan = { course: [water], stores: [], drinks: 1, trade: { index: 1, returning: false } };
  const trek = { from: water, since: 20, leaderId: 2, caravan };
  const person = { id: 2, at: water, trek, road };
  const world = { people: [teacher, { name: "Uma" }, person] };
  const [out, map] = lifeStory(world, person, true);
  assert.match(out.notes[0].detail, /From \(3, -3\).*To \(3, -2\).*1 step left/);
  assert.deepEqual(out.notes[0].links, [{ label: "Departure · H20", hour: 20, person: 2 }]);
  assert.match(map.notes[0].detail, /\(3, -2\) to \(3, -3\)/);
  assert.match(map.notes[0].links[0].label, /Mapped by Uma/);
  assert.match(map.notes[0].links[1].label, /Taught by Ari/);
  assert.deepEqual(map.notes[0].links.map((l) => [l.person, l.hour]), [[1, 8], [0, 16]]);
  caravan.trade = { index: 0, returning: true };
  const [back] = lifeStory(world, { ...person, at: bank, goal: { code: "MissedTrade" } }, true);
  assert.equal(back.heading, "Returning from trade");
  assert.match(back.notes[0].detail, /From \(3, -2\).*To \(3, -3\).*1 step left/);
  assert.deepEqual(back.notes[0].links, out.notes[0].links);
});

test("A trade stop shortens both legs and links back to the mapper's sighting", () => {
  const road = { course: [{ x: 2, y: -2 }, bank, water], mapperId: 0, mappedAt: 8, stop: { index: 1, seenAt: 6 } };
  const trade = { index: 2, returning: false };
  const trek = { from: water, since: 20, leaderId: 1, caravan: { stores: [], drinks: 1, trade } };
  const person = { id: 1, at: water, trek, road };
  const world = { people: [teacher, person] };
  const [out, map] = lifeStory(world, person, true);
  assert.match(out.notes[0].detail, /To \(3, -2\).*1 step left/);
  const report = map.notes[0].links.at(-1);
  assert.match(report.label, /Resident seen at \(3, -2\)/);
  assert.equal(report.hour, 6);
  assert.equal(report.person, 0);
  trade.index = 1;
  trade.returning = true;
  const [back] = lifeStory(world, { ...person, at: bank }, true);
  assert.match(back.notes[0].detail, /From \(3, -2\).*To \(3, -3\).*1 step left/);
});

test("A buyer can revisit their purchase separately from the original sighting", () => {
  const road = { course: [bank, water], mapperId: 0, mappedAt: 8, stop: { index: 0, seenAt: 6 }, boughtAt: 25 };
  const [memory] = lifeStory({ people: [{ name: "Jem" }] }, { id: 1, road }, true);
  assert.deepEqual(memory.notes[0].links.map(({ hour, person }) => [hour, person]), [[8, 0], [6, 0], [25, 1]]);
});

test("A trade caravan revisits its buyer's recorded wait and missed visit", () => {
  const road = { course: [bank, water], mapperId: 0, mappedAt: 8, stop: { index: 0, seenAt: 6 } };
  const caravan = { stores: [], drinks: 1, trade: { index: 0, returning: false, waitedAt: 21 } };
  const trek = { from: water, since: 20, leaderId: 1, caravan };
  const person = { id: 1, at: bank, trek, road };
  const world = { people: [teacher, person] };
  const departure = { label: "Departure · H20", hour: 20, person: 1 };
  const wait = { label: "Waited for trade · H21", hour: 21, person: 1 };

  const [out] = lifeStory(world, person, true);
  assert.equal(out.heading, "Trading caravan");
  assert.deepEqual(out.notes[0].links, [departure, wait]);

  caravan.trade = { ...caravan.trade, returning: true };
  const [refused] = lifeStory(world, { ...person, goal: { code: "NoDeal" } }, true);
  assert.deepEqual(refused.notes[0].links, [departure, wait]);

  caravan.trade = { ...caravan.trade, missedAt: 22 };
  const [back] = lifeStory(world, person, true);
  assert.equal(back.heading, "Returning from trade");
  assert.deepEqual(back.notes[0].links, [
    departure,
    wait,
    { label: "Missed visit · H22", hour: 22, person: 1 },
  ]);
});

test("Both crew accounts distinguish preparing, sailing, landing and returning", () => {
  const crossing = {
    since: 12, leaderId: 0, mateId: 1, launch: bank, waterFrom: water,
    drinks: 2, food: { patchId: 0 }, ate: false, landedAt: null,
  };
  const mate = { id: 1, name: "Uma", at: bank, crossing };
  const world = { people: [teacher, mate], patches: [{ name: "Bank pears" }] };
  const card = (p) => lifeStory(world, p, true)[0];
  assert.equal(card(mate).heading, "Preparing the ship");
  assert.match(card(mate).notes[0].detail, /Will fill skins/);
  mate.at = water;
  const sailing = card(mate);
  assert.equal(sailing.heading, "Crossing the sea");
  assert.match(sailing.notes[0].label, /Ari.*Uma/);
  assert.match(sailing.notes[0].detail, /Two meals packed.*Bank pears.*2 drinks each/);
  assert.deepEqual(sailing.notes[0].links.map((l) => [l.hour, l.person]), [[12, 0], [undefined, 0]]);
  crossing.landedAt = 42;
  crossing.ate = true;
  const landed = card({ ...teacher, crossing, at: { x: 3, y: -32 } });
  assert.equal(landed.heading, "Surveying the far shore");
  assert.match(landed.notes[0].detail, /Both ate/);
  assert.equal(landed.notes[0].links[1].person, 1);
  assert.equal(landed.notes[0].links[2].hour, 42);
  crossing.returning = true;
  crossing.damaged = true;
  assert.equal(card(mate).heading, "Returning by sea");
  assert.match(card(mate).notes[0].detail, /Paddling without a sail/);
  assert.deepEqual(lifeStory(world, mate, false), []);
});
