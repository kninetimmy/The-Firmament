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

const head = { x: 15088, y: -7626 };
const tail = { x: 15088, y: -7628 };
const canal = {
  site: head, intake: { x: 15089, y: -7626 }, growerId: 0,
  dug: { personId: 0, tick: 77 }, opened: { personId: 0, tick: 78 },
};
const diversion = { canal, tick: 84, drawn: 2, seeped: 0, tail, tailGrowerId: 1 };

function trace(t, site, field) {
  function node() {
    return { children: [], append(...items) { this.children.push(...items); } };
  }
  globalThis.document = { createElement: node };
  t.after(() => { delete globalThis.document; });
  const root = node();
  const visits = [];
  const world = {
    tick: 84, patches: [{ name: "Pears" }],
    people: ["Tavi Briar", "Mara Cove"].map((name, id) => ({ id, name, goal: { code: "Rested" } })),
  };
  const camp = {
    site, builderId: 0, founded: 61, lastUsed: 78, decayHours: 168,
    field: { growerId: 1, sownAt: 72, tendedAt: 76, ripeAt: 96, seedPatchId: 0, ...field },
  };
  inspectSettlement(root, world, camp, { revisit: (...args) => visits.push(args) });
  const buttons = root.children.filter((child) => child.onclick);
  function click(label) {
    const item = buttons.find((child) => child.children[0].textContent.includes(label));
    assert.ok(item, `Missing ${label}`);
    item.onclick();
    return item.children[1].textContent;
  }
  return { visits, click, labels: buttons.map((item) => item.children[0].textContent) };
}

test("The lower field links to both hours of work, the river and the two growers", (t) => {
  const { visits, click } = trace(t, tail, { diversion });
  assert.match(click("Canal dug by Tavi Briar"), /15089, -7626/);
  click("Bank opened by Tavi Briar");
  assert.match(click("One measure reached this field"), /2 drawn.*0 lost/);
  assert.match(click("Mara Cove’s downstream row"), /15088, -7626.*15088, -7628/);
  assert.deepEqual(visits, [[77, 0, head], [78, 0, head], [84, 0, head], [84, 1, tail]]);
});

test("An empty intake points to the diversion that exhausted the bend, not a gain", (t) => {
  const local = { ...canal, site: tail, dug: { personId: 1, tick: 75 }, opened: { personId: 1, tick: 76 } };
  const { visits, click, labels } = trace(t, tail, {
    canal: local, diversion: { ...diversion, drawn: 1, tail: null, tailGrowerId: null },
  });
  click("Canal dug by Mara");
  click("Canal dug by Tavi");
  click("No water left");
  assert.deepEqual(visits, [[75, 1, tail], [77, 0, head], [84, 0, head]]);
  assert.ok(!labels.some((label) => label.includes("reached this field")));
});

test("An unfinished cut does not reveal an opening or a delivery", (t) => {
  const { labels } = trace(t, head, { canal: { ...canal, opened: null } });
  assert.ok(labels.some((label) => label.includes("Canal dug")));
  assert.ok(!labels.some((label) => /Bank opened|measure|downstream/.test(label)));
});
