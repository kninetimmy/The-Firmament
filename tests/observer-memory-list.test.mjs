import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";
import { drawingContext } from "./drawing-context.mjs";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { openMemoryList } = await import("../src/observer/memory-list.ts");
hooks.deregister();

test("Last seen reuses rows and paints only changed food icons across people and hours", (t) => {
  let canvases = 0;
  let paints = 0;
  let writes = 0;
  function node(tag) {
    if (tag === "canvas") canvases++;
    return {
      children: [],
      style: {},
      getContext() {
        return drawingContext(this, () => paints++);
      },
      append(...items) {
        this.children.push(...items);
        writes++;
      },
      replaceChildren(...items) {
        this.children = items;
        writes++;
      },
      get textContent() {
        return this.text;
      },
      set textContent(value) {
        this.text = value;
        writes++;
      },
    };
  }
  const list = node("ul");
  globalThis.document = {
    getElementById: (id) => (id === "memory" ? list : null),
    createElement: node,
  };
  t.after(() => delete globalThis.document);

  const update = openMemoryList();
  const patches = [
    { id: 0, name: "Currants", portions: 0 },
    { id: 1, name: "Pears", portions: 4 },
  ];
  const live = [
    { patchId: 0, portions: 2, tick: 12 },
    { patchId: 1, portions: 0, tick: 7 },
  ];
  const labels = (row) => row.children.slice(1).map((item) => item.textContent);
  update(live, patches);
  const [bush, tree] = list.children;
  const [fruit] = bush.children;
  const [empty] = tree.children;
  assert.equal(fruit.style.width, "29px");
  assert.deepEqual(labels(bush), ["Currants", "2 left", "H12"]);
  assert.deepEqual(labels(tree), ["Pears", "Empty", "H7"]);
  assert.equal(canvases, 2);
  assert.ok(paints > 0);
  const initial = { canvases, paints, writes };
  update(structuredClone(live), structuredClone(patches));
  assert.deepEqual({ canvases, paints, writes }, initial);
  assert.equal(list.children[0], bush);
  assert.equal(bush.children[0], fruit);
  assert.equal(list.children[1], tree);
  assert.equal(tree.children[0], empty);

  const earlier = [{ patchId: 0, portions: 1, tick: 3 }];
  update(earlier, [{ ...patches[0], name: "Red currants" }]);
  assert.equal(list.children.length, 1);
  assert.equal(list.children[0], bush);
  assert.deepEqual(labels(bush), ["Red currants", "1 left", "H3"]);
  assert.equal(bush.children[0], fruit);
  assert.equal(paints, initial.paints);

  update(live, patches);
  assert.deepEqual(labels(bush), ["Currants", "2 left", "H12"]);
  const pear = list.children[1];
  const [bare] = pear.children;
  const before = canvases;
  update([{ ...live[1], portions: 3 }, live[0]], patches);
  assert.equal(list.children[0], pear);
  assert.equal(list.children[1], bush);
  assert.notEqual(pear.children[0], bare);
  assert.equal(bush.children[0], fruit);
  assert.equal(canvases, before + 1);
  assert.deepEqual(labels(pear), ["Pears", "3 left", "H7"]);

  const blackberries = [{ ...patches[0], isBlackberry: true, name: "Blackberries" }];
  update(earlier, blackberries);
  assert.notEqual(bush.children[0], fruit);
  assert.deepEqual(labels(bush), ["Blackberries", "1 left", "H3"]);
  const picked = [{ patchId: 0, portions: 0, tick: 4 }];
  update(picked, blackberries);
  const [leaves] = bush.children;
  update(picked, patches);
  assert.equal(bush.children[0], leaves);
  assert.deepEqual(labels(bush), ["Currants", "Empty", "H4"]);

  update([], patches);
  assert.equal(list.children.length, 0);
  update(live, patches);
  assert.deepEqual(labels(list.children[1]), ["Pears", "Empty", "H7"]);
});
