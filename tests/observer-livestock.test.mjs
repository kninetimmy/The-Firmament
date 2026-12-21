import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { inspectSettlement } = await import("../src/observer/settlements.ts");
hooks.deregister();

test("A goat load links to its own handler and feeding, not the current keeper", (t) => {
  function node() {
    return { children: [], append(...items) { this.children.push(...items); } };
  }
  globalThis.document = { createElement: node };
  t.after(() => delete globalThis.document);

  const site = { x: 12575, y: -6755 };
  const food = { patchId: 0, packedAt: 432, spoilsAt: 480 };
  const goatPack = { keeperId: 1, fedAt: 427, grewAt: 193 };
  const camp = {
    site, builderId: 0, founded: 1, lastUsed: 445, uses: 2, decayHours: 48,
    herd: { count: 4, keeperId: 0, fedAt: 445 },
    reserve: [{ gathererId: 0, food, goatPack }, { gathererId: 0, food }],
  };
  const world = {
    tick: 445, camps: [camp], patches: [{ name: "Shore pears" }],
    people: ["Mara", "Vale"].map((name, id) => ({ id, name, at: site, goal: { code: "Rested" } })),
  };
  const root = node();
  const visits = [];
  inspectSettlement(root, world, camp, { revisit: (...args) => visits.push(args) });
  const labels = root.children.map((row) => row.children.map((item) => item.textContent).join(" "));
  const load = labels.findIndex((s) => s.includes("Pack goat led by Mara · H432"));
  assert.match(labels[load], /Extra portion from Shore pears · Spoils at H480/);
  assert.match(labels[load + 1], /Herd fed by Vale · H427 Kid born H193 · One extra ration of browse/);
  assert.match(labels[load + 2], /Stocked by Mara · H432 Spoils at H480/);
  root.children[load].onclick();
  root.children[load + 1].onclick();
  assert.deepEqual(visits, [[432, 0], [427, 1]]);
});
