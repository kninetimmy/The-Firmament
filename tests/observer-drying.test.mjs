import assert from "node:assert/strict";
import test from "node:test";
import { lifeStory } from "../src/observer/life-story.ts";

const worker = { id: 0, name: "Ari", drying: { practice: 3, practicedAt: 20 } };
const pupil = {
  id: 1,
  name: "Uma",
  drying: { practice: 0, practicedAt: null, lesson: { teacherId: 0, tick: 20, practicedAt: 17 } },
};
const wage = {
  gathererId: 2,
  food: { patchId: 0, packedAt: 12, storedAt: null, spoilsAt: 36 },
  tradedAt: 14,
};
const stock = {
  gathererId: 3,
  food: { patchId: 1, packedAt: 16, storedAt: 16, driedAt: 20, spoilsAt: 352 },
};
const work = {
  tick: 20,
  personId: 0,
  code: "PreservedStock",
  patchId: 1,
  dryingJob: { workerId: 0, wage, stock, apprenticeId: 1, lesson: null },
};
const world = {
  people: [worker, pupil, { id: 2, name: "Rae" }, { id: 3, name: "Ivo" }],
  patches: [{ name: "Bank pears" }, { name: "Hill currants" }],
  events: [work],
};

test("Paid drying links the two portions to their suppliers and the pupil to the lesson", () => {
  const [story] = lifeStory(world, worker, true);
  assert.equal(story.heading, "Fruit drying");
  const paid = story.notes.find((note) => note.label === "Paid work");
  assert.match(paid.detail, /Hill currants for camp stock.*H352.*Meal wage from Bank pears/);
  assert.deepEqual(paid.links, [
    { label: "Paid drying job · H20", hour: 20, person: undefined },
    { label: "Wage fruit traded by Rae · H14", hour: 14, person: 2 },
    { label: "Fruit for drying gathered by Ivo · H16", hour: 16, person: 3 },
    { label: "Lesson with Uma · H20", hour: 20, person: 1 },
  ]);
});

test("Only the worker's next-hour camp meal is linked as the wage meal", () => {
  const meal = { tick: 21, personId: 0, patchId: 0 };
  const unrelated = { ...meal, personId: 2, code: "CampMeal" };
  const missed = {
    tick: 30,
    personId: 0,
    code: "NoDryingWork",
    detail: "There aren’t two portions under this roof.",
  };
  const notes = (...events) =>
    lifeStory({ ...world, events: [work, unrelated, ...events] }, worker, true)[0].notes;
  const wages = (...events) =>
    notes(...events)[1].links.filter(({ label }) => label.startsWith("Ate wage"));
  assert.deepEqual(wages({ ...meal, tick: 22, code: "CampMeal" }), []);
  assert.deepEqual(wages({ ...meal, patchId: 1, code: "CampMeal" }), []);
  assert.deepEqual(wages({ ...meal, code: "CampMeal" }).map(({ hour }) => hour), [21]);
  assert.equal(wages({ ...meal, code: "CampShare" })[0].label, "Ate wage and set some aside · H21");
  const shortage = notes(missed).at(-1);
  assert.equal(shortage.detail, missed.detail);
  assert.equal(shortage.links[0].hour, 30);
});

test("An apprentice links back to the teacher's earlier work and forward to independent work", () => {
  const [learner] = lifeStory({ ...world, events: [] }, pupil, true);
  assert.match(learner.notes[0].detail, /hasn’t done the work alone/);
  assert.deepEqual(
    learner.notes[0].links.map(({ hour, person }) => [hour, person]),
    [[20, undefined], [17, 0]],
  );

  const independent = { ...pupil, drying: { ...pupil.drying, practice: 1, practicedAt: 30 } };
  const after = { ...world, people: [worker, independent, ...world.people.slice(2)] };
  const [graduated] = lifeStory(after, independent, true);
  assert.match(graduated.notes[0].detail, /1 independent drying job recorded/);
  assert.equal(graduated.notes[0].links.at(-1).hour, 30);
  const [teacher] = lifeStory(after, worker, true);
  assert.deepEqual(teacher.notes[1].links.at(-1), {
    label: "Uma’s independent drying · H30",
    hour: 30,
    person: 1,
  });
});

test("A double load traces the other portion, maker and timber separately from the wage", () => {
  const rack = { makerId: 1, builtAt: 11, pole: { supplierId: 3, storedAt: 9 }, batches: 1 };
  const extra = { gathererId: 2, food: { patchId: 0, packedAt: 17, driedAt: 20, spoilsAt: 353 } };
  const event = { ...work, dryingJob: { ...work.dryingJob, apprenticeId: null, batch: { rack, extra } } };
  const [story] = lifeStory({ ...world, events: [event] }, worker, true);
  const paid = story.notes.find((note) => note.label === "Paid work");
  assert.match(paid.detail, /two portions for one meal.*H352 and H353/);
  assert.deepEqual(paid.links.slice(-3), [
    { label: "Second portion gathered by Rae · H17", hour: 17, person: 2 },
    { label: "Rack by Uma · H11", hour: 11, person: 1 },
    { label: "Pole from Ivo · H9", hour: 9, person: 3 },
  ]);
});

test("Rack makers keep their own lesson or failed attempt after the original camp is gone", () => {
  const story = (rackMaking) => lifeStory({ ...world, events: [] },
    { id: 2, name: "Rae", rackMaking }, true)[0];
  const student = story({ splitAt: null, lesson: { teacherId: 0, tick: 12 }, builtAt: 30 });
  assert.equal(student.heading, "Making drying racks");
  assert.deepEqual(student.notes[0].links.map(({ hour, person }) => [hour, person]),
    [[12, 0], [30, undefined]]);
  const trial = story({ splitAt: 11, lesson: null, builtAt: null });
  assert.match(trial.notes[0].detail, /yet to build/);
  assert.deepEqual(trial.notes[0].links.map(({ hour }) => hour), [11]);
});

test("Rack study links to the original maker after the camp is gone", () => {
  const study = { makerId: 0, builtAt: 11, tick: 18 };
  const story = (builtAt) => {
    const rackMaking = { splitAt: null, lesson: null, study, builtAt };
    return lifeStory({ ...world, events: [] }, { ...world.people[2], rackMaking }, true)[0];
  };
  const source = [
    { label: "Studied the rack’s brace · H18", hour: 18, person: undefined },
    { label: "Rack by Ari · H11", hour: 11, person: 0 },
  ];
  const learner = story(null);
  assert.equal(learner.heading, "Making drying racks");
  assert.match(learner.notes[0].detail, /yet to build/);
  assert.doesNotMatch(learner.notes[0].detail, /lesson|taught|learned from/i);
  assert.deepEqual(learner.notes[0].links, source);
  const maker = story(30);
  assert.doesNotMatch(maker.notes[0].detail, /yet to build|lesson|taught|learned from/i);
  assert.deepEqual(maker.notes[0].links, [
    ...source,
    { label: "My latest rack · H30", hour: 30, person: undefined },
  ]);
});
