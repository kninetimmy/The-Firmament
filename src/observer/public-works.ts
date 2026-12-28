import { tile } from "./art";
import { house } from "./building-art";
import { circumference, longitude } from "./frontier";
import { illustration } from "./illustration";
import type { Camp, Cell } from "./model";
import {
  along,
  box,
  dusk,
  ellipse,
  fade,
  ink,
  lit,
  openPen,
  type Pen,
  type Point,
  scallop,
  strip,
} from "./pen";

const paving = ["#fbf0d8", "#f2e1be", "#f6e8c9", "#ecdcc0"];
const oak = "#b67a4a";

// The same well everywhere: a pale stone ring, a blue pool and a teal roof.
// It is read from across the room, so the marks are broad and few.
export function well() {
  const g = illustration(tile, tile, 5);
  const p = openPen(g, 4243, 0.25);
  const [x, y, rx, ry, deep] = [11.6, 13.6, 9, 5.3, 3.6];
  p.wash(ellipse(x + 2.6, y + deep + 1.4, rx + 0.6, ry - 0.4, 0, 24), fade(dusk, 0.36));

  const front = Array.from({ length: 17 }, (_, i) => (i / 16) * Math.PI);
  const rim = (angle: number, drop: number): Point => [
    x + Math.cos(angle) * rx,
    y + drop + Math.sin(angle) * ry,
  ];
  const drum = [...front.map((a) => rim(a, deep)), ...[...front].reverse().map((a) => rim(a, 0))];
  p.shape(drum, "#dccdb0", 0.7);
  p.within(drum, () => {
    p.wash(box(x + 2.5, y - 2, 8, 14), fade(dusk, 0.28));
    p.line(
      front.map((a) => rim(a, deep * 0.52)),
      0.34,
      { color: fade(ink, 0.65) },
    );
    for (let row = 0; row < 2; row++)
      for (let i = 0; i < 7; i++) {
        const a = ((i + 0.5 * row + 0.3) / 7) * Math.PI;
        p.tick(rim(a, deep * 0.5 * row), rim(a, deep * 0.5 * (row + 1)), 0.34, fade(ink, 0.6));
      }
  });
  p.shape(ellipse(x, y, rx + 0.4, ry + 0.4, 0, 28), "#fff4dc", 0.75);
  for (let i = 0; i < 12; i++) {
    const a = (i / 12) * 2 * Math.PI + 0.2;
    const cut = (r: number): Point => [x + Math.cos(a) * rx * r, y + Math.sin(a) * ry * r];
    p.tick(cut(1.02), cut(0.72), 0.34, fade(ink, 0.6));
  }
  const pool = ellipse(x, y, 6.4, 3.5, 0, 24);
  p.shape(pool, "#1d86b4", 0.6);
  p.within(pool, () => {
    p.wash(ellipse(x - 0.4, y - 2.6, 6.4, 2), fade("#14406f", 0.7));
    p.wash(ellipse(x + 0.8, y + 1.7, 4.8, 1.6), "#4ccbd6");
    p.tick([x - 3.2, y + 0.9], [x + 1.6, y + 1.1], 0.7, "#effff6");
    p.tick([x + 1, y + 2.2], [x + 3.6, y + 2], 0.5, "#effff6");
  });

  for (const side of [-1, 1]) {
    p.shape(box(x + side * 8 - 0.85, 4, 1.7, 10.4), oak, 0.5);
    p.wash(box(x + side * 8 - 0.5, 4.4, 0.5, 9.4), "#e3b07a");
  }
  p.shape(box(x - 8.4, 6.3, 16.8, 1.5), "#d59a60", 0.45);
  for (const u of [-0.9, 0, 0.9]) p.tick([x + u, 6.2], [x + u + 0.3, 7.9], 0.4, "#f8e6c0");
  // The pail stands on the lip, clear of the water.
  p.shape(
    [
      [x + 4.4, y + 1.1],
      [x + 8, y + 1.1],
      [x + 7.5, y + 4.1],
      [x + 4.9, y + 4.1],
    ],
    "#cf8a4c",
    0.45,
  );
  p.shape(ellipse(x + 6.2, y + 1.1, 1.8, 0.7), "#7fdbe0", 0.35);

  const roof: Point[] = [
    [x - 11.2, 5.6],
    [x + 11.2, 5.6],
    [x + 9, 1.6],
    [x - 9, 1.6],
  ];
  p.shape(roof, "#25ab9f", 0.7);
  p.within(roof, () => {
    for (let row = 0; row < 3; row++)
      for (let i = -8; i < 8; i++) {
        const left = x + (i + (row % 2) / 2) * 1.6;
        if (p.chance(0.45))
          p.wash(box(left, 1.6 + row * 1.35, 1.6, 1.35), fade(p.vary("#33bdae", 0.35), 0.8));
        p.tick([left, 1.6 + row * 1.35], [left, 2.95 + row * 1.35], 0.24, fade(ink, 0.5));
      }
    for (const h of [2.95, 4.3]) p.tick([x - 11, h], [x + 11, h], 0.3, fade(ink, 0.6));
  });
  p.shape(
    [
      [x - 9.9, 0.5],
      [x + 9.9, 0.5],
      [x + 9.2, 1.9],
      [x - 9.2, 1.9],
    ],
    "#b5f0dc",
    0.5,
  );
  return g.canvas;
}

export function masonryStage({ windbreak }: Camp) {
  if (!windbreak?.footing) return;
  if (!windbreak.wall) return "footing";
  return windbreak.fitted ? "glazed" : "brick";
}

// The pane closes the gap under the west eave. The footing and brickwork can
// survive the fall of the covering, even when the pane shatters.
export function windbreak(stage: NonNullable<ReturnType<typeof masonryStage>>) {
  const g = illustration(tile, tile, 5);
  const p = openPen(g, 61, 0.2);
  p.wash(box(1.2, 21.4, 8.6, 2), fade(dusk, 0.3));
  if (stage !== "footing") {
    const wall = box(0.7, 12.4, 7.8, 8.6);
    p.shape(wall, "#d9694a", 0.42);
    p.within(wall, () => {
      for (let row = 0; row < 8; row++)
        for (let x = -1 + (row % 2); x < 9; x += 2) {
          p.wash(box(x, 12.4 + row * 1.1, 2, 1.1), p.vary("#dc6f4e", 0.35));
          p.tick([x, 13.5 + row * 1.1], [x + 2, 13.5 + row * 1.1], 0.16, "#ffdcae");
          p.tick([x, 12.4 + row * 1.1], [x, 13.5 + row * 1.1], 0.16, "#ffdcae");
        }
    });
    p.line(wall, 0.42, { closed: true });
    p.shape(box(0.3, 11.6, 8.6, 1.1), "#f8e8c8", 0.34);
  }
  if (stage === "glazed") {
    p.shape(box(1.5, 13.4, 6.2, 5), "#b67a4a", 0.36);
    for (const x of [2, 4.85]) {
      p.shape(box(x, 13.9, 2.35, 4), "#5fc4cf", 0.24);
      p.wash(
        [
          [x + 0.2, 14.1],
          [x + 1.7, 14.1],
          [x + 0.2, 16.4],
        ],
        "#e2fbf2",
      );
    }
    p.shape(box(1.1, 18.4, 7, 0.9), "#f8e8c8", 0.26);
  }
  for (const [x, w] of [
    [0.4, 3],
    [3.4, 2.4],
    [5.8, 3],
  ])
    p.shape(box(x, 20.4, w, 2.4), p.vary("#e9dcc2", 0.14), 0.34);
  return g.canvas;
}

function pebbles(p: Pen, x: number, y: number, w: number, h: number, count: number) {
  for (let i = 0; i < count; i++) {
    const at: Point = [p.between(x, x + w), p.between(y, y + h)];
    if (i % 3) p.dot(...at, p.between(0.1, 0.2), fade("#80593c", 0.6));
    else p.shape(ellipse(...at, p.between(0.35, 0.6), 0.32), "#fdf4de", 0.13);
  }
}

// Only the approach at the roof has been graded. Leave the rest of the
// route as bare ground until somebody has actually worked there.
export function gradedApproach() {
  const g = illustration(tile, tile, 4);
  const p = openPen(g, 17, 0.25);
  p.wash(box(0, 16.6, tile, 6.8), "#f4ddab");
  p.wash(box(0, 17.8, tile, 1.6), "#fbebc6");
  p.wash(box(0, 21.6, tile, 1.8), "#e3c48e");
  for (const y of [18.3, 21])
    p.line(
      [
        [0.4, y],
        [23.6, y],
      ],
      0.3,
      { color: fade("#98694a", 0.55), gap: 0.4, wobble: 0.5 },
    );
  pebbles(p, 1, 17.2, 22, 5.4, 16);
  for (const y of [16.6, 23.4])
    p.line(
      [
        [0, y],
        [tile, y],
      ],
      0.4,
      { taper: 0 },
    );
  return g.canvas;
}

export function direction(from: Cell, to: Cell) {
  const dx = longitude(to.x - from.x, circumference / tile);
  if (dx !== 0) return dx > 0 ? 0 : 2;
  return to.y > from.y ? 1 : 3;
}

export function spanMask(bank: Cell, deck: Cell, landing: Cell) {
  return (1 << direction(deck, bank)) | (1 << direction(deck, landing));
}

// Include only the arms the workers actually joined, including at a bend or the date line.
export function streetMask(course: Cell[], i: number) {
  const back = i > 0 ? 1 << direction(course[i], course[i - 1]) : 0;
  const ahead = i + 1 < course.length ? 1 << direction(course[i], course[i + 1]) : 0;
  return back | ahead;
}

function turn([x, y]: Point, quarter: number): Point {
  if (quarter % 4 === 1) return [-y, x];
  if (quarter % 4 === 2) return [-x, -y];
  return quarter % 4 === 3 ? [y, -x] : [x, y];
}

// Kerbs run clockwise from each open arm to the next around the plot centre.
// They meet the next tile at the same height, however the road bends between.
export function kerbs(mask: number, half: number) {
  const reach = tile / 2;
  const arc = (x: number, y: number, r: number, from: number, sweep: number) =>
    Array.from({ length: 7 }, (_, i): Point => {
      const angle = ((from + (sweep * i) / 6) * Math.PI) / 180;
      return [x + r * Math.cos(angle), y + r * Math.sin(angle)];
    });
  const arms = [0, 1, 2, 3].filter((side) => mask & (1 << side));
  if (!arms.length) return [arc(0, 0, half, 0, 360)];
  return arms.map((arm, i) => {
    const gap = (arms[(i + 1) % arms.length] - arm + 4) % 4 || 4;
    const start: Point = [reach, half];
    const end = turn([reach, -half], gap);
    const tight = reach - half;
    const bend = [
      arc(reach, reach, tight, 270, -90),
      [],
      arc(0, 0, half, 90, 90),
      arc(0, 0, half, 90, 180),
    ][gap - 1];
    return [start, ...bend, end].map((point) => turn(point, arm));
  });
}

export function mainStreet(mask: number) {
  const g = illustration(tile, tile, 4);
  const p = openPen(g, 90 + mask, 0.25);
  g.translate(tile / 2, tile / 2);
  const half = 5.6;
  const edges = kerbs(mask, half);
  const road = edges.flat();
  p.wash(road, "#efd6a0");
  p.within(road, () => {
    const slab = (x: number, y: number, w: number, h: number) => {
      if (p.chance(0.12)) return pebbles(p, x + 0.4, y + 0.4, w - 0.8, h - 0.8, 3);
      const nudge = () => p.between(0.12, 0.42);
      p.shape(
        [
          [x + nudge(), y + nudge()],
          [x + w - nudge(), y + nudge()],
          [x + w - nudge(), y + h - nudge()],
          [x + nudge(), y + h - nudge()],
        ],
        p.vary(p.pick(paving), 0.1),
        0.2,
        { color: fade("#7d583f", 0.7) },
      );
    };
    // Courses follow the traffic; each arm ends on a joint at the plot edge.
    const upright = !(mask & 5);
    const lay = (x: number, y: number, w: number, h: number) =>
      upright ? slab(y, x, h, w) : slab(x, y, w, h);
    const course = half / 2;
    for (let row = 0; row < 4; row++)
      for (let i = 0; i < 4; i++)
        lay(-half - 1.4 + (row % 2) * 1.4 + i * 3.3, -half + row * course, 3.3, course);
    for (let side = 0; side < 4; side++) {
      if (!(mask & (1 << side))) continue;
      const step = (tile / 2 - half) / 2;
      for (let row = 0; row < 4; row++)
        for (const u of [half, half + step]) {
          const v = -half + row * course;
          if (side === 0) slab(u, v, step, course);
          if (side === 1) slab(v, u, course, step);
          if (side === 2) slab(-u - step, v, step, course);
          if (side === 3) slab(v, -u - step, course, step);
        }
    }
  });
  for (const edge of edges) {
    p.line(edge, 0.95, { color: "#fff6de", taper: 0 });
    p.line(edge, 0.46, { taper: 0 });
  }
  return g.canvas;
}

// Peacock slate, a red belfry and a flag stand out above any home.
export function townHall() {
  const g = illustration(26, 28, 5);
  const p = openPen(g, 12, 0.2);
  const form = { width: 21.4, depth: 10, eaves: 7.6, rise: 4.4, turn: 0.6 };
  const finish = {
    covering: "slate",
    roof: "#1f95a3",
    wall: "#fbf0da",
    structure: "stone",
    trim: "#8d4590",
  } as const;
  house(p, [13, 24.8], form, finish, 5, ([x, y]) => {
    p.line(
      [
        [x, y - 3],
        [x, 0.6],
      ],
      0.4,
    );
    p.shape(
      [
        [x, 0.7],
        [x + 4.4, 1.3],
        [x + 3.2, 2.1],
        [x + 4.4, 3],
        [x, 3.1],
      ],
      "#f4bb3c",
      0.32,
    );
    p.shape(box(x - 2.2, y - 1.6, 4.4, 3.4), "#fff1d2", 0.4);
    p.shape(box(x - 1.3, y - 1.1, 2.6, 2.5), "#473346", 0.26);
    p.shape(
      [
        [x - 0.9, y + 0.9],
        [x - 0.55, y - 0.6],
        [x + 0.55, y - 0.6],
        [x + 0.9, y + 0.9],
      ],
      "#ffc84a",
      0.24,
    );
    const cap: Point[] = [
      [x - 3, y - 1.4],
      [x + 3, y - 1.4],
      [x, y - 4.9],
    ];
    p.shape(cap, "#d8433f", 0.4);
    p.wash([cap[2], cap[1], [x + 0.5, y - 1.5]], fade(dusk, 0.32));
  });
  return g.canvas;
}

// A quern small enough to share: grain in the eye, flour on the lower stone.
export function handMill() {
  const g = illustration(13, 14, 5);
  const p = openPen(g, 23, 0.2);
  p.wash(ellipse(7, 12, 5.7, 1.5), fade(dusk, 0.34));
  function stone(y: number, rx: number, ry: number, height: number, top: string) {
    const curve = Array.from({ length: 11 }, (_, i): Point => {
      const angle = (i / 10) * Math.PI;
      return [6 + Math.cos(angle) * rx, y + Math.sin(angle) * ry];
    });
    const skirt = [...curve].reverse().map(([a, b]): Point => [a, b + height]);
    p.shape([...curve, ...skirt], lit(top, 0.86), 0.38);
    for (const i of [2, 4, 6, 8]) p.tick(curve[i], skirt[10 - i], 0.18, fade(ink, 0.45));
    p.shape(ellipse(6, y, rx, ry, 0, 22), top, 0.38);
  }
  stone(8.8, 5.4, 2.3, 2, "#e6d9bf");
  p.wash(ellipse(5.2, 9.9, 4, 1), "#fffaf0");
  stone(6.4, 4.3, 1.8, 1.9, "#f1e6cf");
  p.shape(ellipse(5.4, 6.4, 1.3, 0.6), "#f2b83f", 0.26);
  p.shape(strip([8.9, 6.4], [9.8, 1.6], 1), oak, 0.32);
  p.shape(ellipse(9.8, 1.5, 0.9, 0.75), "#e6b57c", 0.3);
  return g.canvas;
}

// Keep a small set of reusable textures, independent of dates and traffic.
export function laneStyle(site: Cell, lane: NonNullable<Camp["street"]>) {
  const drain = lane.drainedAt == null ? "none" : lane.siltAt == null ? "clear" : "silt";
  return {
    turns: direction(site, lane.approach),
    drain,
    muddy: lane.runoffAt != null,
    gate: lane.gateAt != null,
  };
}

export function pavedLane({ turns, drain, muddy, gate }: ReturnType<typeof laneStyle>) {
  const g = illustration(tile * 2, tile * 2, 4);
  const p = openPen(g, 40 + turns, 0.25);
  g.translate(tile, tile);
  g.rotate((turns * Math.PI) / 2);
  p.wash(box(4.8, -4.2, 16.4, 8.4), "#d9c6a2");
  for (let row = 0; row < 3; row++)
    for (let i = 0; i < 5; i++) {
      const left = 5 + i * 3.4 - (row % 2) * 1.7;
      const x = Math.max(5, left);
      const w = Math.min(21, left + 3.3) - x;
      if (w > 0.6)
        p.shape(
          box(x, -4 + row * 2.7, w, 2.55),
          p.vary(p.pick(["#f7eedb", "#e9dfcc", "#f2e4c8"]), 0.12),
          0.22,
        );
    }
  p.line(box(4.8, -4.2, 16.4, 8.4), 0.42, { closed: true });
  if (drain !== "none") {
    const silt = drain === "silt";
    p.shape(box(4.8, 4.2, 16.4, 3.2), "#e9dfcc", 0.4);
    p.shape(box(5.2, 4.9, 15.6, 1.8), silt ? "#b87949" : "#2f9fc0", 0.24);
    for (const x of [6.4, 11, 16.2])
      p.tick([x, 5.6], [x + 3, 5.7], 0.46, silt ? "#e6b478" : "#d8fbf2");
    if (silt) pebbles(p, 5.6, 5.1, 14.6, 1.3, 9);
  }
  if (muddy) {
    p.shape(scallop(11.4, -0.4, 4.6, 2.3, 7, 0.5), "#9a6240", 0.34);
    p.shape(scallop(16.8, 1.6, 2.4, 1.2, 6, 0.4), "#9a6240", 0.3);
    p.wash(ellipse(11, -0.6, 2.9, 1.1), "#8fc0bd");
    p.tick([9.4, -0.9], [12, -0.8], 0.36, "#eefaf0");
  }
  if (gate)
    for (const y of [-6, 6]) {
      p.shape(box(10.4, y - 1.7, 3.4, 3.4), oak, 0.42);
      p.shape(box(11.1, y - 1, 2, 2), "#3cb8ad", 0.3);
      // Each leaf stands open against its own post.
      p.shape(box(13.8, y - 0.5, 4.8, 1), "#d9a067", 0.32);
    }
  return g.canvas;
}

export function bridgeDeck(mask: number) {
  const g = illustration(tile, tile, 4);
  const p = openPen(g, 70 + mask, 0.25);
  g.translate(tile / 2, tile / 2);
  const half = 5.4;
  const edges = kerbs(mask, half);
  const deck = edges.flat();
  const planks = ["#d9a067", "#c98c55", "#e2b27a", "#bd8250"];
  p.wash(deck, oak);
  p.within(deck, () => {
    const upright = !(mask & 5);
    const plank = (u: number, vertical: boolean) =>
      p.shape(
        vertical ? box(-half, u, 2 * half, 2) : box(u, -half, 2, 2 * half),
        p.vary(p.pick(planks), 0.12),
        0.24,
      );
    for (let u = -6; u < 6; u += 2) plank(u, upright);
    for (let side = 0; side < 4; side++)
      if (mask & (1 << side))
        for (let u = 6; u < 12; u += 2) plank(side < 2 ? u : -u - 2, side % 2 === 1);
  });
  // Rail only the open sides, with a post wherever the rail meets a bank.
  for (const edge of edges) {
    p.line(edge, 1.7, { taper: 0 });
    p.line(edge, 1, { color: "#f0c78c", taper: 0 });
    const marks = [
      along(edge[0], edge[1], 0.12),
      along(edge[edge.length - 1], edge[edge.length - 2], 0.12),
    ];
    for (const [x, y] of marks) {
      const inset = (n: number) => Math.max(-10.7, Math.min(10.7, n));
      p.shape(box(inset(x) - 1.1, inset(y) - 1.1, 2.2, 2.2), "#a2683f", 0.36);
      p.wash(box(inset(x) - 0.6, inset(y) - 0.6, 1.1, 0.9), "#f6d49c");
    }
  }
  return g.canvas;
}

// Raised on short legs to keep the mice honest.
export function grainBin(filled: boolean) {
  const g = illustration(14, 17, 5);
  const p = openPen(g, 31, 0.2);
  p.wash(ellipse(7.8, 15.6, 5.6, 1.2), fade(dusk, 0.36));
  for (const x of [3.4, 10.6]) p.shape(box(x - 0.8, 13.2, 1.6, 2.6), "#e6d9bf", 0.32);
  p.shape(box(2.4, 6.6, 9.2, 7.2), "#d59a60", 0.38);
  for (let x = 4; x < 11; x += 1.5) p.tick([x, 6.6], [x, 13.7], 0.18, fade(ink, 0.5));
  p.wash(box(9, 6.6, 2.4, 7.1), fade(dusk, 0.24));
  p.shape(box(4.6, 8.8, 4.8, 3.9), "#4a3340", 0.36);
  if (filled) {
    p.shape(
      [
        [4.8, 12.6],
        [5, 10.6],
        [6.6, 9.7],
        [8.2, 10.4],
        [9.2, 12.6],
      ],
      "#ffcb4d",
      0.26,
    );
    for (const [x, y] of [
      [5.7, 11.6],
      [6.8, 10.7],
      [7.6, 11.8],
      [8.4, 11.3],
      [6.5, 12.2],
    ])
      p.dot(x, y, 0.2, "#b87420");
  } else p.tick([4.8, 9.2], [9.2, 9.2], 0.3, "#7a5560");
  const thatch: Point[] = [
    [7, 0.7],
    [13.2, 7.2],
    [10.4, 8.2],
    [7, 8.5],
    [3.6, 8.2],
    [0.8, 7.2],
  ];
  p.shape(thatch, "#edc262", 0.42);
  p.within(thatch, () => {
    p.wash([thatch[0], thatch[1], thatch[2]], fade(dusk, 0.2));
    for (let i = 0; i < 26; i++) {
      const foot: Point = [p.between(1, 13), 8.4];
      const a = along(thatch[0], foot, p.between(0.1, 0.7));
      p.tick(a, along(a, foot, 0.5), 0.17, fade("#8d5a2b", 0.65));
    }
  });
  p.shape(ellipse(7, 1.2, 1, 0.7), "#d0a04c", 0.28);
  return g.canvas;
}
