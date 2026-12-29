import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { registerHooks } from "node:module";
import test from "node:test";
import { drawingContext } from "./drawing-context.mjs";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { inspectBed } = await import("../src/observer/shelters.ts");
hooks.deregister();

const markup = readFileSync(new URL("../src/observer/index.html", import.meta.url), "utf8");

function journal(t) {
  function node() {
    return {
      children: [],
      dataset: {},
      append(...items) { this.children.push(...items); },
      replaceChildren(...items) { this.children = items; },
      setAttribute(key, value) { this[key] = value; },
      getContext() {
        return drawingContext(this);
      },
    };
  }
  const fields = Object.fromEntries(
    [...markup.matchAll(/\bid="([\w-]+)"/g)].map(([, id]) => [id, node()]),
  );
  globalThis.document = { getElementById: (id) => fields[id], createElement: node };
  t.after(() => delete globalThis.document);
  return fields;
}

// Seed 2339 at H104: Cai has two posts and all three enclosure pieces but no roof.
const cai = 177;
const ana = 180;
const north = { from: "NW", to: "NE" };
const plan = {
  method: "Extend", builderId: cai, tick: 94, doorEdge: "NE", wallEdge: "NW", neighborId: ana,
  estimatedHours: 23,
  reason:
    "Extend at (-30945, -5704). I estimate 23 h: 1 h to plan, 2 h for the enclosure, " +
    "6 h for the frame and roof, at least 9 h to cut and deliver timber and 5 h for next year's " +
    "covering. I allowed 1 h to work out how to cut a stem. The doorway faces east. " +
    "I learned to roof at hour 93. Ana Ash agreed to share the wall from hour 65. " +
    "Build at (-30945, -5704): 24 h.",
  foundation: { ...north, builderId: cai, tick: 103, material: "Tamped earth", hours: 1 },
  wall: { ...north, builderId: ana, tick: 65, material: "Rammed earth", hours: 1 },
  opening: { from: "NE", to: "SE", builderId: cai, tick: 104, material: "Open passage", hours: 1 },
};
const bed = {
  site: { x: -30945, y: -5704 }, forks: [], branches: 0, gathered: false, covered: false, plan,
  parts: [
    { kind: "Post", from: "NW", to: "NW", builderId: cai, tick: 96 },
    { kind: "Post", from: "NE", to: "NE", builderId: cai, tick: 98 },
  ],
};

function snapshot() {
  const people = Array.from({ length: ana + 1 }, (_, id) => ({ id }));
  people[ana].name = "Ana Ash";
  people[cai] = { id: cai, name: "Cai Hill", lesson: { tick: 93, teacherId: ana } };
  return { people, shelters: { [cai]: bed }, tick: 104 };
}

test("the agreement and the original shared wall lead to different journal hours", (t) => {
  const fields = journal(t);
  inspectBed(snapshot(), cai);
  assert.equal(fields["home-plan"].hidden, false);
  assert.match(fields["bed-name"].textContent, /Unfinished · No roof/);
  assert.equal(fields["home-choice"].textContent, "Extend · 23 h estimated");
  assert.equal(fields["home-reason"].textContent, plan.reason);
  const [choice, consent] = fields["home-agreement"].children;
  assert.deepEqual(choice.dataset, { relative: "177", hour: "94" });
  assert.deepEqual(consent.dataset, { relative: "180", hour: "94" });
  const [footing, wall, opening] = fields["home-pieces"].children;
  assert.deepEqual(wall.children.map((item) => item.textContent), [
    "Shared wall · north (NW–NE)", "Rammed earth · 1 h", "Ana Ash · H65",
  ]);
  assert.deepEqual(wall.children[2].dataset, { relative: "180", hour: "65" });
  assert.deepEqual(footing.children[2].dataset, { relative: "177", hour: "103" });
  assert.equal(opening.children[0].textContent, "Opening · east (NE–SE)");
  assert.deepEqual(opening.children[2].dataset, { relative: "177", hour: "104" });
  const [post] = fields["bed-parts"].children;
  assert.equal(post.children[0].textContent, "Post · NW");
  assert.deepEqual(post.children[2].dataset, { relative: "177", hour: "96" });
});

test("an unfinished opening is not a dated job, even under a roof", (t) => {
  const fields = journal(t);
  const world = snapshot();
  const covered = {
    ...bed,
    covered: true,
    parts: [
      ...bed.parts,
      { ...north, kind: "Beam", builderId: cai, tick: 105 },
      { ...north, kind: "Roof", builderId: cai, tick: 106 },
    ],
  };
  world.tick = 106;
  world.shelters[cai] = covered;
  inspectBed(world, cai);
  assert.match(fields["bed-name"].textContent, /Roofed and enclosed/);
  world.shelters[cai] = { ...covered, plan: { ...plan, opening: null } };
  inspectBed(world, cai);
  assert.match(fields["bed-name"].textContent, /Roofed · Unfinished enclosure/);
  const opening = fields["home-pieces"].children[2];
  assert.deepEqual(opening.children.map((item) => item.textContent), ["Opening · east", "Planned"]);
});

test("an earlier home and a shared camp keep their own frame records without a plan", (t) => {
  const fields = journal(t);
  const world = snapshot();
  inspectBed(world, cai);
  const site = { x: 1, y: 2 };
  world.people[cai].base = { site };
  world.shelters[cai] = { ...bed, plan: undefined, parts: [] };
  world.camps = [{ site, lastUsed: 104, decayHours: 48, shelter: { ...bed, site, plan: undefined } }];
  inspectBed(world, cai);
  assert.equal(fields["home-plan"].hidden, true);
  assert.match(fields["bed-name"].textContent, /^Tree cover/);
  assert.equal(fields["bed-parts"].children.length, 0);
  assert.equal(fields["camp-roof"].textContent, "Shared frame");
  assert.equal(fields["camp-parts"].children.length, 2);
});

test("a shared camp without its roof is described by what still stands", (t) => {
  const fields = journal(t);
  const world = snapshot();
  const site = { x: 1, y: 2 };
  world.people[cai].base = { site };
  const dwelling = { mud: { diggerId: ana, dugAt: 70 }, brace: { personId: cai, tick: 80 }, door: null };
  const beam = { ...north, kind: "Beam", builderId: cai, tick: 60 };
  const shelter = { ...bed, site, plan: undefined, parts: [...bed.parts, beam] };
  function condition(shelter) {
    world.camps = [{ site, lastUsed: 104, decayHours: 48, shelter }];
    inspectBed(world, cai);
    return fields["camp-roof"].textContent;
  }
  assert.equal(condition({ ...shelter, covered: true, dwelling }), "Timber shack");
  assert.equal(condition({ ...shelter, dwelling }), "Roofless walls");
  assert.equal(condition({ ...shelter, dwelling: { ...dwelling, mud: null } }), "Shared frame");
});
