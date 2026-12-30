import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { registerHooks } from "node:module";
import test from "node:test";
import { drawingContext } from "./drawing-context.mjs";

const hooks = registerHooks({
  resolve(name, context, next) {
    const local = context.parentURL?.endsWith(".ts") && /^\.\/[\w-]+$/.test(name);
    return next(local ? `${name}.ts` : name, context);
  },
});
const { claimants, claimLabel, isHole, outline, supportsTerritories, territoryIndex } =
  await import("../src/observer/territories.ts");
const { placeNames } = await import("../src/observer/territory-map.ts");
const { openTerritories } = await import("../src/observer/territory-layer.ts");
const { showStanding, territoryList } = await import("../src/observer/territory-journal.ts");
const { inspectSettlement, settlementList } = await import("../src/observer/settlements.ts");
hooks.deregister();

const markup = readFileSync(new URL("../src/observer/index.html", import.meta.url), "utf8");
const period = 65536;
const at = (x, y = 0) => ({ x: x - Math.floor(x / period + 0.5) * period, y });
const claim = (site, markedAt, personId = 0, secondId = 1) => ({ site, markedAt, personId, secondId });

function camp(name, foundedAt, claims, seat = claims[0].site) {
  return {
    site: seat, builderId: 0, founded: 1, lastUsed: 90, uses: 4, decayHours: 100,
    territory: { name, foundedAt, founderId: 0, witnessId: 1, claims },
  };
}

const people = ["Mina Hill", "Vale Ash", "Oak Fen"].map((name, id) => ({
  id, name, home: at(0), at: at(0), goal: { code: "Rested", action: "Rested" },
}));

// Hill Haven crosses the date line. Fen Green claims its easternmost plot too.
const haven = camp("Hill Haven", 20, [
  claim(at(32767), 20), claim(at(32768), 26), claim(at(32769), 32, 1, 0),
]);
const green = camp("Fen Green", 40, [claim(at(32770), 40, 2, 1), claim(at(32769), 46, 2, 0)]);
const world = {
  rules: "frontier-126", wraps: true, tick: 90, people, camps: [haven, green], patches: [], events: [],
};

function page(t) {
  function node() {
    return {
      children: [], dataset: {}, hidden: false, offsetWidth: 90,
      style: { setProperty() {} },
      classList: { names: new Set(), toggle(name, on) { this.names[on ? "add" : "delete"](name); } },
      append(...items) { this.children.push(...items); },
      replaceChildren(...items) { this.children = items; },
      setAttribute(key, value) { this[key] = value; },
      getContext() { return drawingContext(this); },
      remove() { this.removed = true; },
      focus() { this.focused = true; },
      getBoundingClientRect() {
        const none = { left: 0, top: 0, width: 0, height: 0 };
        const { left, top, width, height } = (!this.hidden && this.box) || none;
        return { left, top, width, height, right: left + width, bottom: top + height };
      },
    };
  }
  const fields = Object.fromEntries([...markup.matchAll(/\bid="([\w-]+)"/g)].map(([, id]) => [id, node()]));
  globalThis.HTMLCanvasElement = Object;
  globalThis.document = { getElementById: (id) => fields[id], createElement: node };
  t.after(() => {
    delete globalThis.document;
    delete globalThis.HTMLCanvasElement;
  });
  return fields;
}
const read = (node) => typeof node === "string" ? node : (node.textContent ?? "") + node.children.map(read).join("");
const find = (node, label) => node.children.find((item) => label.test(read(item)));

test("only worlds whose rules include territories offer the borders", () => {
  for (const [rules, expected] of [
    ["frontier-126", true], ["frontier-140", true], ["frontier-125", false], ["frontier-9", false], ["valley-126", false], [undefined, false],
  ]) assert.equal(supportsTerritories({ rules }), expected, rules);
});

test("a border surrounds exactly the claimed plots, with holes and pinched corners kept apart", () => {
  const plots = (...rows) => rows.flatMap((row, y) => [...row].flatMap((c, x) => (c === "#" ? [{ x, y }] : [])));
  const area = (loop) => loop.reduce((sum, { x, y }, i) => {
    const next = loop[(i + 1) % loop.length];
    return sum + (x * next.y - next.x * y) / 2;
  }, 0);
  const bend = outline(plots("##", "#."));
  assert.equal(bend.length, 1);
  assert.equal(bend[0].length, 6, "a straight run needs no extra corners");
  const ring = outline(plots("###", "#.#", "###"));
  assert.deepEqual(ring.map(isHole).sort(), [false, true]);
  const corner = outline(plots("#.", ".#"));
  assert.equal(corner.length, 2);
  assert.ok(corner.every((loop) => loop.length === 4 && !isHole(loop)));
  for (const shape of [["##", "#."], ["###", "#.#", "###"], ["#.", ".#"], ["##.", "#.#", ".##"], ["####", "#..#", "#.##", "###."]]) {
    const claimed = plots(...shape);
    assert.equal(outline(claimed).reduce((sum, loop) => sum + area(loop), 0), claimed.length, shape.join("/"));
  }
});

test("a claim keeps its voters and hour, an overlap keeps both towns, and open ground says nothing", () => {
  const { list, ground } = territoryIndex(world);
  assert.deepEqual(list.map((t) => [t.name, t.plots.map((p) => p.x), t.contested]), [
    ["Hill Haven", [0, 1, 2], 1], ["Fen Green", [0, -1], 1],
  ]);
  assert.equal(ground.size, 4, "one entry per claimed plot");
  assert.equal(claimLabel(world, at(32768)), "Hill Haven · Claimed H26 by Mina Hill, seconded by Vale Ash");
  assert.equal(claimLabel(world, at(32769)), "Contested · Hill Haven and Fen Green");
  assert.deepEqual(claimants(world, at(32769)).map((c) => [c.claim.markedAt, c.claim.personId]), [[32, 1], [46, 2]]);
  for (const site of [at(32766), at(32768, 1), at(0)]) {
    assert.deepEqual(claimants(world, site), []);
    assert.equal(claimLabel(world, site), "");
  }
});

test("borders are rebuilt for a new claim only, and colors outlast later towns and earlier hours", () => {
  const index = territoryIndex(world);
  const busy = { ...world, camps: [structuredClone({ ...haven, lastUsed: 91 }), green, { site: at(5) }] };
  assert.equal(territoryIndex(busy), index, "a used bed is not a border change");
  const ink = (camps) => Object.fromEntries(territoryIndex({ ...world, camps }).list.map((t) => [t.name, t.ink]));
  const before = ink([haven]);
  const later = Array.from({ length: 12 }, (_, i) => camp(`Town ${i}`, 60 + i, [claim(at(32700 + 3 * i, 4), 60 + i)]));
  const after = ink([...later, green, haven]);
  assert.equal(after["Hill Haven"], before["Hill Haven"]);
  assert.notEqual(after["Fen Green"], after["Hill Haven"]);
  assert.equal(new Set(Object.values(after)).size, 8, "every ink is used before two towns share one");
  const lapsed = camp("Hill Haven", 20, [], haven.site);
  const changed = territoryIndex({ ...world, camps: [lapsed, green] });
  assert.notEqual(changed, index);
  assert.deepEqual(changed.list.map((t) => [t.plots.length, t.contested]), [[0, 0], [2, 0]]);
  assert.equal(changed.list[1].ink, after["Fen Green"], "a lapsed town still holds its color");
});

test("names avoid people counts and each other, and a crowded name is counted on its neighbor", () => {
  const screen = { width: 900, height: 600 };
  const plate = (x, y, size = 0, width = 100) =>
    ({ width, left: x, right: x + size, top: y, bottom: y + size, crown: x + size / 2, foot: x + size / 2 });
  const badges = [{ x: 400, y: 300 }];
  const plates = [plate(400, 300), plate(402, 301), plate(398, 299), plate(650, 300, 60)];
  const spots = placeNames(plates, badges, [], screen);
  const boxes = [
    ...badges.map((b) => ({ ...b, width: 28, height: 26 })),
    ...spots.flatMap((s, i) => ("x" in s ? [{ ...s, width: plates[i].width, height: 26 }] : [])),
  ];
  assert.deepEqual(spots.map((s) => "x" in s), [true, true, false, true], "two fit around one count");
  boxes.forEach((a, i) => {
    for (const b of boxes.slice(0, i))
      assert.ok(Math.abs(a.x - b.x) >= (a.width + b.width) / 2 || Math.abs(a.y - b.y) >= (a.height + b.height) / 2);
  });
  // At World scale a whole district can fall on one pixel.
  const crowd = placeNames(Array.from({ length: 12 }, () => plate(400, 300)), badges, [], screen);
  assert.ok("x" in crowd[0]);
  assert.ok(crowd.some((s) => "under" in s));
  assert.ok(crowd.every((s) => "x" in s || "x" in crowd[s.under]), "no name disappears without a trace");
});

test("up close, a name stays in view after its northern border leaves the screen", () => {
  const screen = { width: 400, height: 300 };
  const large = { width: 100, left: -500, right: 300, top: -400, bottom: 900, crown: -100, foot: -100 };
  const [spot] = placeNames([large], [], [], screen);
  assert.ok(spot.x > 50 && spot.x < 350 && spot.y > 0 && spot.y < 150);
});

test("a name slides out from under the controls while part of its ground still shows", () => {
  const screen = { width: 1080, height: 900 };
  const toggle = { x: 998, y: 88, width: 125, height: 38 };
  const card = { x: 919, y: 221, width: 286, height: 216 };
  const controls = [toggle, card];
  const plate = (left, top, right, bottom) =>
    ({ width: 130, left, top, right, bottom, crown: (left + right) / 2, foot: (left + right) / 2 });
  const place = (...box) => placeNames([plate(...box)], [], controls, screen)[0];
  const clear = ({ x, y }) => controls.every((c) =>
    Math.abs(c.x - x) >= (c.width + 130) / 2 || Math.abs(c.y - y) >= (c.height + 26) / 2);
  const west = place(690, 230, 960, 300);
  assert.ok(clear(west) && west.x > 690 && west.x < 776, "beside the card, over its own ground");
  const south = place(850, 200, 1000, 500);
  assert.ok(clear(south) && south.y > 329);
  const wide = place(735, 290, 775, 330);
  assert.ok(clear(wide), "a name can be wider than its ground");
  assert.equal(place(850, 200, 950, 280), undefined, "ground hidden by the card has no name to misplace");
  assert.deepEqual(placeNames([plate(850, 200, 950, 280)], [], [], screen), [{ x: 900, y: 182 }]);
});
test("the journal keeps where someone belongs apart from where they are", (t) => {
  const { standing: root } = page(t);
  const lines = (person, camps = world.camps) => {
    showStanding(root, { ...world, camps }, { ...people[0], ...person });
    return root.children.map((row) => row.children.map(read));
  };
  const allegiance = { seat: haven.site, since: 24 };
  assert.deepEqual(lines({}), [["Belongs to", "No territory"], ["Currently in", "Unclaimed"]]);
  assert.deepEqual(lines({ allegiance, at: at(32768) }), [
    ["Belongs to", "Hill Haven · Pledged H24"], ["Currently in", "Hill Haven"],
  ]);
  assert.deepEqual(lines({ allegiance, at: at(32769) }), [
    ["Belongs to", "Hill Haven · Pledged H24"], ["Currently in", "Contested · Hill Haven and Fen Green"],
  ]);
  assert.deepEqual(lines({ allegiance, at: at(32770) }), [
    ["Belongs to", "Hill Haven · Abroad · Pledged H24"], ["Currently in", "Fen Green"],
  ]);
  const [belongs, place] = root.children.map((row) => row.children[1]);
  assert.deepEqual(belongs.children.flatMap((c) => c.dataset ?? []), [{ seat: "32767,0" }, { hour: "24" }]);
  assert.deepEqual(place.children.flatMap((c) => c.dataset ?? []), [{ seat: "-32766,0" }]);
  const lapsed = camp("Hill Haven", 20, [], haven.site);
  assert.deepEqual(lines({ allegiance }, [lapsed]), [
    ["Belongs to", "Formerly Hill Haven · Pledged H24"], ["Currently in", "Unclaimed"],
  ]);
  assert.deepEqual(lines({ allegiance, at: at(32768), goal: { code: "Died" } }), [
    ["Belongs to", "Formerly Hill Haven · Pledged H24"],
  ]);
  showStanding(root, { ...world, rules: "frontier-125" }, people[0]);
  assert.equal(root.hidden, true);
});

test("a settlement record links each claim to its vote and counts living members abroad", (t) => {
  page(t);
  const extended = camp("Hill Haven", 20, [
    claim(haven.site, 50, 1, 2), ...Array.from({ length: 6 }, (_, i) => claim(at(32767, i + 1), 56 + 6 * i)),
    claim(at(32769), 92, 1, 0),
  ]);
  const pledged = (id, more) => ({ ...people[id], allegiance: { seat: haven.site, since: 50 }, ...more });
  const now = { ...world, camps: [extended, green],
    people: [pledged(0, { at: at(900) }), pledged(1), pledged(2, { goal: { code: "Died" } })] };
  const root = { children: [], append(...items) { this.children.push(...items); } };
  const visits = [];
  inspectSettlement(root, now, extended, { revisit: (...args) => visits.push(args) });
  const text = root.children.map(read);
  const start = text.indexOf("Territory · Hill Haven");
  assert.equal(text[start + 1], "8 plots claimed · 1 contested · 2 members, at home or abroad");
  assert.match(text[start + 2], /^Named by Mina Hill · H20Vale Ash seconded/);
  assert.match(text[start + 3], /^Claimed \(-32767, 0\) · H92Vale Ash proposed it\. Mina Hill seconded\. Also claimed by Fen Green\.$/);
  assert.match(text[start + 8], /^3 earlier claims\./);
  root.children[start + 2].onclick();
  root.children[start + 3].onclick();
  assert.deepEqual(visits, [[20, 0], [92, 1]]);

  // After a ruin, the same name returns with a new vote at the meeting place.
  root.children = [];
  inspectSettlement(root, now, { ...extended, territory: { ...extended.territory, claims: [claim(haven.site, 50, 1, 2)] } },
    { revisit: (...args) => visits.push(args) });
  find(root, /^Meeting place reclaimed · H50/).onclick();
  assert.deepEqual(visits.at(-1), [50, 1]);

  assert.match(settlementList(now, () => {}).map((row) => row.detail).join(), /Territory of Fen Green/);
  let opened;
  const [largest, other] = territoryList(now, (camp) => { opened = camp; });
  assert.equal(largest.title, "Hill Haven · 8 plots");
  assert.match(largest.detail, /2 members/);
  assert.match(other.detail, /0 members.*1 contested plot/);
  other.choose();
  assert.equal(opened, green);
});

function openLayer(t) {
  const fields = page(t);
  const scene = { x: 0, y: 0, scale: { x: 1 }, layers: [], addChild(layer) { this.layers.push(layer); return layer; } };
  const calls = [];
  const log = (name) => (...args) => calls.push([name, ...args]);
  const layer = openTerritories(scene, true, {
    frame: log("frame"), record: log("record"), revisit: log("revisit"), all: log("all"),
  });
  const screen = { width: 1000, height: 600 };
  // Center the view on a plot at a given number of screen pixels per plot.
  function look(plot, pixels, badges = []) {
    const scale = pixels / 24;
    scene.scale.x = scale;
    scene.x = screen.width / 2 - (plot.x + 0.5) * pixels;
    scene.y = screen.height / 2 - (plot.y + 0.5) * pixels;
    layer.draw(scale, screen, badges);
  }
  return { ...fields, scene, screen, layer, calls, look };
}
const middle = (column, row = 0) => ({ x: (column + 0.5) * 24, y: (row + 0.5) * 24, slack: 0 });

test("the control works before the first town votes, and stays off until asked", (t) => {
  const { territories, "territory-card": card, "territory-record": record, "territory-names": names, layer, look } = openLayer(t);
  const early = { ...world, camps: [] };
  layer.update(early, 0);
  layer.update(world, 0);
  look(haven.site, 12);
  assert.equal(names.children.length, 0);
  assert.equal(layer.tap(middle(32767)), false);
  layer.update(early, 0);
  territories.onclick();
  assert.equal(territories["aria-pressed"], "true");
  assert.equal(card.hidden, false);
  assert.match(read(record), /Nobody has named a territory yet/);
  layer.update(world, 0);
  assert.match(read(record), /2 territories · 4 plots · 1 contested/);
  look(haven.site, 12);
  assert.deepEqual(names.children.map(read), ["Hill Haven", "Fen Green"]);
  territories.onclick();
  assert.equal(card.hidden, true);
  assert.ok(names.children.every((name) => name.removed));
});

test("one border crosses the date line in place, and drawing never rereads camps or people", (t) => {
  const { territories, scene, layer, look } = openLayer(t);
  territories.onclick();
  const guarded = { ...world };
  layer.update(guarded, 0);
  for (const key of ["camps", "people"])
    Object.defineProperty(guarded, key, { get() { throw new Error(`The map read every row of ${key}.`); } });
  const [grounds, borders] = scene.layers;
  // Look from the east side of the line. Hill Haven's seat is stored on the west side.
  for (const pixels of [3, 12, 100]) {
    look(at(32768), pixels);
    assert.equal(borders.visible, true);
    const drawn = borders.children.filter((g) => g.visible && g.context.instructions.length)
      .map((g) => [(g.x + g.context.bounds.minX) / 24, (g.x + g.context.bounds.maxX) / 24]);
    assert.deepEqual(drawn, [[-32769, -32766], [-32767, -32765]]);
    const hatched = grounds.children.flatMap((g) => g.children.filter((c) => c.anchor).map((c) => (g.x + c.x) / 24));
    assert.deepEqual(hatched, [-32767], "one hatched plot, however many claims it has");
  }
  look(at(32768), 0.02);
  assert.equal(borders.visible, false);
});

test("names keep clear of the open card and return when it closes", (t) => {
  const { territories, "territory-card": card, "territory-close": close, "territory-names": names, layer, look } = openLayer(t);
  // The map starts below a header, and the card covers the middle of the view.
  names.box = { left: 0, top: 50, width: 1000, height: 600 };
  territories.box = { left: 870, top: 110, width: 120, height: 38 };
  card.box = { left: 440, top: 250, width: 550, height: 200 };
  const place = (i) => names.children[i].style.transform.match(/-?\d+/g).slice(0, 2).map(Number);
  territories.onclick();
  layer.update(world, 0);
  look(at(32768), 100);
  const [x, y] = place(0);
  assert.ok(x + 45 <= 440 || y + 13 <= 200 || y - 13 >= 400, `${x}, ${y}`);
  close.onclick();
  look(at(32768), 100);
  assert.deepEqual(place(0), [500, 232], "above the middle of its northern border");
});

test("on a narrow map, names leave the button's row to the ground readout", (t) => {
  const { territories, "territory-names": names, layer, screen, look } = openLayer(t);
  Object.assign(screen, { width: 390, height: 365 });
  names.box = { left: 0, top: 98, width: 390, height: 365 };
  territories.box = { left: 264, top: 158, width: 116, height: 38 };
  territories.onclick();
  layer.update(world, 0);
  // The northern border falls just below the row, at the far end from the button.
  look({ x: 32769, y: 0.7 }, 80);
  for (const name of names.children.filter((name) => !name.hidden)) {
    const y = Number(name.style.transform.match(/, (-?\d+)px/)[1]);
    assert.ok(y - 13 >= 98, `${read(name)} at ${y}`);
  }
  assert.ok(names.children.some((name) => !name.hidden));
});

test("a still map leaves its names alone until the view, a count, a claim or the card changes", (t) => {
  const { territories, "territory-card": card, "territory-names": names, layer, look } = openLayer(t);
  territories.onclick();
  layer.update({ ...world, camps: [...world.camps] }, 0);
  const badges = [{ x: 900, y: 500 }];
  look(at(32768), 100, badges);
  const [name] = names.children;
  const settled = name.style.transform;
  const moves = (change) => {
    name.style.transform = "untouched";
    change();
    return name.style.transform === settled;
  };
  // The hour passes and people's rows are replaced, but no border or count moves.
  assert.equal(moves(() => {
    layer.update({ ...world, tick: 91, people: [...people], camps: [...world.camps] }, 0);
    look(at(32768), 100, [{ ...badges[0] }]);
  }), false);
  assert.equal(moves(() => look(at(32768), 100, [{ x: 901, y: 500 }])), true, "a people count moved");
  assert.equal(moves(() => {
    card.box = { left: 0, top: 590, width: 40, height: 10 };
    layer.tap(middle(-32768));
    look(at(32768), 100, [{ x: 901, y: 500 }]);
  }), true, "a plot was picked");
  const extended = { ...green, territory: { ...green.territory, claims: [...green.territory.claims, claim(at(32771), 52)] } };
  assert.equal(moves(() => {
    layer.update({ ...world, camps: [haven, extended] }, 0);
    look(at(32768), 100, [{ x: 901, y: 500 }]);
  }), true, "a claim was added");
  look(at(32769), 100, [{ x: 901, y: 500 }]);
  assert.notEqual(name.style.transform, settled, "the map moved");
});
test("tapping a claimed plot names its voters and opens that vote; vacant ground stays silent", (t) => {
  const { territories, "territory-card": card, "territory-record": record, "territory-title": title, layer, calls, look } = openLayer(t);
  territories.onclick();
  layer.update(world, 0);
  look(at(32768), 100);
  assert.equal(layer.tap(middle(-32768)), true);
  assert.match(read(record), /At \(-32768, 0\)Hill Haven.*Mina Hill proposed this claim at H26\. Vale Ash seconded it\./);
  find(record, /Revisit the vote/).onclick();
  assert.deepEqual(calls.pop(), ["revisit", 26, 0, haven.site]);

  let inspected = false;
  layer.tap(middle(-32767), () => { inspected = true; });
  assert.equal(title.textContent, "Contested plot");
  const votes = record.children.filter((item) => /Revisit the vote/.test(read(item)));
  for (const vote of votes) vote.onclick();
  assert.deepEqual(calls.splice(0), [["revisit", 32, 1, haven.site], ["revisit", 46, 2, green.site]]);
  find(record, /Inspect this plot/).onclick();
  assert.ok(inspected);

  // The same plot, before anyone had claimed it.
  layer.update({ ...world, tick: 10, camps: [{ ...haven, territory: undefined }] }, 0);
  assert.match(read(record), /Nobody claims \(-32767, 0\)/);
  layer.update(world, 0);
  assert.equal(layer.tap({ ...middle(-32768, 1), slack: 9 }), false, "a near miss up close is still vacant ground");
  assert.equal(card.hidden, true);
  layer.hover(middle(-32768));
  assert.match(layer.note, /^Hill Haven · Claimed H26/);
  layer.hover(middle(-32768, 1));
  assert.equal(layer.note, "");
  // A fingertip covers several plots at Region scale.
  look(at(32768), 8);
  assert.equal(layer.tap({ ...middle(-32768, 1), slack: 42 }), true);
  assert.match(read(record), /At \(-32768, 0\)/);
});

test("from the whole world, a name leads to its borders and its founding vote", (t) => {
  const { territories, "territory-names": names, "territory-record": record, layer, calls, look } = openLayer(t);
  territories.onclick();
  layer.update(world, 0);
  look(at(32768), 0.02);
  const shown = names.children.filter((name) => !name.hidden);
  assert.ok(shown.length >= 1);
  shown[0].onclick();
  const [name, area, width] = calls.shift();
  assert.equal(name, "frame");
  assert.equal(area.x / 24, 32768.5, "the middle of three plots, before wrapping");
  assert.equal(width, 72);
  assert.match(read(record), /Mina Hill proposed the name at H20\. Vale Ash seconded it\./);
  find(record, /Revisit the naming/).onclick();
  assert.deepEqual(calls.pop(), ["revisit", 20, 0, haven.site]);
});
