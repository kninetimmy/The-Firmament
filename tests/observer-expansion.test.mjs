import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";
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
const { motionDuration, motionOrigin } = await import("../src/observer/motion.ts");
const { openNameTags } = await import("../src/observer/name-tags.ts");
const { doorways, representative } = await import("../src/observer/shelters.ts");
const { visibleCells, visibleHomes } = await import("../src/observer/sites.ts");
hooks.deregister();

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
      return { canvas: this, fillRect() {}, clearRect() {}, setTransform() {} };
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
      return { canvas: this, setTransform() {}, fillRect() {}, clearRect() {}, translate() {} };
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
    assert.deepEqual(moves.splice(0), [["pan", -7, 3]]);
  }
  view.onpointerdown(touch(3, 30));
  view.onpointercancel(touch(3, 30));
  view.onpointerdown(touch(4, 90));
  view.onpointermove(touch(4, 93));
  view.onpointerup(touch(4, 93));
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
