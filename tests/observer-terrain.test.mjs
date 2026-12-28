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
