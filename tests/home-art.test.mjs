import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";
import { RasterCanvas } from "./raster-canvas.mjs";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { plotSpacing, tile } = await import("../src/observer/art.ts");
const { drawBed } = await import("../src/observer/shelters.ts");
const { bridgeDeck, spanMask } = await import("../src/observer/public-works.ts");
const { openSites } = await import("../src/observer/sites.ts");
const { countryside } = await import("../src/observer/countryside.ts");
const { well } = await import("../src/observer/wells.ts");
hooks.deregister();

test.before(() => {
  globalThis.HTMLCanvasElement = RasterCanvas;
  globalThis.document = { createElement: () => new RasterCanvas() };
});
test.after(() => {
  delete globalThis.HTMLCanvasElement;
  delete globalThis.document;
});

const plot = { site: { x: 0, y: 0 }, forks: [], parts: [], covered: false, gathered: false };
const north = { from: "NW", to: "NE" };
const east = { from: "NE", to: "SE" };

test("roof silhouettes vary by plot but fit side by side and stay put on replay", () => {
  const parts = [{ kind: "Beam", ...north }, { kind: "Roof", ...north }];
  const bed = { ...plot, parts, forks: ["NW", "NE"], covered: true };
  const silhouettes = new Set();
  for (let x = 0; x < 12; x++) {
    const site = { x, y: 0 };
    const roof = drawBed({ ...bed, site });
    assert.equal(roof.width, 32);
    assert.equal(roof.height, 36);
    const outline = Array(24).fill(roof.height);
    for (const [point, color] of roof.pixels) {
      const [i, j] = point.split(",").map(Number);
      assert.ok(i >= 4 && i < 28, `overhang into the next plot at ${point}`);
      outline[i - 4] = Math.min(outline[i - 4], j);
      if (j < 7 || j >= 31) assert.match(color, /^#[\da-f]{6}[0-7][\da-f]$/, "only a soft shadow may overlap");
    }
    silhouettes.add(outline.join());
    assert.deepEqual(drawBed({ ...bed, site, branches: 1 }).pixels, roof.pixels);
  }
  assert.ok(silhouettes.size >= 3);
});

test("bridge planks reach both banks and no other edge, including bends at the date line", () => {
  const deck = { x: 32767, y: 0 };
  const banks = [{ x: -32768, y: 0 }, { x: 32767, y: 1 }, { x: 32766, y: 0 }, { x: 32767, y: -1 }];
  const rim = ["23,12", "12,23", "0,12", "12,0"];
  for (const [i, bank] of banks.entries()) {
    for (let j = i + 1; j < banks.length; j++) {
      const { pixels } = bridgeDeck(spanMask(bank, deck, banks[j]));
      assert.deepEqual(rim.filter(point => pixels.has(point)), [rim[i], rim[j]]);
    }
  }
});

test("a paved lane crosses the date line toward the tree and shows storms and repairs", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, true);
  const site = { x: 32767, y: 0 }, approach = { x: -32768, y: 0 };
  scene.x = -site.x * 24;
  function paint(street, tick = 25) {
    const camp = { site, lastUsed: 22, decayHours: 48, roadworks: { gradedAt: 18 }, street };
    sites.draw({ tick, camps: [camp], patches: [] }, 100, 100, false);
    return scene.layer.children.find((sprite) =>
      sprite.visible && sprite.texture.source.resource.width === 48)?.texture.source.resource.pixels;
  }
  const lane = { approach, trips: 4, lastTripAt: 20, pavedAt: 21 };
  assert.equal(paint({ ...lane, pavedAt: null }), undefined);
  const dry = paint(lane);
  assert.ok(dry.has("40,24"));
  assert.ok(!dry.has("8,24"));
  const mud = paint({ ...lane, runoffAt: 24 });
  const drain = paint({ ...lane, drainedAt: 25 });
  assert.notDeepEqual(dry, mud);
  assert.notDeepEqual(mud, drain);
  assert.notDeepEqual(drain, paint({ ...lane, drainedAt: 25, siltAt: 48 }, 49));
  assert.notDeepEqual(drain, paint({ ...lane, drainedAt: 25, gateAt: 28 }, 29));
  assert.equal(paint(lane, 71), undefined, "a ruined approach gives no benefit");
});

test("a main road follows its bends and disappears when revisiting the vote", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, true);
  const site = { x: -32768, y: 1 };
  const course = [{ x: 32767, y: 0 }, { x: -32768, y: 0 }, site];
  scene.x = -32767 * 24;
  function paint(openedAt, tick) {
    const camp = { site, lastUsed: 19, decayHours: 48, hall: { builtAt: 16 }, handMill: { builtAt: 15 },
      mainRoad: { course, openedAt }, shelter: { ...plot, site, covered: true } };
    sites.draw({ tick, camps: [camp], patches: [] }, 100, 100, false);
    return scene.layer.children.filter(s => s.visible).map(s => s.texture.source.resource);
  }
  const before = paint(null, 19);
  const built = paint(20, 21);
  assert.equal(built.length, before.length + 3);
  assert.ok(built.some(image => image.width === 26 && image.height === 28));
  assert.ok(built.some(image => image.width === 13 && image.height === 14));
  const bend = built[1].pixels;
  assert.ok(bend.has("0,12") && bend.has("12,23"));
  assert.ok(!bend.has("23,12") && !bend.has("12,0"));
  assert.deepEqual(paint(null, 19), before);
  assert.equal(paint(20, 68).length, 1, "only the ruined ring remains");
});

test("the town plan brings a street above buildings and restores the normal view at the same hour", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const site = { x: 2, y: 0 };
  const course = [plot.site, { x: 1, y: 0 }, site];
  const world = { people: [{}], shelters: [{ ...plot, plan: { foundation: north } }], patches: [], tick: 50,
    camps: [{ site, lastUsed: 50, decayHours: 48, mainRoad: { course, openedAt: 45 } }] };
  function paint(plan) {
    sites.draw(world, 125, 100, false, undefined, plan);
    return scene.layer.children.filter(s => s.visible).map(s => [s.texture.source.resource.pixels, s.alpha]);
  }
  const before = paint(false);
  const clear = paint(true);
  assert.deepEqual(clear.at(-1)[0], before[2][0]);
  assert.ok(clear[0][1] < 1);
  assert.deepEqual(paint(false), before);
});

test("the map shows earthwork or a borrowed wall before the first post", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  for (const plan of [{ foundation: north }, { wall: north, neighborId: 0 }]) {
    const bed = { ...plot, plan };
    sites.draw({ people: [{}], shelters: [bed], patches: [] }, 100, 100, false);
    const [sprite] = scene.layer.children;
    assert.equal(sprite.anchor.y, 0.5);
    assert.deepEqual(sprite.texture.source.resource.pixels, drawBed(bed).pixels);
    assert.notDeepEqual(drawBed(bed).pixels, drawBed(plot).pixels);
  }
});

test("clockwise walls and passages reach the correct side of the tile", () => {
  const corners = ["NW", "NE", "SE", "SW"];
  const rim = ["14,2", "25,14", "14,25", "2,14"];
  const bare = drawBed(plot).pixels;
  for (const [i, from] of corners.entries()) {
    const piece = { from, to: corners[(i + 1) % 4] };
    for (const plan of [{ wall: piece, neighborId: null }, { opening: piece }]) {
      const painted = drawBed({ ...plot, plan }).pixels;
      assert.deepEqual(rim.filter(key => painted.get(key) !== bare.get(key)), [rim[i]]);
    }
  }
});

test("a shared north wall and east passage stay visible as the roof goes on", () => {
  const parts = ["NW", "NE"].map(from => ({ kind: "Post", from, to: from }));
  const bed = { ...plot, parts };
  const plan = { wallEdge: "NW", doorEdge: "NE", neighborId: 180 };
  const paint = () => drawBed({ ...bed, plan }).pixels;
  assert.deepEqual(paint(), drawBed(bed).pixels, "the plan alone builds nothing");
  plan.wall = north;
  const wall = paint();
  const own = drawBed({ ...bed, plan: { ...plan, neighborId: null } }).pixels;
  assert.notEqual(wall.get("9,3"), own.get("9,3"), "shared face is marked");
  plan.foundation = north;
  const footing = paint();
  assert.notEqual(footing.get("14,6"), wall.get("14,6"));
  plan.opening = east;
  const open = paint();
  assert.notEqual(open.get("25,14"), footing.get("25,14"));
  assert.equal(open.get("5,4"), drawBed(bed).pixels.get("5,4"), "post cap survives");
  parts.push({ kind: "Beam", ...north }, { kind: "Roof", ...north });
  const roof = drawBed({ ...bed, plan, covered: true }).pixels;
  assert.notEqual(roof.get("14,12"), open.get("14,12"));
  for (const pixel of ["9,3", "14,6", "25,14", "5,4"]) assert.equal(roof.get(pixel), open.get(pixel));
});

// Ignore transparent margins and soft shadows when comparing the two map layers.
function footprint(sprite) {
  const image = sprite.texture.source.resource;
  const xs = [], ys = [];
  for (const [key, color] of image.pixels) {
    if (color.length !== 7) continue;
    const [x, y] = key.split(",").map(Number);
    xs.push(sprite.x + (x - image.width * sprite.anchor.x) * sprite.scale.x);
    ys.push(sprite.y + (y - image.height * sprite.anchor.y) * sprite.scale.y);
  }
  assert.ok(xs.length);
  return {
    left: Math.min(...xs), right: Math.max(...xs) + sprite.scale.x,
    top: Math.min(...ys), bottom: Math.max(...ys) + sprite.scale.y,
  };
}

const covered = { ...plot, covered: true, forks: ["NW", "NE"],
  parts: [{ kind: "Beam", ...north }, { kind: "Roof", ...north }] };
const orchard = { id: 1, site: plot.site, portions: 2, orchard: { sownAt: 1, ripeAt: 10 } };

const gable = { ...covered, parts: [{ kind: "Beam", ...east }, { kind: "Roof", ...east }], forks: ["NE", "SE"] };
const buildings = [["cottage", covered], ["gable", gable], ["hall", covered, { builtAt: 2 }]];
for (const [name, shelter, hall] of buildings) test(`a ${name} and a busy yard fit without overlap`, () => {
  const scene = { x: 0, y: 0, scale: { x: 2 }, layers: [], addChild(layer) { this.layers.push(layer); return layer; } };
  const sites = openSites(scene, false);
  const outdoors = countryside(scene);
  const camp = { site: plot.site, uses: 2, lastUsed: 10, decayHours: 48, shelter, hall,
    field: { portions: 2 }, well: { dugAt: 1 }, herd: { count: 2 }, handMill: {}, granary: { stock: [] } };
  const world = { tick: 12, patches: [orchard], camps: [camp],
    people: [{ at: plot.site, goal: { code: "Died" }, mount: {} }] };
  const before = structuredClone(world);
  sites.draw(world, 120, 120, false);
  outdoors.update(world, 0);
  outdoors.position(false, x => x);
  const roof = sites.entrances.get("0,0");
  const [, well, mill, bin] = scene.layers[0].children.filter(s => s !== roof);
  const fruit = sites.fruit.get(orchard.id);
  const yard = scene.layers[1].children[1].children.filter(s => s.visible);
  assert.equal(yard.length, 2, "the dead rider's mount does not follow the selection");
  const boxes = [roof, fruit, well, mill, bin, ...yard].map(footprint);
  assert.ok(boxes[1].right <= boxes[0].left);
  assert.ok(boxes[1].top <= fruit.y - 12 && fruit.y - 12 <= boxes[1].bottom);
  assert.ok(boxes.at(-1).left > 12, "the goat leaves room at the doorway");
  assert.ok(boxes[2].right <= 8 && boxes.slice(3).every(box => box.left >= 16),
    "the well and work leave the middle third of the yard open");
  for (const [i, a] of boxes.entries()) {
    assert.ok(a.left >= -0.001 && a.right <= 24.001 && a.top >= -0.001 && a.bottom <= 24.001);
    for (const b of boxes.slice(i + 1)) {
      assert.ok(a.right <= b.left + 0.001 || b.right <= a.left + 0.001 ||
        a.bottom <= b.top + 0.001 || b.bottom <= a.top + 0.001, JSON.stringify({ a, b }));
    }
  }
  assert.deepEqual(world, before);
});

test("an orchard bough tracks the season and the selected memory; the plan keeps its faint canopy", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { return layer; } };
  const sites = openSites(scene, false);
  const world = { season: "Spring", people: [{ goal: { code: "Rested" } }], shelters: [covered], patches: [orchard] };
  function paint(stock, plan = false, view = world) {
    sites.draw(view, 100, 100, false, stock, plan);
    return sites.fruit.get(orchard.id)?.texture.source.resource;
  }
  const actual = paint();
  const empty = new Map([[orchard.id, { portions: 0, tick: 4 }]]);
  assert.notDeepEqual(paint(empty).pixels, actual.pixels);
  assert.notDeepEqual(paint(undefined, false, { ...world, season: "Winter" }).pixels, actual.pixels);
  assert.equal(paint(new Map()), undefined);
  assert.ok(paint(undefined, true).width > actual.width);
  assert.equal(sites.fruit.get(orchard.id).alpha, 0.18);
  assert.deepEqual(paint().pixels, actual.pixels);
  assert.equal(sites.fruit.get(orchard.id).alpha, 1);
});

test("a standalone well makes room only for visible fruit, even beside a tree across the date line", () => {
  const scene = { x: -32767 * 24, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, true);
  const site = { x: 32767, y: 0 };
  const tree = { id: 2, site: { x: -32768, y: 0 }, portions: 3 };
  const world = { tick: 45, camps: [{ site, well: { dugAt: 3 }, uses: 0 }], patches: [{ ...orchard, site }, tree] };
  sites.draw(world, 100, 100, false);
  const [well] = scene.layer.children;
  const shared = footprint(well);
  assert.ok(footprint(sites.fruit.get(1)).right <= shared.left);
  assert.ok(footprint(sites.fruit.get(2)).left >= site.x * 24 + 24);
  sites.draw(world, 100, 100, false, new Map());
  assert.equal(sites.fruit.size, 0);
  assert.ok(footprint(well).left < shared.left);
  assert.equal(well.x, site.x * 24 + 12);
});

test("a claim brings back a vacant frame without rebuilding it, and fallen timber stays distinct", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const frame = { ...covered, parts: covered.parts.slice(0, 1), covered: false };
  const former = { goal: { code: "Starved" } };
  const heir = { goal: { code: "Reclaimed" }, claim: { plotId: 0 } };
  const world = { tick: 90, people: [former], shelters: [frame], patches: [] };
  sites.draw(world, 100, 100, false);
  const [sprite] = scene.layer.children;
  const wood = sprite.texture;
  const vacant = sprite.alpha;
  sites.draw({ ...world, people: [former, heir], shelters: [frame, { ...frame, site: { x: 1, y: 0 } }] }, 100, 100, false);
  assert.ok(sprite.alpha > vacant && vacant > 0);
  assert.equal(sprite.texture, wood);
  const ruin = { site: plot.site, lastUsed: 5, decayHours: 48 };
  function remains(debris) {
    sites.draw({ tick: 90, patches: [], camps: [{ ...ruin, debris }] }, 100, 100, false);
    assert.equal(scene.layer.children.filter(s => s.visible).length, 1);
    return sprite.texture.source.resource.pixels;
  }
  const bare = remains();
  const pole = remains({ pieces: 1 });
  assert.notDeepEqual(pole, bare);
  assert.notDeepEqual(remains({ pieces: 2 }), pole);
  assert.deepEqual(remains(), bare);
});

test("an empty camp loses its roof, then its mud walls, then its frame", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const mud = { diggerId: 0, bank: { x: 1, y: 0 }, dugAt: 5 };
  const brace = { personId: 0, tick: 6 };
  const door = { personId: 0, tick: 7 };
  const frame = { ...covered, covered: false, parts: covered.parts.slice(0, 1) };
  function paint(shelter, debris) {
    const camp = { site: plot.site, uses: 1, lastUsed: 10, decayHours: 480, shelter, debris };
    sites.draw({ tick: debris ? 490 : 400, patches: [], camps: [camp] }, 100, 100, false);
    return scene.layer.children.filter(s => s.visible).at(-1).texture.source.resource.pixels;
  }
  const roofed = paint({ ...covered, dwelling: { mud, brace, door } });
  const house = { ...frame, dwelling: { mud, brace, door } };
  const walled = paint(house);
  const braced = paint({ ...frame, dwelling: { mud: null, brace, door: null } });
  const bare = paint(frame);
  const stages = [roofed, walled, braced, bare, paint({ ...plot }, { pieces: 2 })];
  assert.equal(new Set(stages.map(pixels => JSON.stringify([...pixels].sort()))).size, stages.length);

  // Mud stands on both sides of the doorway. The beam still shows above it.
  for (const pixel of ["8,23", "19,23"]) {
    assert.match(walled.get(pixel), /^#[\da-f]{6}$/);
    assert.notEqual(walled.get(pixel), bare.get(pixel));
    assert.equal(braced.get(pixel), bare.get(pixel), "the brace alone kept a wall");
  }
  assert.equal(walled.get("14,4"), bare.get("14,4"));
  const open = drawBed({ ...house, dwelling: { mud, brace, door: null } }).pixels;
  assert.notEqual(open.get("14,23"), walled.get("14,23"), "the door is missing");
  for (const [point, color] of walled) {
    if (color.length !== 7 || bare.get(point) === color) continue;
    assert.ok(point.split(",").every(n => n >= 2 && n < 26), `wall in the next plot at ${point}`);
  }

  const older = { mud: { ...mud, dugAt: 1 }, brace: { ...brace, tick: 2 }, door: { ...door, tick: 3 } };
  assert.deepEqual(drawBed({ ...house, dwelling: older }).pixels, walled, "the drawing guessed at age");
  const planned = { ...frame, plan: { wall: north, neighborId: null } };
  assert.deepEqual(drawBed({ ...planned, dwelling: house.dwelling }).pixels, drawBed(planned).pixels);
});

const stages = ["hole", "lined", "maintained", "silted"];

test("each stage of a well looks different, and a hole is slighter than any stonework", () => {
  const ink = (stage) => [...well(stage).pixels].filter(([, color]) => color.length === 7).length;
  const drawings = [undefined, ...stages].map(stage => JSON.stringify([...well(stage).pixels].sort()));
  assert.equal(new Set(drawings).size, 5, "an older world must not borrow a stage it never recorded");
  for (const stage of [undefined, ...stages.slice(1)]) assert.ok(ink("hole") < ink(stage) / 2, stage);
});

test("a collapsed water hole leaves the plot to the woods, on the map and the plan", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const hole = { site: plot.site, uses: 0, lastUsed: 5, decayHours: 48, well: { dugAt: 5, stage: "hole" } };
  const { well: _, ...collapsed } = hole;
  const tree = { id: 0, site: { x: 0, y: 1 }, portions: 0 };
  function paint(camp, tick, plan) {
    sites.draw({ tick, patches: [tree], camps: [camp] }, 100, 100, false, undefined, plan);
    return { marks: scene.layer.children.filter(s => s.visible).length, cleared: sites.cleared.has("0,0"),
      crown: sites.fruit.get(0).width };
  }
  for (const plan of [false, true]) {
    assert.equal(paint(hole, 20, plan).marks, 2, "the hole and the tree beside it");
    for (const tick of [21, 500]) {
      const { marks, cleared, crown } = paint(collapsed, tick, plan);
      assert.equal(marks, 1, `a ghost at H${tick}`);
      assert.equal(cleared, false);
      assert.ok(crown > 24, "nothing is left for the tree to make room for");
    }
  }
});
for (const stage of [undefined, ...stages]) test(`a ${stage ?? "well of unknown stage"} keeps its scale on bare ground, under fruit and in the busiest yard`, () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const well = { dugAt: 1, stage };
  const camps = [
    { site: plot.site, well, uses: 0 },
    { site: { x: 1, y: 0 }, well, uses: 0 },
    { site: { x: 2, y: 0 }, well, uses: 1 },
    { site: { x: 3, y: 0 }, well, uses: 2, field: {}, handMill: {}, herd: {}, granary: { stock: [] } },
  ];
  const world = { tick: 5, camps, patches: [{ ...orchard, site: camps[1].site }] };
  sites.draw(world, 140, 120, false);
  const reference = scene.layer.children.find(sprite => sprite.x === 12);
  const wells = scene.layer.children.filter(sprite => sprite.texture === reference.texture);
  assert.equal(wells.length, 4);
  assert.equal(reference.width, tile / 3, "a well occupies one third of the wider plot");
  assert.equal(reference.width * plotSpacing, 12, "the well keeps its screen width at the new town zoom");
  assert.deepEqual(wells.map(s => s.width), Array(4).fill(reference.width));
  assert.deepEqual(wells.map(s => s.height), Array(4).fill(reference.height));
});

test("a busy yard leaves room for a wide cottage or hall behind the well", () => {
  const scene = { x: 0, y: 0, scale: { x: plotSpacing }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const camp = { site: plot.site, uses: 2, lastUsed: 10, decayHours: 48, shelter: covered };
  const well = { dugAt: 1, stage: "maintained" };
  const work = { field: {}, handMill: {}, granary: { stock: [] } };
  const width = (sprite) => {
    const box = footprint(sprite);
    return box.right - box.left;
  };
  for (const hall of [undefined, { builtAt: 2 }]) {
    function paint(yard) {
      sites.draw({ tick: 12, patches: [], camps: [{ ...camp, hall, ...yard }] }, 120, 120, false);
      return width(sites.entrances.get("0,0"));
    }
    const quiet = paint({});
    assert.ok(quiet >= 18, "a building lost width on an open plot");
    for (const yard of [work, { well }, { ...work, well }]) {
      const building = paint(yard);
      assert.ok(building >= 14 && building >= quiet * 0.75, `only ${building} of ${quiet} units left`);
    }
    assert.equal(paint({}), quiet);
  }
});

test("a house only makes room for a horse the observer can see", () => {
  const scene = { x: 0, y: 0, scale: { x: 3 }, layers: [], addChild(layer) { this.layers.push(layer); return layer; } };
  const sites = openSites(scene, false);
  const outdoors = countryside(scene);
  const rider = { at: plot.site, goal: { code: "AtCamp" } };
  const away = { x: 1, y: 0 };
  const world = {
    tick: 5, patches: [], shelters: [covered, { ...plot, site: away }],
    people: [{ ...rider, mount: {} }, { ...rider, at: away }],
  };
  function select(view, id) {
    outdoors.update(view, id);
    outdoors.position(false, x => x);
    sites.draw(view, 120, 120, false, undefined, false, outdoors.visitors);
    return footprint(sites.entrances.get("0,0"));
  }
  const plain = select({ ...world, people: [rider, world.people[1]] }, 1);
  assert.deepEqual(select(world, 1), plain, "an unshown mount shrank the house");
  const roof = select(world, 0);
  const horse = scene.layers[1].children[1].children.find(s => s.visible);
  assert.ok(roof.bottom <= footprint(horse).top, "the horse crosses the house");
  assert.deepEqual(select(world, 1), plain);
});

test("an unfinished camp frame cannot cover a finished home on the same plot", () => {
  const scene = { x: 0, y: 0, scale: { x: 3 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const home = { ...covered, plan: { foundation: east, wall: east, opening: { from: "SE", to: "SW" } } };
  const camp = {
    site: plot.site, uses: 2, lastUsed: 5, decayHours: 48, well: {},
    street: { approach: { x: 0, y: 1 }, pavedAt: 2 },
    shelter: { ...plot, parts: [{ kind: "Beam", ...north }], forks: ["NW", "NE"] },
  };
  const world = { tick: 5, patches: [], shelters: [home], camps: [camp], people: [{}] };
  sites.draw(world, 120, 120, false);
  const house = sites.entrances.get("0,0");
  assert.ok(house.visible);
  const roof = footprint(house);
  const above = scene.layer.children.slice(scene.layer.children.indexOf(house) + 1);
  for (const sprite of above.filter(s => s.visible)) {
    const item = footprint(sprite);
    assert.ok(item.top >= roof.bottom || item.bottom <= roof.top ||
      item.left >= roof.right || item.right <= roof.left, "another structure covers the house");
  }
});

test("one roof faces the street when a camp and a household share a plot", () => {
  const scene = { x: 0, y: 0, scale: { x: 2 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const home = { ...covered, plan: { wall: north, neighborId: 1 } };
  const camp = { site: plot.site, lastUsed: 5, decayHours: 48,
    shelter: { ...covered, parts: [{ kind: "Beam", ...east }, { kind: "Roof", ...east }] } };
  const next = { site: { x: 1, y: 0 }, lastUsed: 5, decayHours: 48,
    street: { approach: plot.site, pavedAt: 3 } };
  function paint(camps) {
    sites.draw({ tick: 5, people: [{}], shelters: [home], patches: [], camps }, 120, 120, false);
    const house = sites.entrances.get("0,0");
    const visible = scene.layer.children.filter(s => s.visible);
    const lane = visible.find(s => s.texture.width === 48);
    assert.ok(lane && visible.indexOf(lane) < visible.indexOf(house), "lane covers the roof");
    const roofs = visible.filter(s => s.texture.width === 32 && s.texture.height === 36);
    assert.equal(roofs.length, 1);
    assert.equal(roofs[0], house);
    return house.texture.source.resource.pixels;
  }
  const privateRoof = paint([next]);
  assert.deepEqual(privateRoof, drawBed(covered).pixels, "the enclosure shrank the house");
  const sharedRoof = paint([camp, next]);
  assert.deepEqual(sharedRoof, drawBed(camp.shelter).pixels);
  assert.notDeepEqual(sharedRoof, privateRoof);
  assert.deepEqual(paint([next]), privateRoof);
});

test("a visiting mount clears the well and grain bin, even while the clock is paused", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, layers: [], addChild(layer) { this.layers.push(layer); return layer; } };
  const sites = openSites(scene, false);
  const outdoors = countryside(scene);
  const camp = { site: plot.site, uses: 1, lastUsed: 1, decayHours: 48, well: {}, granary: { stock: [] } };
  const person = { at: plot.site, goal: { code: "Rested" } };
  const world = { tick: 5, camps: [camp], patches: [], people: [person, { ...person, mount: {} }] };
  function select(id) {
    outdoors.update(world, id);
    outdoors.position(false, x => x);
    sites.draw(world, 120, 120, false, undefined, false, outdoors.visitors);
    const [, well, bin] = scene.layers[0].children;
    return [well, bin, ...scene.layers[1].children[1].children.filter(s => s.visible)].map(footprint);
  }
  const before = select(0);
  const [well, bin, horse] = select(1);
  assert.deepEqual(well, before[0]);
  assert.ok(well.right <= horse.left, "the horse is standing in the well");
  assert.ok(bin.right <= horse.left || bin.bottom <= horse.top, "the horse covers the bin");
  assert.deepEqual(select(0), before);
});
