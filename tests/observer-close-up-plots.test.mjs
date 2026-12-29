import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { inspectHome } = await import("../src/observer/close-up-plots.ts");
const { inspectSettlement, settlementList } = await import("../src/observer/settlements.ts");
hooks.deregister();

const site = { x: 13037, y: -4756 };
const away = { x: 13038, y: -4756 };

function element(tag) {
  return { tag, children: [], append(...items) { this.children.push(...items); } };
}

function rows(root) {
  return root.children.map((row) => row.textContent ?? row.children.map((item) => item.textContent).join(" · "));
}

function fixture(t) {
  globalThis.document = { createElement: element };
  t.after(() => delete globalThis.document);
  const adult = { goal: { code: "Rested", action: "Resting" } };
  const bed = { site, forks: [], covered: false, gathered: false, branches: 0, parts: [{ kind: "Post" }] };
  const camp = {
    site, uses: 1, founded: 10, builderId: 2, lastUsed: 92, decayHours: 64,
    shelter: { ...bed, covered: true, parts: [{ kind: "Beam" }, { kind: "Roof" }] },
    herd: { count: 3, keeperId: 2, fedAt: 90, milkedAt: 91 },
  };
  const world = {
    tick: 100, careHours: 30,
    people: [
      { id: 0, name: "Former resident", at: site, goal: { code: "Died", since: 70 } },
      { ...adult, id: 1, name: "Mara", at: away, claim: { plotId: 0 } },
      { ...adult, id: 2, name: "Vale", at: away, base: { site } },
      { ...adult, id: 3, name: "Visitor", at: site },
      { ...adult, id: 4, name: "Child", at: away, parentId: 1, bornAt: 80 },
    ],
    shelters: [bed, { ...bed, site: away }, { ...bed, site: away }, { ...bed, site: away }, bed],
    patches: [
      { name: "Shore pears", id: 0, site: away },
      { id: 1, site, portions: 7, orchard: { growerId: 2, seedPatchId: 0, sownAt: 40, ripeAt: 70 } },
    ],
    camps: [camp],
  };
  return { camp, world };
}

test("A shared house keeps the times of its walls, frame and door", (t) => {
  const { camp, world } = fixture(t);
  camp.shelter.dwelling = { mud: { dugAt: 32 }, brace: { tick: 45 }, door: { tick: 76 } };
  const root = element("div");
  inspectSettlement(root, world, camp, {}, {});
  assert.match(rows(root).join(" "), /Enclosed house.*mud walls H32.*brace H45.*door H76/);
});

test("Walls without a roof are named until only the braced frame is left", (t) => {
  const { camp, world } = fixture(t);
  const dwelling = { mud: { dugAt: 32 }, brace: { tick: 45 }, door: { tick: 76 } };
  const frame = { ...camp.shelter, covered: false, parts: [{ kind: "Beam" }] };
  function inspect(dwelling) {
    const root = element("div");
    world.shelters[0] = { ...frame, dwelling };
    inspectSettlement(root, world, { ...camp, shelter: world.shelters[0] }, {}, {});
    return rows(root);
  }
  const walled = inspect(dwelling);
  assert.ok(walled.includes("Uncovered camp · 1 resident"));
  assert.equal(walled.filter((label) =>
    label === "Pieces: Roofless walls · mud walls H32 · brace H45 · door H76 · 1 beam").length, 2);
  assert.ok(walled.includes("Roofless walls · Occupied · 0 here · 2 away"));
  const bare = inspect({ mud: null, brace: dwelling.brace, door: null });
  assert.equal(bare.filter((label) => label === "Pieces: brace H45 · 1 beam").length, 2);
  assert.ok(bare.includes("Open frame · Occupied · 0 here · 2 away"));
});

test("A close-up shows the home, camp, orchard and herd on one plot", (t) => {
  const { camp, world } = fixture(t);
  const root = element("div");
  const revisits = [];
  inspectSettlement(root, world, camp, { revisit: (...args) => revisits.push(args) }, {});
  const labels = rows(root);
  const locate = labels.indexOf("Locate on map");
  assert.ok(locate > 0);
  const summary = labels.slice(0, locate);
  assert.ok(summary.includes("Shared roof · 1 resident"));
  assert.ok(summary.includes("Occupied · 0 here · 1 away · 0 roofers"));
  assert.ok(summary.includes("Pieces: 1 beam · 1 roof"));
  assert.ok(summary.includes("Home"));
  assert.ok(summary.includes("Open frame · Occupied · 0 here · 2 away"));
  assert.ok(summary.includes("Pieces: 1 post"));
  assert.ok(summary.includes("Livestock · 3 goats · Vale · Fed H90 · Milked H91"));
  const orchard = summary.findIndex((label) => label.startsWith("Orchard · 7 portions ripe"));
  assert.ok(orchard >= 0);
  root.children[orchard].onclick();
  assert.deepEqual(revisits, [[40, 2]]);
  assert.ok(labels.some((label) => label.startsWith("Settlement history")));
  assert.ok(labels.includes("All settlements"));
});

test("The settlement record explains a well's condition and forgets a hole once it collapses", (t) => {
  const { camp, world } = fixture(t);
  function inspect(well) {
    const root = element("div");
    inspectSettlement(root, world, { ...camp, uses: 0, well }, {});
    return rows(root);
  }
  const dug = { diggerId: 2, dugAt: 12 };
  assert.ok(inspect(dug).includes("Well dug by Vale · H12"), "older worlds keep their wording");
  assert.ok(inspect({ ...dug, stage: "silted" }).includes(
    "Well dug by Vale · H12 · No water until someone clears the silt"));
  const hole = inspect({ ...dug, stage: "hole" });
  assert.ok(hole.includes("Water hole dug by Vale · H12 · Shallow, muddy water"));
  assert.ok(hole.includes("Water hole history"));
  const pit = { ...camp, uses: 0, site: away, well: { ...dug, stage: "hole" } };
  const titles = () => settlementList({ ...world, camps: [camp, pit] }, () => {}).map((entry) => entry.title);
  assert.equal(titles().length, 2);
  delete pit.well;
  assert.equal(titles().length, 1);
});
test("Fruit memory shows the last remembered count without current fruit or unknown patches", (t) => {
  const { camp, world } = fixture(t);
  for (const memory of [[], [{ patchId: 1, portions: 0, tick: 80 }]]) {
    const root = element("div");
    inspectSettlement(root, world, camp, {}, { memory });
    const labels = rows(root);
    assert.deepEqual(labels.filter((label) => label.startsWith("Orchard")),
      memory.length ? ["Orchard · 0 portions last seen H80"] : []);
    assert.ok(!labels.some((label) => /7 portions ripe|First fruit|planted seed/.test(label)));
    assert.ok(labels.some((label) => label.startsWith("Livestock · 3 goats")));
  }
});

test("A living claimant and dependent child can be away; a dead or relocated owner is vacant", (t) => {
  const { world } = fixture(t);
  const root = element("div");
  const people = [];
  inspectHome(root, world, site, (id) => people.push(id));
  const labels = rows(root);
  for (const name of ["Mara", "Child"]) {
    const row = labels.indexOf(`${name} · Resident · Away`);
    assert.ok(row >= 0);
    root.children[row].onclick();
  }
  assert.deepEqual(people, [1, 4]);
  assert.ok(!labels.some((label) => /Former resident|Visitor|Vale/.test(label)));
  world.people[1].at = site;
  root.children = [];
  inspectHome(root, world, site, () => {});
  assert.ok(rows(root).includes("Open frame · Occupied · 1 here · 1 away"));
  world.people[1].base = { site: away };
  root.children = [];
  inspectHome(root, world, site, () => {});
  assert.deepEqual(rows(root), ["Home", "Open frame · Vacant · No residents", "Pieces: 1 post"]);
});

test("A partly enclosed home lists only its finished pieces", (t) => {
  const { world } = fixture(t);
  world.shelters[0] = {
    ...world.shelters[0], covered: true, parts: [{ kind: "Roof" }],
    plan: {
      foundation: { material: "Tamped earth" }, wall: { material: "Rammed earth" },
      neighborId: 2, opening: null,
    },
  };
  const root = element("div");
  inspectHome(root, world, site, () => {});
  assert.deepEqual(rows(root).slice(0, 3), [
    "Home", "Roofed · Unfinished enclosure · Occupied · 0 here · 2 away",
    "Pieces: 1 roof · footing (Tamped earth) · shared wall (Rammed earth)",
  ]);
});

test("A fallen frame shows current debris, while a bare stone ring does not reuse cleared timber", (t) => {
  const { camp, world } = fixture(t);
  const ruin = { tick: 155, pieces: 3, frame: null };
  world.tick = 164;
  delete world.people[2].base;
  const root = element("div");
  inspectSettlement(root, world, { ...camp, debris: ruin }, {}, {});
  assert.deepEqual(rows(root).slice(0, 3), [
    "Ruin · Fallen frame · 0 residents", "Vacant · No residents · 0 roofers", "3 pieces of timber under the stones",
  ]);
  root.children = [];
  inspectSettlement(root, world, { ...camp, lastClearance: { ruin, personId: 2, tick: 156 } }, {}, {});
  assert.deepEqual(rows(root).slice(0, 3), [
    "Ruin · Stone ring · 0 residents", "Vacant · No residents · 0 roofers", "No standing shelter",
  ]);
});

test("the settlement directory counts the same residents and hides unseen fruit in memory", (t) => {
  const { world } = fixture(t);
  world.people.push({ id: 5, at: site, goal: { code: "Ate" }, bornAt: 90, caregiver: { personId: 2 } });
  const [actual] = settlementList(world, () => {});
  assert.match(actual.title, /2 residents/);
  assert.match(actual.detail, /Orchard/);
  const [remembered] = settlementList(world, () => {}, { memory: [] });
  assert.equal(remembered.title, actual.title);
  assert.doesNotMatch(remembered.detail, /Orchard/);
});
