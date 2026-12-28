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
const { footpathAt, footpathCrossings, footpathLabel, footpathTile, planStreetAt } =
  await import("../src/observer/footpaths.ts");
const { mainStreet } = await import("../src/observer/public-works.ts");
const { openSites } = await import("../src/observer/sites.ts");
hooks.deregister();

test.before(() => {
  globalThis.HTMLCanvasElement = RasterCanvas;
  globalThis.document = { createElement: () => new RasterCanvas() };
});
test.after(() => {
  delete globalThis.HTMLCanvasElement;
  delete globalThis.document;
});

const period = 65536;
const at = (x, y = 0) => ({ x: x - Math.floor(x / period + 0.5) * period, y });
const worn = (from, to, more) =>
  ({ from, to, trips: 4, lastWalkAt: 38, firstWalkerId: 0, sharedAt: 30, ...more });
const paved = (from, to) => worn(from, to, { pavedAt: 36, builderId: 1, helperId: 2 });
const everywhere = () => true;
const [east, south, west, north] = [1, 2, 4, 8];

// One pixel per map unit. `column` is the plot in view, even past the date line.
function openView(column = 0) {
  const scene = { x: -column * 24, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, true);
  return (world, plan = false) => {
    sites.draw({ tick: 40, patches: [], people: [], ...world }, 200, 100, false, undefined, plan);
    return scene.layer.children.filter((s) => s.visible).map((s) => ({
      x: (s.x - 12) / 24, y: (s.y - 12) / 24, alpha: s.alpha, pixels: s.texture.source.resource.pixels,
    }));
  };
}

test("a path reaches exactly the sides people walked, through every turn and junction", () => {
  const rim = ["23,12", "12,23", "0,12", "12,0"];
  for (let mask = 1; mask < 16; mask++) {
    const open = rim.filter((_, side) => mask & (1 << side));
    for (const style of [0, 1, 2]) {
      const { pixels } = footpathTile({ worn: mask, paved: 0 }, style);
      assert.deepEqual(rim.filter((key) => pixels.has(key)), open, `trail ${mask}, drawing ${style}`);
      assert.ok(open.every((key) => pixels.get(key).length === 7), "the trail breaks at the plot edge");
      // Wide enough for one walker. The verge beside it stays see-through.
      const solid = [...pixels].filter(([key, color]) => key.startsWith("23,") && color.length === 7);
      assert.ok(solid.length <= 7, `the trail is as wide as a street: ${solid.length}`);
    }
    const street = footpathTile({ worn: 0, paved: mask }, 0).pixels;
    assert.deepEqual(rim.filter((key) => street.has(key)), open, `street ${mask}`);
    assert.notDeepEqual(street, footpathTile({ worn: mask, paved: 0 }, 0).pixels);
    assert.notDeepEqual(street, mainStreet(mask).pixels);
  }
});

test("a lone walker's track and an older world add nothing to the map", () => {
  const draw = openView();
  const camps = [{ site: at(1), lastUsed: 39, decayHours: 48, mainRoad: { openedAt: 20, course: [at(3), at(2), at(1)] },
    street: { approach: at(1, 1), pavedAt: 20 } }];
  for (const plan of [false, true]) {
    const before = draw({ camps }, plan);
    assert.ok(before.length);
    for (const footpaths of [null, [], [worn(at(2), at(2, 1), { sharedAt: null }), worn(at(4), at(5), { sharedAt: undefined })]])
      assert.deepEqual(draw({ camps, footpaths }, plan), before);
  }
});

test("a path turns across the date line without a gap, and fades from the map", () => {
  const draw = openView(32766);
  // Stored west to east by coordinate, so the seam runs from -32768 to 32767.
  const seam = worn(at(32768), at(32767));
  const corner = worn(at(32768), at(32768, 1));
  const spur = worn(at(32768), at(32769));
  const plots = (footpaths) => draw({ footpaths }).map(({ x, y }) => [x, y]);
  assert.deepEqual(plots([seam, corner, spur]).sort(), [[32767, 0], [32768, 0], [32768, 1], [32769, 0]]);
  const junction = footpathCrossings({ footpaths: [seam, corner, spur] }, everywhere).get("-32768,0");
  assert.equal(junction.worn, west | south | east);
  assert.deepEqual(plots([seam, corner]).sort(), [[32767, 0], [32768, 0], [32768, 1]]);
  assert.equal(footpathCrossings({ footpaths: [seam, corner] }, everywhere).get("-32768,0").worn, west | south);
  assert.deepEqual(plots([]), []);
});

test("the crew's street opens the main road's kerb, while a trail only dusts it", () => {
  const draw = openView();
  const camps = [{ site: at(1, 1), lastUsed: 39, decayHours: 48, mainRoad: { openedAt: 20, course: [at(3, 1), at(2, 1), at(1, 1)] } }];
  const here = (footpaths) => draw({ camps, footpaths }).filter(({ x, y }) => x === 2 && y === 1);
  const [road, ...rest] = here([]);
  assert.equal(rest.length, 0);
  const kerb = "12,17";
  const joins = [paved, worn].map((path) => {
    const [approach, same, mouth, ...others] = here([path(at(2, 1), at(2, 2))]);
    assert.equal(others.length, 0);
    assert.ok(approach.pixels.has("12,23"));
    assert.deepEqual(same, road, "the main road itself was redrawn");
    assert.ok(mouth.pixels.has(kerb) && !mouth.pixels.has("12,6"), "only the joined side opens");
    return mouth.pixels.get(kerb);
  });
  assert.equal(joins[0].length, 7, "the kerb still crosses the street");
  assert.equal(joins[1].length, 9, "the trail hides the kerb");
  // The same stretch as the main road needs no opening of its own.
  assert.equal(here([paved(at(2, 1), at(3, 1))]).length, 2);
});

test("a path continues to a delivery lane or a bridge, but never charts one by itself", () => {
  const lane = { site: at(5), lastUsed: 39, decayHours: 48, street: { approach: at(4), pavedAt: 20 } };
  const bridge = { site: at(9), lastUsed: 0, decayHours: 10,
    roadworks: { bridge: { deck: at(10), landing: at(11), builtAt: 5 } } };
  const camps = [lane, bridge];
  const masks = (world) => Object.fromEntries([...footpathCrossings({ tick: 40, camps, ...world }, everywhere)]
    .map(([key, { worn, paved }]) => [key, [worn, paved]]));
  assert.deepEqual(masks({ footpaths: [] }), {});
  const footpaths = [worn(at(3), at(4)), paved(at(5), at(5, 1)), worn(at(11), at(12))];
  assert.deepEqual(masks({ footpaths }), {
    "3,0": [east, 0], "4,0": [west | east, 0],
    "5,0": [0, south | west], "5,1": [0, north],
    "11,0": [east | west, 0], "12,0": [west, 0],
  });
  const ruined = masks({ footpaths, camps: [{ ...lane, lastUsed: -60 }, bridge] });
  assert.deepEqual(ruined["4,0"], [west, 0], "nothing leads to a lane that is gone");
});

test("houses stand over a path up close; the town plan lifts it above them", () => {
  const draw = openView();
  const site = at(1);
  const parts = [{ kind: "Beam", from: "NW", to: "NE" }, { kind: "Roof", from: "NW", to: "NE" }];
  const world = { people: [{}], shelters: [{ site, forks: [], parts, covered: true }] };
  const footpaths = [worn(site, at(2))];
  for (const plan of [false, true]) {
    const before = draw(world, plan);
    const after = draw({ ...world, footpaths }, plan);
    const added = after.filter((s) => !before.some((b) => b.pixels === s.pixels));
    assert.deepEqual(added.map(({ x }) => x), [1, 2]);
    const house = after.findIndex((s) => s.pixels === before.at(-1).pixels);
    const path = after.indexOf(added[0]);
    assert.ok(plan ? path > house : path < house);
    assert.deepEqual(after.filter((s) => !added.includes(s)), before, "the path moved a building");
  }
});

test("pointing at a path tells who wore it and who paved it, on either side of the seam", () => {
  const people = ["Nell", "Tom", "Ada"].map((name) => ({ name }));
  const seam = paved(at(32768), at(32767));
  const trail = worn(at(2), at(2, 1));
  const lone = worn(at(6), at(7), { sharedAt: null });
  const world = { wraps: true, people, footpaths: [trail, lone, seam] };
  const y = 12;
  for (const x of [32768 * 24 - 6, 32768 * 24 + 6, -32768 * 24 + 6])
    assert.equal(footpathAt(world, x, y, 4), seam);
  assert.equal(footpathAt(world, 2 * 24 + 15, 24, 4), trail);
  assert.equal(footpathAt(world, 2 * 24 + 17, 24, 4), undefined);
  assert.equal(footpathAt(world, 2 * 24 + 12, 24 + 17, 4), undefined, "past the end");
  assert.equal(footpathAt(world, 7 * 24, y, 4), undefined);
  assert.equal(footpathLabel(world, trail), "Worn path · 4 walks, Nell first · Shared since H30");
  assert.equal(footpathLabel(world, seam), "Paved street · H36 by Tom and Ada · Over a path worn by 4 walks, Nell first");
});

// Two camps, a fruit tree on each, and the street their neighbors paid for.
const crew = (from, to) => {
  const camp = (site, more) => ({ site, uses: 3, lastUsed: 39, decayHours: 48,
    shelter: { site, forks: ["NW"], parts: [{ kind: "Post", from: "NW", to: "NW" }], covered: false }, ...more });
  const tree = (site, id) => ({ id, site, portions: 2 });
  return { camps: [camp(from), camp(to)], patches: [tree(from, 1), tree(to, 2)], camp };
};

test("on the plan, no camp or tree washes out a paid street between them", () => {
  const draw = openView();
  const { camps, patches, camp } = crew(at(1, 1), at(2, 1));
  const lane = camp(at(3, 1), { street: { approach: at(2, 1), pavedAt: 20 } });
  const world = { camps: [...camps, lane], patches };
  const plan = (footpaths) => draw({ ...world, footpaths }, true);
  const street = plan([paved(at(1, 1), at(2, 1)), worn(at(1, 1), at(1, 2))]);
  const stone = [1, 2].map((x) => street.findIndex((s) => s.x === x && s.y === 1 && s.alpha === 1));
  assert.ok(stone.every((i) => i >= 0));
  const faint = street.flatMap((s, i) => (s.alpha < 1 ? [i] : []));
  assert.equal(faint.length, 8, "three camps and two trees are still on the plan");
  assert.ok(Math.max(...faint) < Math.min(...stone));
  // The delivery lane still covers the end of the street it meets.
  assert.ok(street.findIndex((s) => s.x === 3 && s.alpha === 1) > Math.max(...stone));
  // Without one, the plan keeps its order: trails below the camps, trees last.
  const before = plan(undefined);
  const trail = plan([worn(at(1, 1), at(2, 1))]);
  assert.deepEqual(trail.slice(2), before);
  assert.deepEqual(before.slice(-2).map((s) => s.alpha), [0.18, 0.18]);
  assert.deepEqual(plan([]), before);
});

test("the plan answers for a street on its line and leaves the rest of the plot to the camp", () => {
  const { camps, camp } = crew(at(32767), at(32768));
  const street = paved(at(32768), at(32767));
  const trail = worn(at(32767), at(32767, 1));
  const world = { wraps: true, tick: 40, camps, footpaths: [trail, street] };
  const seam = 32768 * 24;
  for (const y of [9, 12, 15]) assert.equal(planStreetAt(world, seam, y, 4), street);
  for (const y of [2, 7, 17, 22]) assert.equal(planStreetAt(world, seam, y, 4), undefined);
  assert.equal(planStreetAt(world, seam - 12, 15, 4), street, "its stones lie over the trail");
  assert.equal(planStreetAt(world, seam - 12, 18, 4), trail);
  // A delivery lane or an open main road is drawn over the path below it.
  const lane = camp(at(32767), { street: { approach: at(32768), pavedAt: 38 } });
  const road = camp(at(32767), { mainRoad: { openedAt: 38, course: [at(32769), at(32768), at(32767)] } });
  for (const cover of [lane, road]) {
    assert.equal(planStreetAt({ ...world, camps: [cover] }, seam, 12, 4), undefined);
    assert.equal(planStreetAt({ ...world, camps: [{ ...cover, lastUsed: -60 }] }, seam, 12, 4), street);
  }
});

test("a hall, bin or well standing on the plan keeps its own taps", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { return layer; } };
  const sites = openSites(scene, true);
  const { camp } = crew(at(1), at(2));
  const shelter = { site: at(1), forks: [], parts: [], covered: true };
  const world = { tick: 40, people: [], patches: [{ id: 1, site: at(6), portions: 1 }], camps: [
    camp(at(1), { hall: {}, shelter }), camp(at(3), { granary: { stock: [] } }), { site: at(5), well: {}, uses: 0 },
  ] };
  for (const footpaths of [undefined, [worn(at(1), at(2))], [paved(at(1), at(2))]]) {
    sites.draw({ ...world, footpaths }, 200, 100, false, undefined, true);
    assert.ok(sites.covers(1.5 * 24, 12), "hall");
    assert.ok(sites.covers(3.5 * 24 + 8, 10), "bin");
    assert.ok(sites.covers(5.5 * 24, 12), "well");
    for (const x of [2, 4, 6]) assert.ok(!sites.covers((x + 0.5) * 24, 12), `plot ${x} is open ground`);
  }
  sites.draw(world, 200, 100, false);
  assert.ok(!sites.covers(1.5 * 24, 12), "only the plan sets its streets apart");
});

test("shared streets, roofs and live cuts make room in the woods; the region keeps roads and roofs", () => {
  const scene = { x: 0, y: 0, scale: { x: 0.3 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, true);
  const site = at(1);
  const parts = [{ kind: "Beam", from: "NW", to: "NE" }, { kind: "Roof", from: "NW", to: "NE" }];
  const world = {
    tick: 40, people: [{}], shelters: [{ site, forks: [], parts, covered: true }],
    footpaths: [worn(at(2), at(3)), worn(at(3), at(4), { sharedAt: null })],
    patches: [], timberRegrowHours: 12, fellings: [{ site: at(5), tick: 38 }, { site: at(6), tick: 4 }],
  };
  for (const wide of [false, true]) {
    sites.draw(world, 200, 100, wide);
    const seen = scene.layer.children.filter(s => s.visible);
    assert.ok(seen.some(s => Math.floor(s.x / 24) === 1), "the roof is visible");
    assert.ok(seen.some(s => Math.floor(s.x / 24) === 2), "the shared street is visible");
    for (const x of [1, 2, 3, 5]) assert.ok(sites.cleared.has(`${x},0`));
    for (const x of [4, 6]) assert.ok(!sites.cleared.has(`${x},0`));
  }
  sites.draw({ ...world, tick: 51, footpaths: [] }, 200, 100, false);
  assert.ok(!sites.cleared.has("2,0") && !sites.cleared.has("5,0"));
});

test("ruins return to woodland under the canopy while an occupied plot stays clear in both views", () => {
  const scene = { x: 0, y: 0, scale: { x: .3 }, addChild(layer) { this.layer = layer; return layer; } };
  const remains = { children: [], addChild(s) { this.children.push(s); return s; } };
  const sites = openSites(scene, true, remains);
  const active = { site: at(1), lastUsed: 39, decayHours: 5 };
  const ruin = { site: at(2), lastUsed: 20, decayHours: 5 };
  const empty = { site: at(3), forks: [], parts: [] };
  const world = {
    tick: 40, camps: [active, ruin, { ...ruin, site: at(4), well: {}, uses: 0 }],
    shelters: [empty, { ...empty, site: at(5) }],
    people: [{ goal: { code: "Died" } }, { goal: { code: "Rested" } }], patches: [],
  };
  sites.draw(world, 200, 100, false);
  assert.deepEqual([...sites.cleared].sort(), ["1,0", "4,0", "5,0"]);
  assert.deepEqual(remains.children.filter(s => s.visible).map(s => Math.floor(s.x / 24)).sort(), [2, 3]);
  const local = sites.cleared;
  sites.draw(world, 200, 100, true);
  assert.deepEqual(sites.cleared, local);
  assert.ok(remains.children.every(s => !s.visible));
});
