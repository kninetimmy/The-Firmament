import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { openCampRecords } = await import("../src/observer/camp-records.ts");
hooks.deregister();

test("Camp records read sightings only while open and follow the displayed hour", (t) => {
  let reads = 0;
  let writes = 0;
  function node() {
    return {
      children: [],
      append(...items) {
        this.children.push(...items);
      },
      classList: {
        toggle(name, value) {
          this[name] = value;
        },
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
  const details = { open: false, hidden: true };
  const list = node();
  globalThis.document = {
    getElementById: (id) => ({ "camp-records": details, "camp-list": list })[id],
    createElement: node,
  };
  t.after(() => delete globalThis.document);

  const site = { x: 3, y: -2 };
  const camp = { site, builderId: 0, founded: 2, lastUsed: 2, uses: 1, decayHours: 10 };
  const well = { site: { x: 3, y: 4 }, uses: 0, well: { diggerId: 0, dugAt: 9 } };
  const other = { ...camp, site: { x: -3, y: -2 }, founded: 11, lastUsed: 11 };
  const people = [
    {
      name: "Ari",
      get sites() {
        reads++;
        return [{ site }];
      },
    },
    { name: "Pia", sites: [{ site: { ...site } }] },
  ];
  const past = { people, camps: [camp], tick: 3 };
  const live = { people, camps: [camp, well, other], tick: 12 };
  let world = past;
  const visits = [];
  const update = openCampRecords(() => world, (at) => visits.push(at));
  update();
  world = live;
  update();
  assert.equal(details.hidden, false);
  assert.equal(reads, 0);
  assert.equal(list.children.length, 0);

  details.open = true;
  details.ontoggle();
  const [ring, water, unremembered] = list.children;
  assert.equal(reads, 1);
  assert.equal(ring.classList.ruin, true);
  assert.equal(ring.children[2].textContent, "1 use · Last used H2 · Remembered by Ari, Pia");
  assert.equal(water.children[2].textContent, "Fresh water");
  assert.match(unremembered.children[2].textContent, /Nobody remembers$/);
  water.onclick();
  assert.deepEqual(visits, [well.site]);
  world = { ...live, camps: [camp, { ...well, well: { ...well.well, stage: "hole" } }, other] };
  update();
  assert.equal(water.children[0].textContent, "Water hole (3, 4) · Locate");
  assert.equal(water.children[2].textContent, "Shallow, muddy water");
  world = { ...live, camps: [camp, { ...well, well: undefined }, other] };
  update();
  assert.equal(water.hidden, true, "a collapsed hole stays in the records");
  assert.equal(unremembered.hidden, false);
  world = live;
  update();
  assert.equal(water.hidden, false);
  const initialWrites = writes;
  world = { ...live, tick: 13 };
  update();
  assert.equal(writes, initialWrites);

  details.open = false;
  details.ontoggle();
  const before = reads;
  world = past;
  update();
  assert.equal(reads, before);
  assert.equal(writes, initialWrites);
  details.open = true;
  details.ontoggle();
  assert.equal(water.hidden, true);
  assert.equal(ring.classList.ruin, false);
  world = { ...past, people: [...people, { name: "Uma", base: { site } }] };
  update();
  assert.equal(ring.children[0].textContent, "Base (3, -2) · Locate");
  assert.match(ring.children[2].textContent, /Base for Uma$/);
  world = { ...past, camps: [] };
  update();
  assert.equal(details.hidden, true);
  world = live;
  update();
  assert.equal(details.hidden, false);
  assert.equal(water.hidden, false);
  assert.equal(ring.classList.ruin, true);
});
