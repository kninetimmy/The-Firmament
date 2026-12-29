import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";
import { drawingContext } from "./drawing-context.mjs";

// Resolve the observer's local TypeScript imports as Vite does, without starting a server.
const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { openJournal } = await import("../src/observer/history.ts");
const { inspectSettlement } = await import("../src/observer/settlements.ts");
const { inspectBed } = await import("../src/observer/shelters.ts");
const { copperStory } = await import("../src/observer/copper.ts");
hooks.deregister();

function element() {
  const attributes = new Map();
  return {
    children: [],
    dataset: {},
    append(...children) { this.children.push(...children); },
    replaceChildren(...children) { this.children = children; },
    getContext() { return drawingContext(this); },
    setAttribute(name, value) { attributes.set(name, value); },
    getAttribute(name) { return attributes.get(name); },
    focus() {},
    showModal() { this.open = true; },
    close() { this.open = false; this.onclose?.(); },
  };
}

function documentFor(t) {
  const elements = new Map();
  const document = {
    createElement: element,
    getElementById(id) {
      if (!elements.has(id)) elements.set(id, element());
      return elements.get(id);
    },
  };
  globalThis.document = document;
  t.after(() => { delete globalThis.document; });
  return document;
}

function text(node) {
  return [node.textContent, ...node.children.map(text)].filter(Boolean).join(" ");
}

function row(root, label) {
  const item = root.children.find((child) => text(child).includes(label));
  assert.ok(item, `Missing row: ${label}`);
  return item;
}

const site = { x: 3, y: -2 };
const bed = { site, forks: [], branches: 0, covered: false, parts: [] };
const fresh = { patchId: 0, packedAt: 19, storedAt: 19, spoilsAt: 37 };
const shaped = {
  makerId: 0, clay: { x: 3, y: -1 }, shapedAt: 10,
  firedAt: null, fuel: null, sealedAt: null, portion: null, spoilsAt: null,
};
const fired = {
  ...shaped, firedAt: 16, fuel: { supplierId: 1, tree: { x: 0, y: -3 }, storedAt: 8 },
};
const sealed = {
  ...fired, sealedAt: 22, spoilsAt: 355,
  portion: { gathererId: 2, tradedAt: 21, food: fresh },
};
const camp = {
  site, shelter: { ...bed, covered: true, parts: [{ kind: "Beam", from: "NW", to: "NE", builderId: 0, tick: 3 }] },
  builderId: 0, founded: 1, lastUsed: 24, uses: 2, decayHours: 48,
  reserve: [{ gathererId: 0, food: { ...fresh, packedAt: 24, storedAt: 24, spoilsAt: 42 } }],
  woodpile: [],
  pot: sealed,
};
const world = {
  tick: 24,
  people: ["Pia", "Ari", "Uma"].map((name, id) => ({
    id, name, at: site, goal: { code: "Rested", action: "Rested" },
  })),
  patches: [{ name: "Bank pears" }],
  camps: [camp],
  shelters: [bed],
  reserveCapacity: 3,
};

test("The settlement links kiln lining, the draft channel and the pole behind the next firing", (t) => {
  documentFor(t);
  const root = element();
  const visits = [];
  const kiln = {
    lining: { diggerId: 1, bank: site, dugAt: 12 },
    flue: { personId: 2, tick: 17 },
    fuel: { pole: fired.fuel, savedAt: 16 },
  };
  const workshop = { builderId: 0, builtAt: 10, practiceAt: 4, load: null, kiln };
  inspectSettlement(root, world, { ...camp, workshop }, { revisit: (...args) => visits.push(args) });
  row(root, "Clay-lined kiln").onclick();
  row(root, "Smelter").onclick();
  row(root, "Charcoal from a pole").onclick();
  assert.deepEqual(visits, [[12, 1], [17, 2], [8, 1]]);
});

test("Settlement stores trace the pot and its spent pole without counting its food as reserve", (t) => {
  documentFor(t);
  const root = element();
  const visits = [];
  const actions = { revisit: (...args) => visits.push(args) };
  inspectSettlement(root, world, camp, actions);
  assert.match(text(root), /1 food portion · 0 poles/);
  const vessel = row(root, "Clay vessel");
  assert.match(text(vessel), /Shaped by Pia · H10.*Clay from the bank at \(3, -1\)/);
  const fuel = row(root, "Spare pole burned");
  assert.match(text(fuel), /Stored by Ari · H8.*Tree at \(0, -3\)/);
  const food = row(root, "1 sealed portion from Bank pears");
  assert.match(text(food), /Traded by Uma · H21 · Sealed H22 · Spoils at H355/);
  for (const item of [vessel, row(root, "Fired in a pit · H16"), fuel, food]) item.onclick();
  assert.deepEqual(visits, [[10, 0], [16, 0], [8, 1], [21, 2]]);
});

test("The selected camp shelf shows pottery stages and clears the vessel when broken", (t) => {
  const document = documentFor(t);
  const store = document.getElementById("camp-store");
  function inspect(pot) {
    inspectBed({
      ...world,
      people: [{ ...world.people[0], base: { site } }, ...world.people.slice(1)],
      camps: [{ ...camp, pot }],
    }, 0);
  }
  inspect(shaped);
  assert.match(text(store), /Clay vessel.*Unfired/);
  assert.doesNotMatch(text(store), /Fired|sealed portion|Spare pole burned/);
  inspect(fired);
  assert.match(text(store), /Fired in a pit · H16 · Empty/);
  inspect(sealed);
  assert.equal(store.hidden, false);
  assert.match(text(store), /Camp reserve · 1 \/ 3.*1 sealed portion.*Spoils at H355/);
  assert.deepEqual(row(store, "Spare pole burned").dataset, { hour: "8", relative: "1" });
  assert.deepEqual(row(store, "1 sealed portion").dataset, { hour: "21", relative: "2" });
  inspect(undefined);
  assert.match(text(store), /Camp reserve · 1 \/ 3/);
  assert.doesNotMatch(text(store), /Clay vessel|sealed portion|Spare pole burned/);
});

test("The workshop links earlier practice, the clay delivery, the supplier and the next hour", (t) => {
  const document = documentFor(t);
  const load = { diggerId: 1, bank: shaped.clay, dugAt: 9 };
  const workshop = { builderId: 0, builtAt: 8, practiceAt: 5, load };
  const staged = { ...camp, workshop, pot: undefined };
  const visits = [];
  const actions = { revisit: (...args) => visits.push(args) };
  const root = element();
  inspectSettlement(root, world, staged, actions);
  row(root, "Pottery workshop · Pia · H8").onclick();
  row(root, "Pia’s earlier firing").onclick();
  assert.match(text(row(root, "Clay brought by Ari")), /Bank at \(3, -1\)/);
  row(root, "Clay brought by Ari").onclick();

  const wage = { gathererId: 2, tradedAt: 7, food: { ...fresh, packedAt: 6, storedAt: 7 } };
  const pot = { ...shaped, job: { builtAt: 8, diggerId: 1, dugAt: 9, wage } };
  const working = { ...camp, workshop: { ...workshop, load: null }, pot };
  const atShaping = element();
  inspectSettlement(atShaping, { ...world, tick: 10 }, working, actions);
  assert.doesNotMatch(text(atShaping), /One load of clay ready|Follow Pia’s wage/);
  const later = element();
  inspectSettlement(later, world, working, actions);
  row(later, "Clay for this pot").onclick();
  row(later, "Potter’s wage · Uma · H7").onclick();
  row(later, "Follow Pia’s wage · H11").onclick();
  assert.deepEqual(visits, [[8, 0], [5, 0], [9, 1], [9, 1], [7, 2], [11, 0]]);

  inspectBed({
    ...world,
    people: [{ ...world.people[0], base: { site } }, ...world.people.slice(1)],
    camps: [working],
  }, 0);
  const store = document.getElementById("camp-store");
  assert.deepEqual(row(store, "Potter’s wage").dataset, { hour: "7", relative: "2" });
  assert.deepEqual(row(store, "Follow Pia’s wage").dataset, { hour: "11", relative: "0" });
});

test("Settlement history names every pottery step and revisits the break at the camp", async (t) => {
  const document = documentFor(t);
  const results = document.getElementById("matches");
  const codes = ["ShapedPot", "FiredPot", "SealedPot", "BrokePot"];
  const kinds = ["Shaped a clay pot", "Fired a clay pot", "Sealed food in a pot", "Broke a pot"];
  const snapshots = [shaped, fired, sealed, sealed];
  const events = [10, 16, 22, 24].map((tick, i) => ({
    tick, personId: i < 2 ? 0 : 2, code: codes[i], kind: kinds[i], pot: snapshots[i],
    detail: i === 3 ? "Broke the pot to eat the last sealed portion." : "Worked on the pot.",
  }));
  const later = { ...world, camps: [{ ...camp, pot: undefined }] };
  const requests = [];
  t.mock.method(globalThis, "fetch", async (path) => {
    requests.push(path);
    return { ok: true, json: async () => path.startsWith("/api/camps/") ? events : later };
  });
  const selected = [];
  const revisits = [];
  const journal = openJournal((id) => selected.push(id), (...args) => revisits.push(args));
  journal.settlements(later, later.camps[0]);
  row(results, "Settlement history").onclick();
  await new Promise(setImmediate);
  for (const kind of kinds) row(results, kind);
  const broken = row(results, "Broke a pot");
  assert.match(text(broken), /Broke the pot to eat/);
  broken.onclick();
  await new Promise(setImmediate);
  assert.deepEqual(requests, ["/api/camps/3/-2/events?through=24", "/api/history/24"]);
  assert.deepEqual(selected, [2]);
  assert.deepEqual(revisits, [[later, site]]);
});

for (const bead of [true, false]) {
  test(`The ${bead ? "bead" : "failed smelt"} links to the load, charcoal and teacher`, (t) => {
    documentFor(t);
    const load = {
      diggerId: 1, sight: { site: { x: 4, y: -2 }, seenAt: 2, spentAt: null },
      dugAt: 6, deliveredAt: 8, camp: site,
    };
    const cut = { site: { x: 0, y: -1 }, tick: 11, personId: 2 };
    const lesson = { teacherId: 1, beadAt: 9, tick: 10 };
    const batch = {
      makerId: 0, tick: 14, load, cut, bead, lesson,
      fuel: { supplierId: 2, tree: cut.site, storedAt: 13 }, practiceAt: null,
    };
    const worker = { ...world.people[0], smelting: { lesson, firstBeadAt: bead ? 14 : null } };
    const state = { ...world, events: [{ personId: 0, tick: 14, smelt: batch }] };
    const root = element();
    const visits = [];
    inspectSettlement(root, state, { ...camp, lastSmelt: batch, beads: bead ? 1 : 0 }, {
      revisit: (...args) => visits.push(args),
    });
    row(root, `${bead ? "Copper bead" : "No metal"} · Pia · H14`).onclick();
    assert.deepEqual(visits, [[14, 0]]);
    const pit = copperStory(state, worker);
    assert.equal(pit.heading, "At the firing pit");
    const banked = copperStory({
      ...state, events: [{ personId: 0, tick: 16, smelt: { ...batch, tick: 16, charcoalAt: 14 } }],
    }, worker);
    assert.match(banked.notes.at(-1).detail, /charcoal saved at H14/);
    const links = pit.notes.flatMap(n => n.links);
    const evidence = links.filter(l => l.person != null).map(l => [l.hour, l.person]);
    assert.deepEqual(evidence, [[9, 1], [2, 1], [6, 1], [8, 1], [11, 2], [13, 2]]);
    assert.equal(links.some(l => l.label.startsWith("My first bead")), bead);
    assert.match(links.find(l => l.hour === 11).label, /Uma cut the tree at \(0, -1\)/);
    assert.match(links.find(l => l.hour === 2).label, /Ari saw the streak at \(4, -2\)/);
  });
}

test("The grower's row links to its copper, maker and repair, even after the blade wears out", (t) => {
  documentFor(t);
  const blade = {
    bead: { personId: 2, tick: 3 }, made: { personId: 1, tick: 7 },
    repair: { personId: 1, tick: 16 }, lastUse: { personId: 0, tick: 21 },
    capacity: 2, uses: 2,
  };
  const state = { ...world, events: [
    { personId: 0, tick: 21, kind: "Thinned a row with copper", detail: "One extra portion if it ripens.", blade },
  ] };
  const story = copperStory(state, world.people[0]);
  assert.equal(story.heading, "Copper field blade");
  assert.match(story.notes[0].detail, /Dull after 2 rows/);
  assert.deepEqual(story.notes[0].links.map(l => [l.hour, l.person]), [[3, 2], [7, 1], [16, 1], [21, 0]]);

  const root = element();
  const visits = [];
  inspectSettlement(root, state, { ...camp, blade }, {
    revisit: (...args) => visits.push(args),
  });
  row(root, "Copper blade · Ari · H7").onclick();
  row(root, "Edge repaired · H16").onclick();
  row(root, "Row thinned · H21").onclick();
  assert.deepEqual(visits, [[7, 1], [16, 1], [21, 0]]);
});

test("The windbreak links the bank, both fuels and the surviving wall after a roof failure", (t) => {
  documentFor(t);
  const visits = [];
  const actions = { revisit: (...args) => visits.push(args) };
  const windbreak = {
    clay: { diggerId: 1, dugAt: 9, bank: shaped.clay }, water: { x: 3, y: 0 },
    bricks: { personId: 0, tick: 11, practiceAt: 5, fuel: fired.fuel },
    cement: { personId: 0, tick: 12 }, footing: { personId: 2, tick: 13 },
    wall: { personId: 2, tick: 37 }, sand: { personId: 1, tick: 38 },
    glass: {
      personId: 1, tick: 40, practiceAt: 17,
      fuel: { supplierId: 2, tree: { x: 2, y: -3 }, storedAt: 39 },
    },
    fitted: { personId: 2, tick: 52 },
  };
  function inspect(job, roof) {
    const root = element();
    const shelter = { ...bed, covered: !!roof, parts: roof ? [{ kind: "Roof", tick: roof }] : [] };
    inspectSettlement(root, { ...world, tick: 60 }, {
      ...camp, shelter, pot: undefined, windbreak: job,
    }, actions);
    return root;
  }
  const ready = inspect(windbreak, 3);
  assert.match(text(row(ready, "Clay bricks moulded")), /Clay and shells from \(3, -1\)/);
  assert.match(text(row(ready, "Concrete poured")), /Gravel from \(3, -1\) · Water from \(3, 0\)/);
  assert.match(text(row(ready, "Window sealed")), /16 fatigue per hour/);
  for (const label of ["Clay bricks moulded", "Bricks and shell lime fired", "Spare pole burned · Ari",
    "Cement ground", "Concrete poured", "Brick windbreak built", "Sand gathered", "Glass pane cast",
    "Spare pole burned · Uma", "Earlier pottery firing · Ari", "Window sealed"]) row(ready, label).onclick();
  assert.deepEqual(visits, [[9, 1], [11, 0], [8, 1], [12, 0], [13, 2], [37, 2], [38, 1],
    [40, 1], [39, 2], [17, 1], [52, 2]]);

  assert.match(text(row(inspect(windbreak, 55), "Window sealed")), /Needs resealing/);
  const broken = inspect({
    ...windbreak, sand: null, glass: null, fitted: null, lastBreak: { personId: 1, tick: 59 },
  });
  assert.doesNotMatch(text(broken), /Window sealed|Glass pane cast|Sand gathered/);
  row(broken, "Pane shattered").onclick();
  row(broken, "Brick windbreak built").onclick();
  assert.deepEqual(visits.slice(-2), [[59, 1], [37, 2]]);
});

test("A rebuilt settlement links the old beam, collapse, salvage and replacement roof", (t) => {
  documentFor(t);
  const visits = [];
  const actions = { revisit: (...args) => visits.push(args) };
  const ruin = { tick: 12, pieces: 2, frame: { kind: "Beam", builderId: 1, tick: 4 } };
  const root = element();
  inspectSettlement(root, world, { ...camp, debris: ruin, shelter: bed }, actions);
  assert.match(text(row(root, "Fell to ruin")), /2 pieces of timber/);
  assert.doesNotMatch(text(root), /Reclaimed by/);
  const rebuilt = element();
  inspectSettlement(rebuilt, world, {
    ...camp, lastClearance: { personId: 2, tick: 15, ruin },
    shelter: { ...bed, covered: true, parts: [{ kind: "Roof", builderId: 0, tick: 19 }] },
  }, actions);
  for (const label of ["Beam by Ari", "Fell to ruin", "Reclaimed by Uma", "Roof by Pia"])
    row(rebuilt, label).onclick();
  assert.deepEqual(visits, [[4, 1], [12, 1], [15, 2], [19, 0]]);
});
