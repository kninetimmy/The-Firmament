import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { drawBed } = await import("../src/observer/shelters.ts");
const { bridgeDeck, spanMask } = await import("../src/observer/public-works.ts");
const { openSites } = await import("../src/observer/sites.ts");
hooks.deregister();

// Record painted pixels after the integer translations and quarter turns used by the beds.
class Canvas {
  pixels = new Map();
  getContext() {
    const stack = [];
    let point = (x, y) => `${x},${y}`;
    return {
      canvas: this,
      save() { stack.push(point); },
      restore() { point = stack.pop(); },
      translate(x, y) {
        const prior = point;
        point = (i, j) => prior(i + x, j + y);
      },
      rotate(angle) {
        for (let a = 0; a < angle; a += Math.PI / 2) {
          const prior = point;
          point = (i, j) => prior(-j - 1, i);
        }
      },
      fillRect(x, y, w, h) {
        for (let i = x; i < x + w; i++)
          for (let j = y; j < y + h; j++) this.canvas.pixels.set(point(i, j), this.fillStyle);
      },
    };
  }
}

test.before(() => {
  globalThis.HTMLCanvasElement = Canvas;
  globalThis.document = { createElement: () => new Canvas() };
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
