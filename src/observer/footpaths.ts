import { tile } from "./art";
import { circumference, longitude } from "./frontier";
import { illustration } from "./illustration";
import { type Cell, campStatus, type Footpath, type World } from "./model";
import { along, box, ellipse, fade, openPen, type Point, rounded } from "./pen";
import { plotKey } from "./plot-art";
import { direction, kerbs } from "./public-works";
import { grain } from "./vegetation";

// Sides run clockwise from the east, one bit each, like the main road.
export type Crossing = { site: Cell; worn: number; paved: number };

// One entry per plot, however many stretches meet there. A track stays off the
// map until enough people share it to wear a path.
export function footpathCrossings(world: World, contains: (site: Cell) => boolean) {
  const crossings = new Map<string, Crossing>();
  for (const { from, to, sharedAt, pavedAt } of world.footpaths ?? []) {
    if (sharedAt == null) continue;
    for (const [site, next] of [
      [from, to],
      [to, from],
    ]) {
      if (!contains(site)) continue;
      const key = plotKey(site);
      const at = crossings.get(key) ?? { site, worn: 0, paved: 0 };
      at[pavedAt == null ? "worn" : "paved"] |= 1 << direction(site, next);
      crossings.set(key, at);
    }
  }
  if (!crossings.size) return crossings;
  // A delivery lane stops short of both plot centres, and a bridge at the bank.
  // Bring a path that is already there up to the stones or the planks.
  function meet(site: Cell, next: Cell) {
    const at = crossings.get(plotKey(site));
    if (at) at[at.paved ? "paved" : "worn"] |= 1 << direction(site, next);
  }
  for (const camp of world.camps ?? []) {
    const span = camp.roadworks?.bridge;
    if (span) {
      meet(camp.site, span.deck);
      meet(span.landing, span.deck);
    }
    if (camp.street?.pavedAt == null || campStatus(camp, world.tick, false) === "ruins") continue;
    meet(camp.site, camp.street.approach);
    meet(camp.street.approach, camp.site);
  }
  return crossings;
}

// A few drawings of each junction keep a long trail from looking stamped.
export const trailStyle = ({ x, y }: Cell) => Math.floor(grain(101, x, y) * 3);

const half = tile / 2;
// Half the width of a paved street, from its centre line to the kerb.
const stones = 3.9;
const arms: Point[] = [
  [1, 0],
  [0, 1],
  [-1, 0],
  [0, -1],
];
const sidesOf = (mask: number) => [0, 1, 2, 3].filter((side) => mask & (1 << side));
// A point `u` out from the centre along an arm and `v` to its right.
const beside = ([x, y]: Point, u: number, v: number): Point => [x * u - y * v, y * u + x * v];

// Feet round off every corner. Overrun the edge so that both plots cut the
// trail square and meet at the same width.
function tread(g: CanvasRenderingContext2D, mask: number, sway: number) {
  const sides = sidesOf(mask);
  const reach = half + 2;
  g.beginPath();
  if (sides.length === 1) {
    const [x, y] = arms[sides[0]];
    g.moveTo(x * reach, y * reach);
    g.lineTo(0, 0);
  }
  sides.forEach((side, i) => {
    const [ax, ay] = arms[side];
    for (const other of sides.slice(i + 1)) {
      const [bx, by] = arms[other];
      const drift = other - side === 2 ? sway : 0;
      g.moveTo(ax * reach, ay * reach);
      g.lineTo(ax * 7, ay * 7);
      g.quadraticCurveTo(-ay * drift, ax * drift, bx * 7, by * 7);
      g.lineTo(bx * reach, by * reach);
    }
  });
}

// Bare earth with ragged edges, and never a kerb: nobody planned this one.
function trail(g: CanvasRenderingContext2D, mask: number, style: number) {
  const p = openPen(g, 300 + mask * 3 + style, 0.25);
  const sway = [0, 2.6, -2.6][style];
  const scuffs = sidesOf(mask).flatMap((side) => {
    const arm = arms[side];
    return [-1, 1].flatMap((edge) =>
      Array.from({ length: 3 }, (_, i) => {
        const [u, v] = beside(arm, 2 + i * 3.6 + p.between(-1, 1), edge * p.between(1.3, 1.8));
        return { u, v, rx: p.between(1.7, 3), ry: p.between(0.6, 0.95), upright: !arm[0] };
      }),
    );
  });
  function layer(width: number, color: string, spread?: number) {
    tread(g, mask, sway);
    g.lineWidth = width;
    g.strokeStyle = color;
    g.stroke();
    if (spread === undefined) return;
    for (const { u, v, rx, ry, upright } of scuffs)
      p.wash(ellipse(u, v, (upright ? ry : rx) + spread, (upright ? rx : ry) + spread), color);
  }
  layer(11.5, "#f6e6b02e");
  layer(9.4, "#f4dfaa40");
  layer(7.4, "#f1d79f60");
  layer(4.7, "#bd8b5a", 0.34);
  layer(4, "#e3b985", 0);
  layer(1.9, "#f2d3a3");
  for (const side of sidesOf(mask)) {
    const arm = arms[side];
    // One stride, left foot then right.
    const start = p.between(3.5, 7.5);
    for (const foot of [-1, 1]) {
      const [u, v] = beside(arm, start + foot * 0.95, foot * 0.75);
      p.wash(ellipse(u, v, arm[0] ? 0.68 : 0.36, arm[0] ? 0.36 : 0.68, 0, 10), "#93633f9c");
    }
    for (const edge of [-1, 1]) {
      const [u, v] = beside(arm, p.between(4, 11), edge * p.between(3.4, 4.8));
      if (p.chance(0.3)) p.shape(ellipse(u, v, 0.62, 0.42), "#fdf0d2", 0.16);
      else if (p.chance(0.7))
        for (const lean of [-0.7, 0, 0.7])
          p.tick([u + lean * 0.5, v], [u + lean, v - 1.6 + Math.abs(lean)], 0.34, "#6d7440c8");
    }
  }
}

// Fieldstones laid on the old trail, each fitted to the last. Narrower and
// rougher than the hall's main road, and warmer than a delivery lane.
function fieldstone(g: CanvasRenderingContext2D, mask: number) {
  const p = openPen(g, 400 + mask, 0.25);
  const edges = kerbs(mask, stones);
  const bed = edges.flat();
  const span = tile / 9;
  // Neighbors share a corner. Hold those on the rim still to meet the next plot.
  const corners = Array.from({ length: 100 }, (_, i): Point => {
    const [col, row] = [i % 10, Math.floor(i / 10)];
    const slip = (n: number) => (n % 9 ? p.between(-0.5, 0.5) : 0);
    return [col * span - half + slip(col), row * span - half + slip(row)];
  });
  p.wash(bed, "#b58c62");
  p.within(bed, () => {
    for (let row = 0; row < 9; row++)
      for (let col = 0; col < 9; col++) {
        if (Math.min(Math.abs(row - 4), Math.abs(col - 4)) > 2) continue;
        const i = row * 10 + col;
        const stone = [corners[i], corners[i + 1], corners[i + 11], corners[i + 10]];
        const middle = along(along(stone[0], stone[2], 0.5), along(stone[1], stone[3], 0.5), 0.5);
        p.shape(
          rounded(
            stone.map((corner) => along(corner, middle, 0.14)),
            3,
          ),
          p.vary(p.pick(["#f0d9ae", "#e6c89a", "#f6e6c4", "#dec097"]), 0.14),
          0.2,
          { color: fade("#6b4637", 0.75) },
        );
      }
  });
  for (const edge of edges) {
    p.line(edge, 0.95, { color: "#fbedcb", taper: 0 });
    p.line(edge, 0.42, { taper: 0 });
  }
}

export function footpathTile({ worn, paved }: Omit<Crossing, "site">, style: number) {
  const g = illustration(tile, tile, 4);
  g.translate(half, half);
  if (worn) trail(g, worn, style);
  if (paved) fieldstone(g, paved);
  return g.canvas;
}

// At a distance, keep the surveyed arms and replace individual stones
// and footprints with a dark verge and a single light stroke.
export function regionalPath({ worn, paved }: Crossing, pixels: number) {
  const g = illustration(tile, tile, 1);
  g.translate(half, half);
  for (const mask of [worn, paved]) {
    if (!mask) continue;
    const stone = mask === paved;
    const width = Math.min(8, ((stone ? 2 : 1.4) * tile) / pixels);
    tread(g, mask, 0);
    g.lineWidth = width + Math.min(4, tile / pixels);
    g.strokeStyle = stone ? "#5b4335" : "#7a5338b3";
    g.stroke();
    g.lineWidth = width;
    g.strokeStyle = stone ? "#f6e6c4" : "#c99a68";
    g.stroke();
  }
  return g.canvas;
}

// Where a path meets the main road, drop the kerb for the crew's stones.
// Bare feet only leave a fan of dust across it.
export function roadMouths({ worn, paved }: Omit<Crossing, "site">) {
  const g = illustration(tile, tile, 4);
  const p = openPen(g, 500 + worn * 16 + paved, 0.25);
  g.translate(half, half);
  for (const side of sidesOf(worn | paved)) {
    g.save();
    g.rotate((side * Math.PI) / 2);
    if (paved & (1 << side)) {
      p.wash(box(4.7, -3.5, 1.9, 7), "#b58c62");
      for (const y of [-3.4, -1.1, 1.2])
        p.shape(box(4.6, y, 1.9, 2.1), p.vary("#f0d9ae", 0.14), 0.2, {
          color: fade("#6b4637", 0.75),
        });
    } else {
      p.wash(ellipse(5.7, 0, 1.7, 2.5), "#e3b985d0");
      p.wash(ellipse(4.4, 0.3, 1.9, 1.5), "#e3b98570");
    }
    g.restore();
  }
  return g.canvas;
}

// How far a point lies from the middle of a step, along it and across it.
// Measure from the first end, so a step over the date line stays short.
function offset(world: World, from: Cell, to: Cell, x: number, y: number) {
  const step = longitude(to.x - from.x, circumference / tile);
  const middle = (from.x + (step + 1) / 2) * tile - x;
  const dx = Math.abs(world.wraps ? longitude(middle) : middle);
  const dy = Math.abs(((from.y + to.y + 1) / 2) * tile - y);
  return step ? { along: dx, across: dy } : { along: dy, across: dx };
}

function distanceTo(world: World, from: Cell, to: Cell, x: number, y: number) {
  const { along, across } = offset(world, from, to, x, y);
  return Math.hypot(Math.max(0, along - half), across);
}

// The nearest charted stretch to a point on the map, within `reach` map units.
// Paving lies over the trails it meets, so a point on the stones means those.
export function footpathAt(world: World, x: number, y: number, reach: number) {
  let nearest: Footpath | undefined;
  let closest = reach;
  for (const path of world.footpaths ?? []) {
    if (path.sharedAt == null) continue;
    const distance = distanceTo(world, path.from, path.to, x, y);
    if (distance >= reach) continue;
    const rank = path.pavedAt != null && distance < stones ? distance - stones : distance;
    if (rank >= closest) continue;
    nearest = path;
    closest = rank;
  }
  return nearest;
}

// The town plan draws the main road and the delivery lanes over every path.
// Leave a point on either of those to the camp that laid it.
export function planStreetAt(world: World, x: number, y: number, reach: number) {
  for (const camp of world.camps ?? []) {
    if (campStatus(camp, world.tick, false) === "ruins") continue;
    const { street, mainRoad } = camp;
    if (street?.pavedAt != null) {
      // The lane stops a little short of the plot centre at each end.
      const { along, across } = offset(world, camp.site, street.approach, x, y);
      if (along <= 8 && across <= 4.2) return;
    }
    if (mainRoad?.openedAt == null) continue;
    const { course } = mainRoad;
    if (course.slice(1).some((to, i) => distanceTo(world, course[i], to, x, y) < 5.6)) return;
  }
  return footpathAt(world, x, y, reach);
}

export function footpathLabel(world: World, path: Footpath) {
  const { trips, firstWalkerId, sharedAt, pavedAt, builderId, helperId } = path;
  const name = (id: number) => world.people[id].name;
  const wear = `${trips} walks, ${name(firstWalkerId)} first`;
  if (pavedAt == null) return `Worn path · ${wear} · Shared since H${sharedAt}`;
  const crew = [builderId, helperId].filter((id) => id != null).map(name);
  return `Paved street · H${pavedAt}${crew.length ? ` by ${crew.join(" and ")}` : ""} · Over a path worn by ${wear}`;
}
