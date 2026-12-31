import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";
import { drawingContext } from "./drawing-context.mjs";
import { mapGestures } from "../src/observer/gestures.ts";

// Resolve the observer's local TypeScript imports as Vite does, without starting a server.
const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { atSea, crewAtSea, ship } = await import("../src/observer/boat.ts");
const { groupNearby } = await import("../src/observer/groups.ts");
const { coastalView, routePoints, travelCourse } = await import("../src/observer/map.ts");
const { walker } = await import("../src/observer/forager.ts");
const { tile } = await import("../src/observer/art.ts");
const { openFrontier } = await import("../src/observer/frontier.ts");
const { motionDuration, motionOrigin, outsideStep } = await import("../src/observer/motion.ts");
const { openNameTags } = await import("../src/observer/name-tags.ts");
const { doorways, representative } = await import("../src/observer/shelters.ts");
const { visibleCells, visibleHomes } = await import("../src/observer/sites.ts");
const { townPopulation, townTrace } = await import("../src/observer/towns.ts");
const { masonryStage, spanMask } = await import("../src/observer/public-works.ts");
const { inspectSettlement, settlementList } = await import("../src/observer/settlements.ts");
const { openJournal } = await import("../src/observer/history.ts");
hooks.deregister();

test("a deck joins only the two built arms, including a bend across the seam", () => {
  const deck = { x: 32767, y: 1 };
  const across = { x: -32768, y: 1 };
  assert.equal(spanMask({ x: 32766, y: 1 }, deck, across), 1 | 4);
  assert.equal(spanMask({ x: 32767, y: 0 }, deck, across), 1 | 8);
  assert.equal(spanMask(across, deck, { x: 32767, y: 2 }), 1 | 2);
});

test("the visible wall follows construction, fitting the pane and its loss", () => {
  const windbreak = {cement:{tick:10}};
  const camp = {windbreak};
  assert.equal(masonryStage(camp), undefined);
  windbreak.footing = {tick:11};
  assert.equal(masonryStage(camp), "footing");
  windbreak.wall = {tick:35};
  windbreak.glass = {tick:37};
  assert.equal(masonryStage(camp), "brick");
  windbreak.fitted = {tick:49};
  assert.equal(masonryStage(camp), "glazed");
  windbreak.glass = windbreak.fitted = null;
  assert.equal(masonryStage(camp), "brick");
});

test("towns count homes once across the date line, including children away from home", () => {
  const site = (x) => ({ x, y: 0 });
  const town = (x, founded) => ({
    site: site(x), commons: { organizerId: 0, openedAt: 5 }, founded, lastUsed: 99, decayHours: 10,
  });
  const west = town(-32768, 0), east = town(32762, 1), empty = town(32690, 2);
  const resident = { goal: { code: "Ate" }, home: site(0), at: site(0) };
  const world = {
    wraps: true, tick: 100, careHours: 50, camps: [east, west, empty],
    people: [
      { ...resident, id: 0, base: { site: site(32767) } },
      { ...resident, id: 1, parentId: 0, bornAt: 60 },
      { ...resident, id: 2, claim: { plotId: 0 } },
      { ...resident, id: 3, at: empty.site },
      { ...resident, id: 4, home: west.site, goal: { code: "Died" } },
      { ...resident, id: 5, home: site(32765) },
    ],
    shelters: [{ site: east.site }],
  };
  const counts = townPopulation(world);
  assert.equal(counts.get(west), 3);
  assert.equal(counts.get(east), 1);
  assert.equal(counts.get(empty) ?? 0, 0);
});

test("a proposal links to its witness and the guide can show the planned journey", () => {
  const from = { x: 2, y: 4 }, to = { x: 3, y: 4 };
  const proposal = { course: [to], reportedAt: 90, seenAt: 35, scoutId: 1 };
  const granary = { builderId: 0, builtAt: 20, stock: [{ food: { driedAt: 42, spoilsAt: 360 } }] };
  const camp = { site: from, proposal, granary, builderId: 0, founded: 5, lastUsed: 90, decayHours: 100,
    origin: { from: to, leaderId: 0, partnerId: null, settledAt: 5, founders: [0, 1, 2] } };
  const people = ["Mina", "Vale", "Rae"].map((name, id) => ({ id, name, goal: {code:"Rested"} }));
  const world = { camps: [camp], tick: 90, people, patches: [], events: [] };
  const links = [];
  townTrace(world, camp, (...args) => links.push(args));
  assert.match(links[0][0], /Granary.*1 stored.*1 dried/);
  assert.deepEqual(links[1].slice(1, 3), [90, 1]);
  assert.match(links[1][3], /Vale.*H35/);
  assert.match(settlementList(world, () => {})[0].detail, /Mina and 2 other adults/);
  assert.deepEqual(travelCourse({ trek: { from, march: { guide: proposal } } }), [from, to]);
});

test("the town links its field, mill, plough, hall and road to the people who did the work", () => {
  const site = { x: 1, y: 2 };
  const people = ["Mina", "Bram"].map((name, id) => ({ id, name, home: site, goal: { code: "Rested" } }));
  const camp = { site, lastUsed: 47, decayHours: 100, founded: 1, builderId: 1,
    hall: { builderId: 0, helperId: 1, builtAt: 16, roadBackerId: 1, roadBackedAt: 33, roadApproverId: 0, roadApprovedAt: 36 },
    plough: { builderId: 1, builtAt: 19, uses: 1 },
    handMill: { builderId: 0, builtAt: 12, uses: 2 },
    farmland: [{ growerId: 1, sownAt: 21, ripeAt: 45, ploughedAt: 26, portions: 3, yield: 4, site: { x: 2, y: 2 } }],
    mainRoad: { trips: 3, builderId: 1, openedAt: 39, course: [{ x: 1, y: 0 }, { x: 1, y: 1 }, site] } };
  const world = { tick: 47, people, camps: [camp], patches: [], events: [] };
  const links = [];
  townTrace(world, camp, (...row) => links.push(row));
  assert.deepEqual(links.map(row => row.slice(1, 3)), [[16, 0], [33, 1], [36, 0], [39, 1], [19, 1], [12, 0], [21, 1]]);
  assert.match(links[0][3], /approved H36/);
  assert.match(links[3][0], /Main road.*2 steps/);
  assert.match(links[6][0], /Ripe since H45/);
  assert.match(links[6][3], /Ploughed H26.*3 of 4 portions left/);
  assert.match(settlementList(world, () => {})[0].detail, /Town hall.*Main road.*Farmland.*Plough.*Hand mill/);
});

test("the herd record follows the butcher even if a different keeper feeds the goats", () => {
  const site = { x: 4, y: 6 };
  const camp = { site, herd: { keeperId: 0, butcheredAt: 46, count: 2 } };
  const world = { tick: 50, events: [
    { code: "ButcheredGoat", tick: 46, personId: 1, campSite: site, detail: "Left a pair." },
    { code: "ButcheredGoat", tick: 46, personId: 0, campSite: { x: 5, y: 6 }, detail: "Elsewhere." },
  ] };
  const links = [];
  townTrace(world, camp, assert.fail, (label) => links.push(label));
  assert.deepEqual(links, ["Herd meal"]);
  townTrace(world, camp, (...row) => links.push(row));
  assert.deepEqual(links[1].slice(1), [46, 1, "Left a pair."]);
});

test("a dated tally links to the counter even after the granary empties", () => {
  const site = { x: 1, y: 2 };
  const foodTally = { markerId: 1, markedAt: 20, portions: 3, until: 44 };
  const camp = { site, lastUsed: 26, decayHours: 48, commons: { organizerId: 0, openedAt: 11, foodTally },
    granary: { builderId: 0, builtAt: 12, stock: [] } };
  const people = ["Tavi", "Bea"].map((name, id) => ({ id, name, home: site, goal: { code: "Rested" } }));
  for (const tick of [43, 44]) {
    const links = [];
    townTrace({ tick, people, camps: [camp], events: [] }, camp, (...args) => links.push(args));
    assert.match(links[0][0], /0 stored/);
    assert.deepEqual(links[2].slice(0, 3), ["Food tally · 3 counted at H20", 20, 1]);
    assert.match(links[2][3], tick === 43 ? /Bea.*Recount by H44/ : /Bea.*Outdated since H44/);
  }
});

test("the drinking place replays the actual cleaner even if someone else opened it", () => {
  const site = { x: 1, y: 2 };
  const camp = { site, lastUsed: 26, decayHours: 48, commons: {organizerId: 0, openedAt: 11, sickAt: 24, cleanedAt: 26} };
  const people = ["Tavi", "Bea"].map((name, id) => ({id, name, home: site, goal: {code:"Rested"}}));
  const world = {tick: 26, people, camps: [camp], events: [
    {tick: 26, personId: 1, code: "CleanedCommons", campSite: site},
  ]};
  const links = [];
  townTrace(world, camp, (...args) => links.push(args));
  assert.deepEqual(links[1].slice(0, 3), ["Drinking place · Bea · H26",26,1]);
});

test("a reclaimed town traces its own births, departures and successful next settlement", (t) => {
  const site = { x: 12, y: 9 }, from = { x: 68, y: 9 };
  const party = { from, departedAt: 90, settledAt: 150, leaderId: 0, founders: [0, 1, 2] };
  const camp = {
    site, builderId: 0, founded: 1, lastUsed: 299, decayHours: 48,
    lastClearance: { personId: 0, tick: 150, ruin: { tick: 49, pieces: 2 }, party },
  };
  const people = ["Mina", "Vale", "Rae", "Oak"].map((name, id) => ({
    id, name, home: from, at: site, goal: { code: "Rested" },
  }));
  people[0].base = { site, since: 150 };
  people[1].base = { site, since: 220 };
  people[2].goal.code = "Died";
  const events = [
    [12, 1, "Born"], [155, 1, "Leave"], [161, 2, "FeltCrowded"], [163, 1, "LostGranaryFood"],
    [170, 3, "Born"], [215, 1, "Adopt"], [226, 3, "Adopt"], [245, 1, "LedParty"], [320, 3, "Born"],
  ].map(([tick, personId, code]) => ({ tick, personId, code, campSite: site, detail: code }));
  events.push({ tick: 250, personId: 2, code: "LedParty", campSite: from });
  const destination = { site: from, origin: { ...party, from: site, departedAt: 10, settledAt: 75 },
    lastClearance: { party: { ...party, from: site, departedAt: 245, settledAt: 295, leaderId: 1 } } };
  const world = { tick: 300, people, camps: [camp, destination], events, patches: [] };
  const links = [];
  townTrace(world, camp, (...row) => links.push(row));
  assert.match(links[0][0], /1 born here.*1 party sent/);
  assert.match(links[0][3], /1 of 3 founders.*H150/);
  assert.deepEqual(links.slice(1).map(([, hour, id]) => [hour, id]), [
    [170, 3], [226, 3], [161, 2], [163, 1], [155, 1], [245, 1],
  ]);
  const root = { children: [], append(item) { this.children.push(item); } };
  globalThis.document = { createElement: () => ({ ...root, children: [] }) };
  t.after(() => delete globalThis.document);
  let chosen;
  inspectSettlement(root, world, camp, { settlement: (target) => { chosen = target; } });
  const branches = root.children.filter((c) => c.children[0]?.textContent.startsWith("Second-generation"));
  assert.equal(branches.length, 1);
  assert.match(branches[0].children[1].textContent, /Vale.*H245.*H295/);
  branches[0].onclick();
  assert.equal(chosen, destination);
});

function journalElements(t) {
  function node() {
    return {
      children: [], append(...items) { this.children.push(...items); },
      replaceChildren() { this.children = []; }, setAttribute() {}, getAttribute() {}, focus() { this.focused = true; },
      showModal() { this.open = true; }, close() { this.open = false; },
    };
  }
  const elements = {};
  globalThis.document = { createElement: node, getElementById: (id) => elements[id] ??= node() };
  t.after(() => delete globalThis.document);
  return elements;
}

test("The Other Shore returns from before the port existed and follows a later resident", async (t) => {
  const elements = journalElements(t);
  const from = { x: 1, y: -2 }, site = { x: 80, y: -2 };
  const origin = { from, departedAt: 10, settledAt: 31, leaderId: 1, partnerId: 0 };
  const camp = { site, origin, builderId: 1, founded: 31, lastUsed: 62, decayHours: 48 };
  const people = ["Rae", "Lio", "Una"].map((name, id) => ({ id, name, goal: { code: "Rested" } }));
  const world = { tick: 62, people, camps: [camp], events: [], patches: [] };
  const events = [
    { tick: 10, personId: 1, code: "PlannedCrossing", detail: "We need three portions." },
    { tick: 14, personId: 1, code: "BoardedShip", detail: "We set out." },
    { tick: 31, personId: 1, code: "FoundedPort", kind: "Founded a port", detail: "We left at hour 10." },
    { tick: 52, personId: 2, code: "Born", detail: "Born here." },
  ];
  const requests = [], visits = [];
  t.mock.method(globalThis, "fetch", async (url) => {
    requests.push(url);
    return { ok: true, json: async () => url.startsWith("/api/ports?")
      ? [{ origin, site, events }] : { tick: Number(url.split("/").at(-1)) } };
  });
  const journal = openJournal(assert.fail, (past, place, chapter) => visits.push([past.tick, place, chapter]));
  journal.settlements(world);
  const row = (label) => elements.matches.children.find((c) => c.children[0]?.textContent.startsWith(label));
  row("The Other Shore").onclick();
  await new Promise(setImmediate);
  row("Lio and Rae").onclick();
  assert.ok(row("Agreed to try · Lio · H10"));
  assert.equal(row("Founded a port").children[1].textContent, "Lio and Rae cleared a bed here.");
  assert.ok(elements.matches.children.some(c => c.textContent === "Residents at H62: 0"));
  elements.matches.scrollTop = 45;
  row("Boarded · Lio · H14").onclick();
  await new Promise(setImmediate);
  visits[0][2].resume();
  assert.equal(elements.matches.scrollTop, 45);
  assert.equal(row("Boarded").focused, true);
  row("First birth · Una · H52").onclick();
  await new Promise(setImmediate);
  assert.deepEqual(requests, ["/api/ports?through=62", "/api/history/14", "/api/history/52"]);
  assert.deepEqual(visits.map(([hour, place, c]) => [hour, place, c.personId]), [[14, from, 1], [52, site, 2]]);
});

test("freight records load on demand and revisit the worker, not the settlement founder", async (t) => {
  const elements = journalElements(t);

  const site = { x: 2, y: -4 };
  const camp = {
    site, builderId: 0, founded: 1, lastUsed: 25, decayHours: 48, shelter: { covered: true },
    freight: { trips: 3, wheelAt: 10, builtAt: 12, loads: 1, repairedAt: 23 },
  };
  const people = ["Mina", "Vale", "Rae"].map((name, id) => ({ id, name, goal: { code: "Rested" } }));
  const world = { tick: 25, people, camps: [camp], events: [], patches: [] };
  const events = [
    [5, 1, "StoredPole", "Left a spare pole."],
    [10, 1, "MadeWheel", "Cut a pair of wheels."],
    [12, 2, "BuiltCart", "I can pull two portions. A trained horse could pull three."],
    [23, 1, "RepairedCart", "Replaced the worn axle."],
    [25, 2, "HitchedCart", "Fed two measures of browse to the horse."],
    [25, 2, "HauledFreight", "The horse pulled 3 portions."],
  ].map(([tick, personId, code, detail]) => ({ tick, personId, code, detail, campSite: site }));
  const requests = [], visits = [];
  t.mock.method(globalThis, "fetch", async (url) => {
    requests.push(url);
    return { ok: true, json: async () => url.startsWith("/api/camps/") ? events : world };
  });
  const journal = openJournal((id) => visits.push(id), (past, place) => visits.push([past.tick, place]));
  journal.settlements(world, camp);
  const row = (label) => elements.matches.children.find((c) => c.children[0]?.textContent.startsWith(label));
  assert.deepEqual(requests, []);
  assert.match(row("Freight").children[1].textContent, /3\+ deliveries.*1\/3 loads/);
  row("Freight").onclick();
  await new Promise(setImmediate);
  assert.deepEqual(requests, ["/api/camps/2/-4/events?through=25"]);
  assert.ok(row("Wheels · Vale · H10"));
  assert.ok(row("Cart · Rae · H12"));
  assert.ok(row("Axle replaced · Vale · H23"));
  const haul = row("Freight delivered · Rae · H25");
  assert.match(haul.children[1].textContent, /browse.*horse pulled 3 portions/);
  haul.onclick();
  await new Promise(setImmediate);
  assert.equal(requests[1], "/api/history/25");
  assert.deepEqual(visits, [2, [25, site]]);
});

test("the lane record links trips, upkeep and stored food to their own witnesses", () => {
  const site = { x: -8, y: 3 };
  const street = {
    approach: { x: -7, y: 3 }, trips: 7, lastTripAt: 90, pavedAt: 11,
    drainedAt: 25, clearedAt: 76, detourAt: 75, gateAt: 77, siltAt: 96, runoffAt: 120,
  };
  const camp = { site, lastUsed: 90, decayHours: 168, roadworks: { gradedAt: 10 }, street };
  const people = [{ name: "Tavi" }, { name: "Ana" }];
  const events = [
    [11, 0, "PavedLane"], [25, 1, "DugDrain"], [75, 0, "CartDetour"], [76, 1, "ClearedDrain"],
    [77, 0, "OpenedGate"], [85, 0, "DriedRation"], [89, 1, "StayedForStores"], [90, 1, "UsedLane"],
    [125, 0, "UsedLane"],
  ].map(([tick, personId, code]) => ({ tick, personId, code, detail: code, campSite: site }));
  events.unshift({ tick: 11, personId: 1, code: "PavedLane", campSite: street.approach });
  const world = { tick: 120, people, events };
  townTrace(world, camp, assert.fail, (tags, detail) => {
    assert.match(tags, /Paved lane.*Drain.*Gate.*Mud/);
    assert.match(detail, /7 trips from \(-7, 3\).*H90.*silted H96.*mud H120/);
  });
  const links = [];
  townTrace(world, camp, (...row) => links.push(row));
  assert.deepEqual(links.map(([, hour, id]) => [hour, id]), [
    [85, 0], [89, 1], [11, 0], [75, 0], [77, 0], [25, 1], [76, 1], [90, 1],
  ]);
});

test("transport distinguishes a lasting bridge from a ruined road, a lost roof and an empty cart", () => {
  const site = { x: 1, y: 5 };
  const bridge = { builtAt: 14, deck: { x: 2, y: 5 }, landing: { x: 3, y: 5 } };
  const camp = {
    site, builderId: 0, founded: 1, lastUsed: 18, decayHours: 48,
    freight: { trips: 3, wheelAt: 8, builtAt: 10, loads: 2, repairedAt: null },
    roadworks: { gradedAt: 12, bridge, stationAt: 15 },
  };
  const people = ["Mina", "Vale", "Rae"].map((name, id) => ({ id, name, goal: { code: "Rested" } }));
  const events = [
    [12, 1, "ImprovedRoad"], [14, 2, "BuiltBridge"], [15, 1, "BuiltWaystation"],
    [16, 2, "UsedWaystation"], [18, 2, "HitchedCart", "I’ll take the shafts myself."],
    [18, 2, "NoSurplus", "The cart came back empty."], [18, 1, "NoSurplus", "No fruit to pack."],
    [70, 1, "CrossedBridge"],
  ].map(([tick, personId, code, detail]) => ({ tick, personId, code, detail, campSite: site }));
  events.unshift({ tick: 14, personId: 0, code: "BuiltBridge", campSite: bridge.landing });
  const world = { tick: 70, people, camps: [camp], patches: [], events };
  assert.match(settlementList(world, () => {})[0].detail, /Wheels.*Cart.*Graded road.*Bridge.*Waystation/);
  const links = [];
  townTrace(world, camp, (...row) => links.push(row));
  const row = (label) => links.find(([text]) => text.startsWith(label));
  assert.match(row("Graded road")[3], /ruins/);
  assert.deepEqual(row("Bridge").slice(1, 3), [14, 2]);
  assert.match(row("Bridge")[3], /\(2, 5\).*\(3, 5\).*Both ways from H15/);
  assert.deepEqual(row("Crossed the bridge").slice(1, 3), [70, 1]);
  assert.match(row("Waystation")[3], /No rest/);
  assert.deepEqual(row("Rested at the waystation").slice(1, 3), [16, 2]);
  assert.deepEqual(row("Empty cart").slice(1, 3), [18, 2]);
  assert.match(row("Empty cart")[3], /shafts.*back empty/);
  assert.equal(row("Freight delivered"), undefined);
  assert.equal(row("Wheels"), undefined, "no invented maker when the event is missing");
  links.length = 0;
  const covered = { ...camp, shelter: { covered: true } };
  townTrace({ ...world, tick: 18 }, covered, (...link) => links.push(link));
  assert.match(row("Graded road")[3], /save one fatigue from H13/);
  assert.match(row("Waystation")[3], /rest under cover from H16/);
  assert.equal(row("Crossed the bridge"), undefined, "do not show a future crossing");

  const broken = { ...covered, freight: { ...camp.freight, loads: 3 } };
  townTrace({ ...world, tick: 18 }, broken, assert.fail, (label, detail) => {
    assert.match(label, /Freight.*Wheels.*Cart/);
    assert.match(detail, /3\/3 loads.*Split axle needs timber/);
  });
  const old = { site, builderId: 0, founded: 1, lastUsed: 18, decayHours: 48 };
  townTrace(world, old, assert.fail, assert.fail);
  assert.doesNotMatch(settlementList({ ...world, camps: [old] }, () => {})[0].detail, /Freight|Bridge/);
});

test("the current bed replaces a former resident's tree on the map after independence", () => {
  const site = { x: -9226, y: -4356 };
  const former = { site, branches: 0, parts: [] };
  const current = { site: { ...site }, branches: 4, parts: [] };
  const world = {
    tick: 983, careHours: 8064,
    shelters: [former, current],
    people: [
      { bornAt: -100, goal: { code: "Starved", since: 719 } },
      { bornAt: 983, goal: { code: "Born", since: 983 } },
    ],
  };
  assert.deepEqual([...visibleHomes(world, () => true)], [former]);
  world.tick += world.careHours;
  assert.deepEqual([...visibleHomes(world, () => true)], [current]);
  assert.deepEqual([...visibleHomes(world, () => false)], []);
});

test("zoom keeps the prior terrain until every replacement arrives and reuses recent tiles", async (t) => {
  class Canvas {
    style = {};
    getContext() {
      return drawingContext(this);
    }
  }
  globalThis.HTMLCanvasElement = Canvas;
  globalThis.document = {
    createElement: () => new Canvas(),
    getElementById: () => ({ append() {} }),
  };
  t.after(() => {
    delete globalThis.document;
    delete globalThis.HTMLCanvasElement;
  });
  const requests = [];
  t.mock.method(globalThis, "fetch", (url, { signal }) => {
    const { promise, resolve } = Promise.withResolvers();
    requests.push({ url, signal, resolve });
    return promise;
  });
  async function deliver(i) {
    requests[i].resolve({ ok: true, json: async () => Array(128).fill("g".repeat(128)) });
    await new Promise(setImmediate);
  }
  const scene = { x: 0, y: 0, addChild(layer) { this.layer = layer; return layer; } };
  const terrain = openFrontier(scene, false, false);
  const zoom = (across) => terrain(400, 200, 400 / (tile * across), false);
  const layer = scene.layer;
  zoom(600);
  await deliver(0);
  const original = layer.children[0];
  assert.ok(original);
  zoom(300);
  assert.equal(requests.length, 3);
  assert.ok(layer.children.includes(original));
  await deliver(1);
  assert.ok(layer.children.includes(original));
  await deliver(2);
  assert.equal(layer.children.length, 2);
  assert.ok(!layer.children.includes(original));
  zoom(600);
  assert.equal(requests.length, 3);
  assert.equal(layer.children[0], original);
  zoom(3000);
  zoom(600);
  assert.ok(requests[3].signal.aborted);
  await deliver(3);
  assert.equal(layer.children.length, 1);
  assert.equal(layer.children[0], original);
  // At this scale the frontier spans columns -16 to 15.
  for (let i = -13; i <= 13; i++) {
    if (i === 0) continue;
    const before = requests.length;
    scene.x = -((i * 1024 + 1) * 400) / 600;
    zoom(600);
    assert.equal(requests.length, before + 1);
    await deliver(requests.length - 1);
  }
  assert.ok(original.destroyed, "old textures must be released after a long pan");
  assert.equal(layer.children.length, 1);
});

test("Walkers can share artwork while facing and moving independently", (t) => {
  class Canvas {
    getContext() {
      return drawingContext(this);
    }
  }
  globalThis.HTMLCanvasElement = Canvas;
  globalThis.document = { createElement: () => new Canvas() };
  t.after(() => {
    delete globalThis.document;
    delete globalThis.HTMLCanvasElement;
  });
  const first = walker(0);
  const second = walker(32);
  const standing = first.body.texture;
  assert.notEqual(standing.source, walker(4).body.texture.source);
  assert.equal(standing, second.body.texture);
  first.face({ x: 1, y: 0 }, { x: 0, y: 0 });
  first.pose(0.5, 2);
  assert.notEqual(first.body.texture, standing);
  assert.equal(first.body.scale.x, -2);
  assert.equal(second.body.texture, standing);
  assert.equal(second.body.scale.x, 1);
});

const launch = { x: 32767, y: -3 };
const water = { x: -32768, y: -3 };
const crossing = { since: 4, launch, leaderId: 1, mateId: 0, landedAt: null, returning: false };

test("a five-hour Historical update eases over the arrival interval, but history and pauses snap", () => {
  const before = { world: { tick: 100 }, tickMs: 42, paused: false };
  const after = { ...before, world: { tick: 105 } };
  assert.equal(motionDuration(before, after, 950), 760);
  assert.equal(motionDuration(after, before, 950), 0);
  assert.equal(motionDuration(before, { ...after, paused: true }, 950), 0);
  assert.equal(motionDuration({ ...before, paused: true }, after, 950), 0);
  assert.equal(motionDuration(before, { ...after, tickMs: 417 }, 950), 0);
  assert.equal(motionDuration(before, { ...after, world: { tick: 130 } }, 950), 0);
  assert.equal(motionDuration(before, { ...after, world: { tick: 105, newAges: [{}] } }, 950), 0);
  assert.equal(motionDuration(before, after, 12000), 0);
});

test("early arrivals continue from the displayed position; ships wrap and land without sliding inland", () => {
  const start = { x: 1, y: 1 };
  const previous = { at: { x: 3, y: 1 } };
  const next = { at: { x: 4, y: 1 } };
  assert.deepEqual(motionOrigin(previous, next, start, 0.75, false), { x: 2.5, y: 1 });
  assert.equal(motionOrigin(undefined, next, start, 1, false), next.at);
  const ship = { at: { x: 32766, y: -3 }, crossing };
  assert.deepEqual(motionOrigin(ship, { at: water, crossing }, ship.at, 1, true), { x: -32770, y: -3 });
  assert.equal(motionOrigin(ship, next, ship.at, 1, true), next.at);
  assert.equal(motionOrigin({ at: start, voyage: { since: 2 } }, next, start, 1, true), next.at);
});

test("The coastal overview fits the original homes on both phone and desktop", () => {
  const people = Array.from({ length: 250 }, (_, id) => {
    const home = { x: -2100 + (id % 25) * 4, y: 800 + Math.floor(id / 25) * 12 };
    return { id, name: `Founder ${id}`, home, at: home, goal: { code: "Rested" } };
  });
  assert.equal(coastalView({ people }), undefined);
  const view = coastalView({
    coastalFounders: people.length,
    people: [{ ...people[0], at: launch }, ...people.slice(1), { home: water }],
  });
  assert.deepEqual(view.focus, { x: -2051.5 * tile, y: 854.5 * tile });
  for (const [width, height] of [[360, 720], [1280, 680]]) {
    const scale = view.scale(width, height);
    assert.ok(Math.max(96 / width, 108 / height) * tile * scale > 0.6);
    for (const { home } of people) {
      assert.ok(Math.abs((home.x + 0.5) * tile - view.focus.x) * scale < width * 0.4);
      assert.ok(Math.abs((home.y + 0.5) * tile - view.focus.y) * scale < height * 0.4);
    }
    const groups = groupNearby({ people }, 249, tile * scale, false);
    assert.ok(groups.length > 1 && groups.length < people.length);
    assert.equal(groups.flatMap((g) => g.names).length, people.length);
    assert.ok(groups.find((g) => g.selected).names.includes(people[249].name));
  }
});

test("The crew walks at launch and landfall but sails home even after a failed landing", () => {
  assert.equal(atSea({ at: launch, crossing }), false);
  assert.equal(atSea({ at: water, crossing }), true);
  const landed = { ...crossing, landedAt: 24 };
  assert.equal(atSea({ at: { x: -32760, y: -3 }, crossing: landed }), false);
  assert.equal(atSea({ at: water, crossing: { ...landed, returning: true } }), true);
  assert.equal(atSea({ at: water, voyage: { ashore: null } }), false);
});

test("The return chart links to the founding and only the loaded freighter shows cargo", (t) => {
  const site = { x: -32760, y: -3 };
  const port = {
    site, builderId: 1, founded: 20, lastUsed: 30, decayHours: 168,
    origin: { from: launch, departedAt: 1, settledAt: 20, leaderId: 1, partnerId: 0, returnHeading: 2 },
  };
  const people = ["Ari", "Uma"].map((name, id) => ({
    id, name, home: site, at: water, goal: { code: "Sailed" },
  }));
  const world = { tick: 31, people, camps: [port], events: [], patches: [] };
  const root = { children: [], append(item) { this.children.push(item); } };
  globalThis.document = { createElement: () => ({ ...root, children: [] }) };
  t.after(() => delete globalThis.document);
  let visit;
  inspectSettlement(root, world, port, { revisit: (...target) => { visit = target; } });
  const chart = root.children.find((c) => c.children[0]?.textContent.startsWith("Return chart"));
  assert.match(chart.children[0].textContent, /west/);
  chart.onclick();
  assert.deepEqual(visit, [20, 1, site]);
  assert.match(settlementList(world, () => {})[0].detail, /Charted port/);

  const voyage = { ...crossing, supplyShore: site, returning: true };
  assert.equal(atSea({ at: site, crossing: voyage }), false);
  const vessel = ship(true);
  const crew = { captainId: 1, paired: true };
  vessel.update({ ...people[1], crossing: voyage, cargo: { count: 5 } }, crew, 1);
  assert.equal(vessel.hold.visible, true);
  assert.equal(vessel.cargo.visible, true);
  vessel.update({ ...people[1], crossing: voyage }, crew, 1);
  assert.equal(vessel.cargo.visible, false);
  vessel.update({ ...people[1], crossing }, crew, 1);
  assert.equal(vessel.hold.visible, false);
  vessel.body.destroy({ children: true });
});

test("A port yard links each stage to the worker who spent the hour", (t) => {
  const site = { x: 128, y: -31 };
  const camp = {
    site, builderId: 0, founded: 1, lastUsed: 20, decayHours: 168,
    freighter: { builderId: 0, startedAt: 10, hull: null },
  };
  const people = ["Uma", "Sol"].map((name, id) => ({
    id, name, home: site, at: site, goal: { code: "Rested" },
  }));
  const world = { tick: 25, people, camps: [camp], events: [], patches: [] };
  const root = { children: [], append(item) { this.children.push(item); } };
  globalThis.document = { createElement: () => ({ ...root, children: [] }) };
  t.after(() => delete globalThis.document);
  const visits = [];
  const actions = { revisit: (...target) => visits.push(target) };
  inspectSettlement(root, world, camp, actions);
  assert.ok(root.children.some(c => c.textContent?.includes("Waiting for a hull")));
  assert.match(settlementList(world, () => {})[0].detail, /Shipyard/);
  root.children = [];
  camp.freighter.hull = { fitterId: 1, fittedAt: 20 };
  inspectSettlement(root, world, camp, actions);
  for (const c of root.children)
    if (/^(Hold framed|Hull fitted)/.test(c.children[0]?.textContent)) c.onclick();
  assert.deepEqual(visits, [[10, 0, site], [20, 1, site]]);
});

test("Two people share one ship; a surviving mate keeps the hull", () => {
  const people = ["Ari", "Uma"].map((name, id) => ({
    id, name, at: water, crossing, goal: { code: "CrewRest" },
  }));
  const world = { people, wraps: true };
  const [group] = groupNearby(world, 0, 2, true);
  assert.equal(group.ships, 1);
  assert.deepEqual(group.names, ["Ari", "Uma"]);
  assert.equal(group.selected, true);
  for (const p of people) assert.deepEqual(crewAtSea(p, people), { captainId: 1, paired: true });
  people[1].goal.code = "Died";
  assert.deepEqual(crewAtSea(people[0], people), { captainId: 0, paired: false });
  assert.equal(groupNearby(world, 0, 2, false)[0].ships, 1);
});

test("A replayed hull faces along the short bearing and loses its sail when damaged", () => {
  const vessel = ship(true);
  const captain = { id: 1, at: water, crossing, goal: { code: "Sailed" } };
  const crew = { captainId: 1, paired: true };
  vessel.update(captain, crew, 0);
  assert.equal(vessel.body.visible, true);
  assert.equal(vessel.body.rotation, 0);
  assert.equal(vessel.sail.visible, true);
  assert.equal(vessel.mate.visible, true);
  vessel.update({ ...captain, goal: { code: "FurledSail" } }, crew, 1);
  assert.equal(vessel.sail.visible, false);
  assert.equal(vessel.wake.visible, false);
  const home = { ...crossing, returning: true, damaged: true };
  vessel.update({ ...captain, crossing: home }, crew, 1);
  assert.equal(Math.abs(vessel.body.rotation), Math.PI);
  assert.equal(vessel.sail.visible, false);
  assert.equal(vessel.wake.visible, true);
  vessel.update(undefined, undefined, 0);
  assert.equal(vessel.body.visible, false);
  vessel.body.destroy({ children: true });
});

test("Regional badges distinguish an old well from the camp later cleared around it", () => {
  const well = { site: launch, well: { dugAt: 5, diggerId: 0 }, lastUsed: 5, decayHours: 48, uses: 0 };
  const world = { people: [], tick: 200, camps: [well] };
  const [marker] = groupNearby(world, 0, 2, false);
  assert.equal(marker.wells, 1);
  assert.equal(marker.camps + marker.inhabited + marker.ruins, 0);
  const camp = { ...well, uses: 1, lastUsed: 190 };
  const [bed] = groupNearby({ ...world, camps: [camp] }, 0, 2, false);
  assert.equal(bed.wells, 0);
  assert.equal(bed.camps, 1);
});

test("A water hole never marks a region, and a silted well counts with the ruins", () => {
  const camp = { site: launch, lastUsed: 5, decayHours: 48, uses: 0 };
  const badge = (well) => groupNearby({ people: [], tick: 200, camps: [{ ...camp, well }] }, 0, 2, false);
  const dug = { dugAt: 5, diggerId: 0 };
  assert.deepEqual(badge({ ...dug, stage: "hole" }), []);
  assert.deepEqual(badge(undefined), [], "a collapsed hole left a badge");
  for (const stage of ["lined", "maintained"]) assert.equal(badge({ ...dug, stage })[0].wells, 1);
  const [{ wells, ruins }] = badge({ ...dug, stage: "silted" });
  assert.deepEqual([wells, ruins], [0, 1]);
});
test("A new trail takes precedence over a remembered road, but trade follows the road", () => {
  const course = [launch, { x: 32766, y: -3 }];
  const person = { road: { course } };
  assert.equal(travelCourse({ trail: course }), undefined);
  assert.deepEqual(travelCourse(person), course);
  const caravan = { course: [launch, { x: 32767, y: -2 }] };
  assert.deepEqual(travelCourse({ ...person, trek: { caravan } }), caravan.course);
  const trade = { course: [launch], trade: { index: 0, returning: true } };
  assert.deepEqual(travelCourse({ ...person, trek: { caravan: trade } }), course);
  const road = { course: [water, ...course], stop: { index: 1, seenAt: 4 } };
  assert.deepEqual(travelCourse({ road, trek: { caravan: trade } }), course);
  assert.deepEqual(travelCourse({ road }), road.course);
});

test("Crossing either way at the date line keeps the route one tile wide", () => {
  const course = [launch, water, { x: -32768, y: -2 }, { x: 32767, y: -2 }];
  assert.deepEqual(routePoints(course, true), [0, 0, tile, 0, tile, tile, 0, tile]);
  assert.deepEqual(routePoints([water, launch], true), [0, 0, -tile, 0]);
  assert.deepEqual(routePoints([water, launch], false), [0, 0, 65535 * tile, 0]);
});

test("Pinching zooms around the moving midpoint and either finger can keep panning", () => {
  const view = {
    id: "map",
    closest: () => view,
    getBoundingClientRect: () => ({ left: 10, top: 20 }),
    setPointerCapture() {},
    hasPointerCapture: () => true,
  };
  const touch = (pointerId, clientX, clientY = 60) => ({
    pointerId,
    pointerType: "touch",
    clientX,
    clientY,
    target: view,
  });
  const moves = [];
  mapGestures(
    view,
    (x, y) => moves.push(["pan", x, y]),
    (...args) => moves.push(args),
    () => moves.push("tap"),
  );
  for (const lifted of [1, 2]) {
    view.onpointerdown(touch(1, 30));
    view.onpointerdown(touch(2, 70));
    view.onlostpointercapture(touch(1, 30));
    view.onpointermove(touch(2, 110));
    view.onpointermove(touch(1, 70));
    assert.deepEqual(moves.splice(0), [[2, 40, 40, 20, 0], [0.5, 60, 40, 20, 0]]);
    view.onpointerup(touch(lifted, lifted === 1 ? 70 : 110));
    const remaining = touch(3 - lifted, lifted === 1 ? 117 : 77, 57);
    view.onpointermove(remaining);
    view.onpointerup(remaining);
    view.onclick?.(remaining);
    assert.deepEqual(moves.splice(0), [["pan", -7, 3]]);
  }
  view.onpointerdown(touch(3, 30));
  view.onpointercancel(touch(3, 30));
  view.onpointerdown(touch(4, 90));
  view.onpointermove(touch(4, 93));
  view.onpointerup(touch(4, 93));
  assert.deepEqual(moves, [], "opening the camp before click can activate a button inside it");
  view.onclick(touch(4, 93));
  view.onclick(touch(4, 93));
  assert.deepEqual(moves, ["tap"]);
});

test("panning keeps visible buttons stable and recycles only departed people's tags", (t) => {
  const attached = [];
  const layer = {
    get firstChild() { return attached[0] ?? null; },
    insertBefore(button, next) {
      assert.ok(!attached.includes(button), "moving a visible button would lose keyboard focus");
      attached.splice(next ? attached.indexOf(next) : attached.length, 0, button);
    },
  };
  globalThis.document = {
    createElement: () => ({
      children: [], dataset: {}, attributes: {},
      append(child) { this.children.push(child); },
      setAttribute(key, value) { this.attributes[key] = value; },
      removeAttribute(key) { delete this.attributes[key]; },
      get nextSibling() { return attached[attached.indexOf(this) + 1] ?? null; },
      remove() { attached.splice(attached.indexOf(this), 1); },
    }),
  };
  t.after(() => { delete globalThis.document; });
  const picked = [];
  const tags = openNameTags(layer, (id) => picked.push(id));
  const person = (id, name) => ({ id, name, goal: { action: "Eating" } });
  const ana = person(1, "Ana");
  const kit = person(2, "Kit");
  const dev = person(3, "Dev");
  const focused = tags.show(kit, 1, true, 3);
  const shared = tags.show(dev, 4, true, 3);
  tags.finish();
  assert.equal(shared.dataset.count, "4");
  assert.equal(shared.attributes["aria-haspopup"], "dialog");
  assert.equal(shared.attributes["aria-pressed"], "true");
  shared.onclick();

  tags.show(kit, 1, true, 3);
  tags.finish();
  assert.deepEqual(attached, [focused]);
  const solo = tags.show(ana, 1, true, 3);
  tags.show(kit, 1, true, 3);
  tags.finish();
  assert.equal(solo, shared);
  assert.deepEqual(attached, [solo, focused]);
  assert.equal(solo.dataset.count, undefined);
  assert.equal(solo.attributes["aria-haspopup"], undefined);
  assert.equal(solo.attributes["aria-label"], "Ana · Eating");
  assert.equal(solo.attributes["aria-pressed"], "false");
  solo.onclick();
  assert.deepEqual(picked, [3, 1]);

  tags.invalidate();
  tags.show(kit, 2, true, 2);
  tags.finish();
  assert.deepEqual(attached, [focused]);
  assert.equal(focused.dataset.count, "2");
  assert.equal(focused.attributes["aria-pressed"], "true");
  tags.finish(); // World and Region show only group markers.
  assert.deepEqual(attached, []);
});

test("a crowded doorway has one selectable group, including every living occupant in ID order", () => {
  const at = { x: 8, y: -4 };
  const people = Array.from({ length: 7 }, (_, id) => ({
    id, at: id === 6 ? { x: 9, y: -4 } : at, goal: { code: id === 2 ? "Died" : "AtCamp" },
  }));
  const homes = doorways({ people, shelters: [{ covered: true, site: at }] });
  const group = homes.here(people[3]);
  assert.deepEqual(group.map((p) => p.id), [0, 1, 3, 4, 5]);
  assert.equal(homes.here(people[6]).length, 1);
  assert.equal(homes.behind({ x: 8, y: -5 }), true);
  assert.equal(homes.behind(at), false);
  assert.equal(homes.seats.size, 5);
  const alone = doorways({ people: [people[0]], shelters: [{ covered: true, site: at }] });
  assert.equal(homes.seats.get(0).scale, alone.seats.get(0).scale, "visitors change the size of the door");
  assert.equal(representative(group, 4), 4);
  assert.equal(representative(group, 6), 0);
});

test("camera bounds include both sides of the seam without bringing in the far shore", () => {
  const camera = visibleCells(240, 120, 1, -32767 * tile, 0, true);
  assert.ok(camera.contains({ x: 32767, y: 0 }));
  assert.ok(camera.contains({ x: -32768, y: 0 }));
  assert.ok(!camera.contains({ x: 4, y: 0 }));
  assert.ok(!camera.contains({ x: 32767, y: -30 }));
  assert.ok(!visibleCells(240, 120, 1, -32767 * tile, 0, false).contains({ x: -32768, y: 0 }));
});

test("regional counts keep the first matching anchor across bin edges and the date line", () => {
  const people = [0, 140, 79, 32761, -32767, -32766].map((x, id) => ({
    name: String(id), id, at: {x, y: id === 5 ? 72 : 0}, goal: {code:"Rested"},
  }));
  const groups = groupNearby({people, wraps:true}, 2, 1, false);
  assert.deepEqual(groups.map(g => g.names), [["0", "2"], ["1"], ["3", "4"], ["5"]]);
  assert.equal(groups[0].selected, true);
});

test("a skipped street corner never becomes a straight walk across a roof", () => {
  const previous = { at: { x: 3, y: 1 } };
  const next = { at: { x: 4, y: 2 } };
  assert.equal(motionOrigin(previous, next, previous.at, 1, false), next.at);
  const here = { x: 4, y: 1 };
  const around = outsideStep(here, next.at, 0.5, false, true);
  assert.ok(around.x > 4.4);
  assert.ok(outsideStep(here, next.at, 1, false, true).y > 2.4);
  assert.deepEqual(outsideStep(next.at, here, 1, true, false), here);
});
