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
const { countryside } = await import("../src/observer/countryside.ts");
hooks.deregister();

// Sample one point at each pixel centre. Paths, clips and transforms follow
// the browser's rules, and a translucent wash tints what is already there.
class Canvas {
  width = 300;
  height = 150;
  pixels = new Map();
  getContext() {
    const canvas = this;
    const stack = [];
    let matrix = [1, 0, 0, 1, 0, 0];
    let clips = [];
    let path = [];
    const apply = ([a, b, c, d, e, f], x, y) => [a * x + c * y + e, b * x + d * y + f];
    const at = (x, y) => apply(matrix, x, y);
    function combine(a, b, c, d, e, f) {
      const [p, q, r, s] = matrix;
      matrix = [p * a + r * b, q * a + s * b, p * c + r * d, q * c + s * d, ...at(e, f)];
    }
    function inverse() {
      const [a, b, c, d, e, f] = matrix;
      const area = a * d - b * c;
      return [d / area, -b / area, -c / area, a / area, (c * f - d * e) / area, (b * e - a * f) / area];
    }
    const inside = (loops, x, y) => {
      let winding = 0;
      for (const { points } of loops) {
        for (let i = 0; i < points.length; i++) {
          const [ax, ay] = points[i];
          const [bx, by] = points[(i + 1) % points.length];
          if (ay <= y === by <= y) continue;
          if (ax + ((y - ay) / (by - ay)) * (bx - ax) > x) winding += by > ay ? 1 : -1;
        }
      }
      return winding !== 0;
    };
    const channels = (color) => {
      const hex = color.length < 6 ? color.replace(/[\da-f]/gi, "$&$&") : color;
      return [1, 3, 5, 7].map((i) => i < hex.length ? Number.parseInt(hex.slice(i, i + 2), 16) / 255 : 1);
    };
    function dab(x, y, color) {
      if (x < 0 || y < 0 || x >= canvas.width || y >= canvas.height) return;
      if (!clips.every((loops) => inside(loops, x + 0.5, y + 0.5))) return;
      const [r, g, b, alpha] = channels(color);
      const top = alpha * brush.globalAlpha;
      if (!top) return;
      const key = `${x},${y}`;
      const [u, v, w, below] = channels(canvas.pixels.get(key) ?? "#00000000");
      const total = top + below * (1 - top);
      const blend = (over, under) => (over * top + under * below * (1 - top)) / total;
      const mixed = [blend(r, u), blend(g, v), blend(b, w), total]
        .map((n) => Math.round(n * 255).toString(16).padStart(2, "0"));
      canvas.pixels.set(key, `#${mixed.slice(0, total > 0.998 ? 3 : 4).join("")}`);
    }
    // Visit the pixel centres between the path's edges, padded for a stroke.
    function scan(points, pad, hit, color) {
      const xs = points.map(([x]) => x);
      const ys = points.map(([, y]) => y);
      const right = Math.min(canvas.width - 1, Math.max(...xs) + pad);
      const bottom = Math.min(canvas.height - 1, Math.max(...ys) + pad);
      for (let y = Math.max(0, Math.floor(Math.min(...ys) - pad)); y <= bottom; y++)
        for (let x = Math.max(0, Math.floor(Math.min(...xs) - pad)); x <= right; x++)
          if (hit(x + 0.5, y + 0.5)) dab(x, y, color(x + 0.5, y + 0.5));
    }
    const outline = () => path.flatMap(({ points }) => points);
    function curve(to, steps = 16) {
      for (let i = 1; i <= steps; i++) brush.lineTo(...to(i / steps));
    }
    const pen = () => path.at(-1)?.last;
    const brush = {
      canvas,
      fillStyle: "#000000",
      strokeStyle: "#000000",
      lineWidth: 1,
      globalAlpha: 1,
      save() {
        const { fillStyle, strokeStyle, lineWidth, globalAlpha } = brush;
        stack.push({ matrix, clips, style: { fillStyle, strokeStyle, lineWidth, globalAlpha } });
      },
      restore() {
        const saved = stack.pop();
        if (!saved) return;
        ({ matrix, clips } = saved);
        Object.assign(brush, saved.style);
      },
      translate(x, y) { combine(1, 0, 0, 1, x, y); },
      scale(x, y) { combine(x, 0, 0, y, 0, 0); },
      rotate(angle) {
        // Quarter turns must land exactly on the pixel grid.
        const [cos, sin] = [Math.cos(angle), Math.sin(angle)].map((n) => Math.round(n * 1e12) / 1e12);
        combine(cos, sin, -sin, cos, 0, 0);
      },
      beginPath() { path = []; },
      moveTo(x, y) { path.push({ points: [at(x, y)], last: [x, y] }); },
      lineTo(x, y) {
        if (!path.length) return brush.moveTo(x, y);
        let loop = path.at(-1);
        if (loop.closed) path.push(loop = { points: [loop.points[0]] });
        loop.points.push(at(x, y));
        loop.last = [x, y];
      },
      closePath() { if (path.length) path.at(-1).closed = true; },
      quadraticCurveTo(cx, cy, x, y) {
        const [ax, ay] = pen() ?? [cx, cy];
        curve((t) => [ax, ay].map((a, i) => (1 - t) ** 2 * a + 2 * t * (1 - t) * [cx, cy][i] + t * t * [x, y][i]));
      },
      ellipse(x, y, rx, ry, tilt, start, end, reverse = false) {
        let sweep = end - start;
        const turn = 2 * Math.PI;
        if (Math.abs(sweep) >= turn) sweep = reverse ? -turn : turn;
        else if (reverse && sweep > 0) sweep -= turn;
        else if (!reverse && sweep < 0) sweep += turn;
        const point = (t) => {
          const u = rx * Math.cos(start + t * sweep);
          const v = ry * Math.sin(start + t * sweep);
          return [x + u * Math.cos(tilt) - v * Math.sin(tilt), y + u * Math.sin(tilt) + v * Math.cos(tilt)];
        };
        brush.lineTo(...point(0));
        curve(point, 32);
      },
      fill() { if (path.length) scan(outline(), 0, (x, y) => inside(path, x, y), () => brush.fillStyle); },
      stroke() {
        if (!path.length) return;
        // Measure in the pen's own space, where the nib is round.
        const back = inverse();
        const loops = path.map(({ points, closed }) =>
          (closed ? [...points, points[0]] : points).map((p) => apply(back, ...p)));
        const pad = brush.lineWidth * Math.max(...matrix.slice(0, 4).map(Math.abs));
        scan(outline(), pad, (px, py) => {
          const [x, y] = apply(back, px, py);
          return loops.some((points) => points.slice(1).some(([bx, by], i) => {
            const [ax, ay] = points[i];
            const dx = bx - ax, dy = by - ay;
            const t = Math.max(0, Math.min(1, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy || 1)));
            return Math.hypot(x - ax - t * dx, y - ay - t * dy) <= brush.lineWidth / 2;
          }));
        }, () => brush.strokeStyle);
      },
      clip() { clips = [...clips, path.map((loop) => ({ ...loop, points: [...loop.points] }))]; },
      fillRect(x, y, w, h) {
        const points = [at(x, y), at(x + w, y), at(x + w, y + h), at(x, y + h)];
        scan(points, 0, (px, py) => inside([{ points }], px, py), () => brush.fillStyle);
      },
      drawImage(image, x, y, w = image.width, h = image.height) {
        const points = [at(x, y), at(x + w, y), at(x + w, y + h), at(x, y + h)];
        const back = inverse();
        scan(points, 0, (px, py) => inside([{ points }], px, py), (px, py) => {
          const [u, v] = apply(back, px, py);
          const column = Math.floor(((u - x) / w) * image.width);
          const row = Math.floor(((v - y) / h) * image.height);
          return image.pixels.get(`${column},${row}`) ?? "#00000000";
        });
      },
    };
    return brush;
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

test("a roof, fruit, crops, goat, well, mill and bin share one plot without covering one another", () => {
  const scene = { x: 0, y: 0, scale: { x: 2 }, layers: [], addChild(layer) { this.layers.push(layer); return layer; } };
  const sites = openSites(scene, false);
  const outdoors = countryside(scene);
  const camp = { site: plot.site, uses: 2, lastUsed: 10, decayHours: 48, shelter: covered,
    field: { portions: 2 }, well: { dugAt: 1 }, herd: { count: 2 }, handMill: {}, granary: { stock: [] } };
  const world = { tick: 12, patches: [orchard], camps: [camp],
    people: [{ at: plot.site, goal: { code: "Died" }, mount: {} }] };
  const before = structuredClone(world);
  sites.draw(world, 120, 120, false);
  outdoors.update(world, 0);
  outdoors.position(false, x => x);
  const [, roof, well, mill, bin] = scene.layers[0].children;
  const fruit = sites.fruit.get(orchard.id);
  const yard = scene.layers[1].children[1].children.filter(s => s.visible);
  assert.equal(yard.length, 2, "the dead rider's mount does not follow the selection");
  const boxes = [roof, fruit, well, mill, bin, ...yard].map(footprint);
  assert.ok(boxes[1].right <= boxes[0].left);
  assert.ok(boxes[1].top <= fruit.y - 12 && fruit.y - 12 <= boxes[1].bottom);
  assert.ok(boxes.at(-1).left > 12, "the goat leaves room at the doorway");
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

test("a well keeps its scale on bare ground, under fruit and in the busiest yard", () => {
  const scene = { x: 0, y: 0, scale: { x: 1 }, addChild(layer) { this.layer = layer; return layer; } };
  const sites = openSites(scene, false);
  const well = { dugAt: 1 };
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
  assert.ok(reference.width >= 12, "the well needs at least half a plot at town scale");
  assert.deepEqual(wells.map(s => s.width), Array(4).fill(reference.width));
  assert.deepEqual(wells.map(s => s.height), Array(4).fill(reference.height));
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
