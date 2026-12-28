import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";
import { drawingContext } from "./drawing-context.mjs";
import { setImmediate } from "node:timers/promises";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { circumference, openFrontier } = await import("../src/observer/frontier.ts");
const { woodland, washGround } = await import("../src/observer/terrain.ts");
const { illustration } = await import("../src/observer/illustration.ts");
const { pixelTexture } = await import("../src/observer/pixel-texture.ts");
hooks.deregister();

test("Woodland gives each trunk room but lets crowns overlap, including over a narrow river", () => {
  function grove(seed) {
    const trees = [];
    const g = { drawImage: (...args) => trees.push(args) };
    const ground = (x, y) => y === 9 ? "~" : y === 15 ? "=" : x === 4 ? "p" : "f";
    woodland(g, ground, 20, 0, 0, seed, 65536, [0, 1, 2, 3]);
    return trees;
  }
  const trees = grove(1427);
  assert.deepEqual(trees, grove(1427));
  assert.notDeepEqual(trees, grove(1428));
  const roots = trees.map(([, x, y, w, h]) => [x + Math.floor(w / 2), y + Math.round(h * 37 / 44)]);
  let overlap = false;
  for (const [i, [x, y]] of roots.entries()) {
    for (const [u, v] of roots.slice(0, i)) {
      assert.ok(y >= v, "southern crowns should be in front");
      assert.ok(Math.hypot(x - u, y - v) >= 12, "trunks should be at least half a tile apart");
      if (Math.hypot(x - u, y - v) < 21) overlap = true;
    }
  }
  assert.ok(overlap);
  assert.ok(trees.some(([, , top]) => top > 9.5 * 24 && top < 10 * 24));
  for (const row of [9, 15]) {
    const center = (row + 0.5) * 24;
    assert.ok(trees.every(([, , top, , h]) => top > center || top + h < center));
  }
});

class Canvas {
  trees = [];
  getContext() {
    return {
      ...drawingContext(this),
      rect() {},
      getImageData: (_x, _y, w, h) => ({ data: new Uint8ClampedArray(w * h * 4) }),
      createImageData(w, h) { return { data: new Uint8ClampedArray(w * h * 4) }; },
      putImageData(image) { this.canvas.ground = image.data; },
      drawImage(image, x, y, w, h) {
        if (image.width === 36) this.canvas.trees.push([x, y, w, h]);
      },
    };
  }
}

test("a high-resolution atlas sprite keeps the same size and hit area on the map", (t) => {
  globalThis.document = { createElement: () => Object.assign(new Canvas(), { ownerDocument: { defaultView: {} } }) };
  t.after(() => delete globalThis.document);
  for (const density of [1, 2, 3]) {
    const { canvas } = illustration(24, 18, density);
    const texture = pixelTexture(canvas);
    assert.equal(canvas.width, 24 * density);
    assert.equal(canvas.height, 18 * density);
    assert.equal(texture.width, 24);
    assert.equal(texture.height, 18);
    texture.destroy(true);
  }
});

test("the inked bank keeps a one-cell stream open and meets the next sheet", () => {
  const draw = (left) => {
    const canvas = new Canvas();
    washGround(canvas.getContext(), 4, 12, left, 0, (x, y) => {
      const wet = y === 1;
      return { wet, color: wet ? "#126da4" : "#f4dfb4", shade: 0 };
    });
    return (x, y) => canvas.ground.slice((48 * y + x) * 4, (48 * y + x) * 4 + 3);
  };
  const west = draw(32764);
  const east = draw(-32768);
  for (let x = 0; x < 48; x++) {
    const [r, , b] = east(x, 18);
    assert.ok(b > r + 100);
    for (const y of [6, 30]) {
      const [red, , blue] = east(x, y);
      assert.ok(red > blue + 40);
    }
  }
  for (let y = 0; y < 48; y++) {
    const a = west(47, y), b = east(0, y);
    assert.equal(a[2] > a[0], b[2] > b[0], "the river continues across the seam");
  }
});

test("Late woodland across the date line completes a riverside crown on both tiles", async (t) => {
  const label = { classList: { add() {} }, removeAttribute() {}, replaceChildren() {}, append() {} };
  globalThis.HTMLCanvasElement = Canvas;
  globalThis.document = {
    getElementById: () => label,
    createElement: (name) => name === "canvas" ? new Canvas() : { style: {} },
  };
  t.after(() => {
    delete globalThis.document;
    delete globalThis.HTMLCanvasElement;
  });
  const west = Promise.withResolvers();
  const response = (row) => ({ ok: true, json: async () => Array(32).fill(row) });
  const requests = t.mock.method(globalThis, "fetch", async (url) =>
    url.startsWith("/api/regions/1023/") ? west.promise : response(`~${"p".repeat(31)}`));
  const seam = circumference / 2;
  const span = 32 * 24;
  const scene = { x: 72 - seam, y: -120, addChild(layer) { this.layer = layer; return layer; } };
  const draw = openFrontier(scene, true, false, 1427);
  const frame = () => draw(144, 240, 1, false);
  const trees = (at) => scene.layer.children.find((s) => s.x === at).texture.source.resource.trees;
  const overhang = () => trees(seam).filter(([x, , w]) => x < 0 && x + w > 0);
  frame();
  await setImmediate();
  frame();
  assert.deepEqual(overhang(), []);
  west.resolve(response("f".repeat(32)));
  await setImmediate();
  frame();
  const crowns = overhang();
  assert.ok(crowns.length > 0);
  assert.ok(crowns.every(([x, , w]) => x + w < 12), "keep the channel center clear");
  assert.deepEqual(crowns, trees(seam - span)
    .filter(([x, , w]) => x < span && x + w > span)
    .map(([x, y, w, h]) => [x - span, y, w, h]));
  draw.setSeason("Winter");
  frame();
  assert.deepEqual(overhang(), crowns);
  assert.equal(draw.groundAt(32768, 7), "~");
  assert.equal(requests.mock.callCount(), 2, "season changes must reuse both surveys");
});

function frontierView(t, getRegion) {
  const label = { classList: { add() {} }, removeAttribute() {}, replaceChildren() {}, append() {} };
  globalThis.HTMLCanvasElement = Canvas;
  globalThis.document = {
    getElementById: () => label,
    createElement: name => name === "canvas" ? new Canvas() : { style: {} },
  };
  t.after(() => {
    delete globalThis.document;
    delete globalThis.HTMLCanvasElement;
  });
  const steps = [];
  t.mock.method(globalThis, "fetch", async path => {
    const url = new URL(path, "http://localhost");
    const step = Number(url.searchParams.get("step"));
    steps.push(step);
    const rows = getRegion(step, url.pathname);
    return { ok: true, json: async () => rows };
  });
  const scene = { x: 0, y: 0, scale: { x: 1 }, layers: [], addChild(layer) { this.layers.push(layer); return layer; } };
  const draw = openFrontier(scene, true, true, 63888948);
  async function at(scale, width, height, x, y, cleared) {
    scene.x = Math.round(width / 2 - (x + .5) * scale * 24);
    scene.y = Math.round(height / 2 - (y + .5) * scale * 24);
    scene.scale.x = scale;
    for (let i = 0; i < 16; i++) {
      draw(width, height, scale, false, cleared);
      await setImmediate();
    }
  }
  return { at, scene, steps, draw };
}

test("a small pinch brings out real coastline detail without stretching one pixel across the shore", async t => {
  const { at, scene, steps } = frontierView(t, () => Array(128).fill("f".repeat(64) + "O".repeat(64)));
  for (const scale of [.0209, .0211, .06, .012, .003]) {
    await at(scale, 1033, 680, 31921, 1730);
    const tiles = scene.layers[0].children.filter(s => s.visible && s.alpha > 0);
    assert.ok(tiles.length);
    for (const tile of tiles) {
      const pixels = tile.width * scale / tile.texture.source.resource.width;
      assert.ok(pixels <= 1.5, `scale ${scale}: a single source pixel covers ${pixels} CSS pixels`);
    }
  }
  assert.ok(steps.includes(8) && steps.includes(2), "bring finer surveys in before the coarser one blurs");
  assert.ok(steps.length < 100, "keep survey requests bounded during a pinch");
});

test("a path and a new yard clear the live forest, including timber regrowth without a new survey", async t => {
  const stems = [5 * 32 + 5];
  const { at, scene, steps } = frontierView(t, () => ({ rows: Array(32).fill("f".repeat(32)), stems }));
  const show = cleared => at(3, 360, 360, 5, 5, cleared);
  await show(new Set());
  const forest = scene.layers.at(-1);
  assert.ok(forest, "live trees must not be flattened into the ground");
  const visible = () => forest.children.filter(s => s.visible);
  const trees = visible();
  const live = trees.map(s => [s.x, s.y, s.width, s.height]);
  assert.ok(trees.length > 1);
  const old = new Set(trees.map(s => `${Math.floor(s.x / 24)},${Math.floor(s.y / 24)}`));
  assert.ok(old.has("5,5"), "surveyed timber grows here");
  const shared = [...old].find(key => key !== "5,5");
  const count = steps.length;
  await show(new Set([shared, "5,5"]));
  const roots = visible().map(s => `${Math.floor(s.x / 24)},${Math.floor(s.y / 24)}`);
  assert.ok(!roots.includes(shared) && !roots.includes("5,5"));
  await show(new Set());
  assert.deepEqual(visible().map(s => [s.x, s.y, s.width, s.height]), live);
  assert.equal(steps.length, count);
});

test("zoom retains an opaque shoreline until the finer sheets can blend in together", async t => {
  const { scene, at, draw } = frontierView(t, () => Array(128).fill("g".repeat(64) + "O".repeat(64)));
  const width = 560, height = 300;
  await at(.008, width, height, 0, 0);
  const layer = scene.layers[0];
  const old = layer.children.slice();
  assert.ok(old.length);
  scene.x = width / 2;
  scene.y = height / 2;
  const zoom = () => draw(width, height, .012, false);
  zoom();
  assert.ok(old.every(s => s.parent === layer && s.alpha === 1));
  await setImmediate();
  let blended = false;
  for (let i = 0; i < 20; i++) {
    zoom();
    const shared = old.filter(s => s.parent === layer);
    if (shared.some(s => s.alpha < 1 && s.alpha > 0)) {
      assert.equal(shared.length, old.length);
      assert.equal(new Set(shared.map(s => s.alpha)).size, 1);
      blended = true;
    }
  }
  assert.ok(blended, "terrain snapped from one survey to the next");
  assert.ok(old.every(s => s.parent !== layer));
});

test("a continuous pinch keeps adding survey detail and a rapid reversal restores the old sheet", async t => {
  const { scene, draw, at, steps } = frontierView(t, () => Array(128).fill("b".repeat(64) + "o".repeat(64)));
  await at(.008, 560, 300, 0, 0);
  const layer = scene.layers[0];
  const original = new Set(layer.children);
  for (let i = 0; i < 12; i++) {
    draw(560, 300, .011 + .001 * i, false);
    await setImmediate();
  }
  assert.ok(layer.children.some(tile => !original.has(tile) && tile.visible),
    "a continuous pinch stalled refinement until the fingers stopped");
  const requests = steps.filter(step => step === 32).length;
  await at(.008, 560, 300, 0, 0);
  assert.ok(layer.children.every(tile => tile.alpha === 1 && tile.visible));
  assert.equal(steps.filter(step => step === 32).length, requests, "the old coast is still cached");
});

test("a fast sideways pan has painted ground at its leading edge before the next reply", async t => {
  const { scene, at, draw } = frontierView(t, () => ({ rows: Array(32).fill("g".repeat(32)), stems: [] }));
  await at(.2, 960, 320, 111.5, 15.5);
  scene.x += 96;
  draw(960, 320, .2, false);
  for (const y of [0, 160, 319]) {
    const covered = scene.layers[0].children.some(s => {
      const left = scene.x + s.x * .2, top = scene.y + s.y * .2;
      return left <= 0 && left + s.width * .2 > 0 && top <= y && top + s.height * .2 > y;
    });
    assert.ok(covered, `exposed ground at ${y}`);
  }
});

test("the atlas keeps water distinct and changes the surrounding woodland with the season", async t => {
  const { at, scene, steps, draw } = frontierView(t, () => Array(128).fill("f".repeat(64) + "O".repeat(64)));
  const show = async () => {
    await at(.04, 400, 200, 128, 128);
    const sheet = scene.layers[0].children.find(s => s.x === 0 && s.y === 0).texture.source.resource;
    const row = sheet.width / 2;
    const color = x => sheet.ground.slice((row * sheet.width + x) * 4, (row * sheet.width + x) * 4 + 3);
    const [r, , b] = color(sheet.width * .75);
    assert.ok(b > r + 50, "ocean is still water");
    return color(sheet.width * .25);
  };
  const summer = await show();
  const count = steps.length;
  draw.setSeason("Winter");
  assert.notDeepEqual(await show(), summer);
  draw.setSeason("Summer");
  assert.deepEqual(await show(), summer);
  assert.equal(steps.length, count);
});
