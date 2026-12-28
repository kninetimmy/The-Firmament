import { tile } from "./art";
import { type Finish, type Form, house } from "./building-art";
import { illustration } from "./illustration";
import type { Corner, HomePlan, ShelterPlot } from "./model";
import { box, dusk, ellipse, fade, ink, lit, openPen, type Pen, type Point, scallop } from "./pen";
import { grain } from "./vegetation";

export const corners: Corner[] = ["NW", "NE", "SE", "SW"];
export const bedDensity = 5;

const finishes: Finish[] = [
  { covering: "tile", roof: "#dd6340", wall: "#fdf0d6", structure: "plaster", trim: "#23868c" },
  { covering: "slate", roof: "#2b9aa6", wall: "#fbe9cc", structure: "plaster", trim: "#e2a030" },
  { covering: "tile", roof: "#cb4a34", wall: "#fff3dc", structure: "timber", trim: "#2f66ab" },
  { covering: "thatch", roof: "#e8bb58", wall: "#fbf1dd", structure: "timber", trim: "#23868c" },
  { covering: "tile", roof: "#e5844f", wall: "#f4ead6", structure: "stone", trim: "#8a4a86" },
  { covering: "slate", roof: "#3a86bb", wall: "#fdf0d6", structure: "timber", trim: "#c33f45" },
  { covering: "tile", roof: "#c03c45", wall: "#fbe3c6", structure: "plaster", trim: "#6b943c" },
  { covering: "slate", roof: "#35a69a", wall: "#f4ead6", structure: "stone", trim: "#d56a35" },
  { covering: "shingle", roof: "#b3845c", wall: "#fdf0d6", structure: "plaster", trim: "#c33f45" },
  { covering: "tile", roof: "#d4553a", wall: "#fdf0d6", structure: "stone", trim: "#e2a030" },
];

// The beam decides which way the ridge runs. Its plot picks one of the
// silhouettes that fit there. A planned home stays low behind its own walls.
const wide = { width: 19.6, depth: 11.6, eaves: 8.4, rise: 4 };
const tall = { width: 10.6, depth: 17.4, eaves: 7.8, rise: 4.8 };
const low = { width: 13.4, depth: 6, eaves: 5.6, rise: 2.5 };
const forms: Record<"open" | "planned", [Form[], Form[]]> = {
  open: [
    [
      { ...wide, turn: -2, chimney: -0.32 },
      { ...wide, turn: 1.5, hip: true, rise: 4.6 },
      { ...wide, turn: 2, dormers: [-0.24], chimney: 0.34 },
      { ...wide, turn: -1, depth: 10.8, dormers: [-0.23, 0.23] },
    ],
    [
      { ...tall, turn: 88 },
      { ...tall, turn: 92, chimney: -0.2 },
      { ...tall, turn: 91, depth: 16, rise: 5.4 },
    ],
  ],
  planned: [
    [
      { ...low, turn: -1.5, chimney: 0.32 },
      { ...low, turn: 1.5, hip: true },
      { ...low, turn: 0.5 },
    ],
    [{ ...low, turn: 90, width: 5, depth: 13.4, eaves: 4.6, rise: 2.9 }],
  ],
};

// Homes with the same frame and finish share one painting. A town needs a
// few dozen of these, not a fresh one for each resident on every hour.
const paintings = new Map<string, HTMLCanvasElement>();

// Up close a planned home gets the same cottage as its neighbors, in the same
// finish, and leaves its walls on the edge of the plot. See `earthworks`.
export function cottage({ parts, site }: ShelterPlot, planned = false) {
  const beam = parts.find((p) => p.kind === "Beam");
  if (!beam) throw new Error("Covered shelter has no beam.");
  const edge = corners.indexOf(beam.from);
  const shapes = forms[planned ? "planned" : "open"][edge % 2];
  const cut = Math.floor(grain(edge, site.x, site.y) * shapes.length * finishes.length);
  const key = `${planned}:${edge % 2}:${cut}`;
  let painting = paintings.get(key);
  if (!painting) {
    const [width, height] = planned ? [28, 28] : [32, 36];
    const brush = illustration(width, height, bedDensity);
    const foot: Point = planned ? [14, 19.2] : [16, 29.2];
    const finish = finishes[Math.floor(cut / shapes.length)];
    house(openPen(brush, cut, 0.2), foot, shapes[cut % shapes.length], finish, cut);
    painting = brush.canvas;
    paintings.set(key, painting);
  }
  return painting;
}

export function coveredBed(g: CanvasRenderingContext2D, bed: ShelterPlot) {
  if (bed.plan) g.drawImage(cottage(bed, true), 0, 0, 28, 28);
  else g.drawImage(cottage(bed), 0, 0, 32, 36);
}

// Measure along one side of the plot, then inward from its outer edge.
function side(corner: Corner) {
  const at = {
    NW: (s: number, t: number): Point => [14 + s, 2 + t],
    NE: (s: number, t: number): Point => [26 - t, 14 + s],
    SE: (s: number, t: number): Point => [14 - s, 26 - t],
    SW: (s: number, t: number): Point => [2 + t, 14 - s],
  }[corner];
  return (left: number, right: number, outer: number, inner: number) => [
    at(left, outer),
    at(right, outer),
    at(right, inner),
    at(left, inner),
  ];
}

function footing(p: Pen, slab: ReturnType<typeof side>) {
  p.shape(slab(-11.4, 11.4, 3, 5.6), "#cdbb99", 0.36);
  for (let s = -11.2; s < 10.6; ) {
    const end = Math.min(11.2, s + p.between(2.1, 3.1));
    p.shape(slab(s + 0.15, end - 0.15, 3.2, 5.3), p.vary("#efe3c9", 0.18), 0.24);
    s = end;
  }
}

// Rammed earth under a row of coping stones. South is always downhill on the
// page, so the shaded face shows below the coping of a north or south wall.
function wall(p: Pen, slab: ReturnType<typeof side>, corner: Corner, shared: boolean) {
  const half = tile / 2 - 0.6;
  const [low, high] = { NW: [0, 1.9], NE: [0.6, 3], SE: [1.9, 3.8], SW: [0.6, 3] }[corner];
  p.shape(slab(-half, half, 0, 3.8), "#e9bf86", 0.38);
  for (let s = -half + 0.6; s < half - 1; s += p.between(1.7, 3.2)) {
    const depth = corner === "SE" ? p.between(0.5, 1.5) : p.between(2.3, 3.4);
    const [a, b] = slab(s, s + p.between(0.9, 1.7), depth, depth);
    p.tick(a, b, 0.2, fade("#8a5b3c", 0.75));
  }
  for (let s = -half; s < half - 0.4; ) {
    const end = half - s < 3.2 ? half : s + p.between(1.7, 2.4);
    p.shape(slab(s, end, low, high), p.vary("#fbeed2", 0.14), 0.26);
    s = end;
  }
  if (!shared) return;
  // A pair of glazed ties marks the face borrowed from next door.
  for (const s of [-5, 3]) {
    p.shape(slab(s, s + 2.1, 0, 3.8), "#2b9aa6", 0.34);
    p.wash(slab(s + 0.35, s + 1.1, 0.4, 3.2), "#8adccf");
  }
}

function passage(p: Pen, slab: ReturnType<typeof side>) {
  const seam = { color: fade("#8a5f3f", 0.7) };
  p.shape(slab(-4.4, 4.4, 0, 4), "#f4dca8", 0.3, seam);
  for (const [left, right] of [
    [-3.7, -1.4],
    [-1.1, 1.4],
    [1.7, 3.7],
  ])
    p.shape(slab(left, right, 0.3, 3.5), p.vary("#fcf0d2", 0.12), 0.16, seam);
  for (const s of [-6, 4]) {
    p.shape(slab(s, s + 2, 0, 2.6), "#b47a4a", 0.38);
    p.wash(slab(s + 0.4, s + 1.4, 0.5, 1.7), "#e6b57c");
  }
}

// Paint from the north edge inward. Opposite faces of a shared wall meet at
// the tile boundary, even when only one household has a roof.
export function homeEdges(p: Pen, plan: HomePlan) {
  for (const corner of corners) {
    const slab = side(corner);
    if (plan.foundation?.from === corner) footing(p, slab);
    if (plan.wall?.from === corner) wall(p, slab, corner, plan.neighborId !== null);
    if (plan.opening?.from === corner) passage(p, slab);
  }
}

// The finished edges alone, to lie under a cottage or another household's frame.
export function earthworks(plan: HomePlan) {
  const g = illustration(28, 28, bedDensity);
  homeEdges(openPen(g, 7, 0.2), plan);
  return g.canvas;
}

// A low patch of trodden earth under a frame that is still open to the sky.
export function clearing(p: Pen) {
  p.wash(ellipse(14.8, 17.6, 10.4, 6.8, 0, 28), fade(dusk, 0.2));
  const earth = scallop(14, 16.2, 9.6, 7, 9, 0.8);
  p.wash(earth, "#efd29a");
  p.wash(ellipse(13, 15.2, 6.6, 4.2), "#f8e3b6");
  p.line(earth, 0.36, { closed: true, gap: 0.42, color: fade("#7a5338", 0.8) });
  for (let i = 0; i < 9; i++) {
    const x = p.between(6.5, 20.5);
    const y = p.between(12, 20.5);
    if (i % 3) p.tick([x, y], [x + p.between(0.9, 2), y + 0.1], 0.2, fade("#9a6a45", 0.6));
    else p.shape(ellipse(x, y, 0.6, 0.4), "#fbf0d8", 0.16);
  }
}

function tuft(p: Pen, x: number, y: number, size: number) {
  p.shape(scallop(x, y, size, size * 0.8, 6, 0.35), "#7fa94b", 0.32);
  p.wash(ellipse(x - size * 0.3, y - size * 0.3, size * 0.5, size * 0.36), "#bfd36b");
}

export function post(p: Pen, x: number, y: number, length: number, fork: boolean) {
  p.wash(ellipse(x + 1.3, y + length, 2.1, 0.8), fade(dusk, 0.32));
  p.shape(box(x - 1, y, 2, length), "#b27647", 0.42);
  p.wash(box(x - 0.6, y + 0.3, 0.6, length - 0.8), "#e2ae76");
  if (fork) {
    for (const lean of [-1, 1])
      p.shape(
        [
          [x + lean * 0.1, y + 0.8],
          [x + lean * 1.6, y - 1.7],
          [x + lean * 2.4, y - 1.4],
          [x + lean * 1, y + 1.7],
        ],
        "#b27647",
        0.3,
      );
    tuft(p, x - 2, y - 1.7, 1.5);
    tuft(p, x + 2.1, y - 1.6, 1.3);
  } else {
    p.shape(ellipse(x, y, 1.35, 0.85), "#f2c98e", 0.36);
    p.line(ellipse(x, y, 0.55, 0.32), 0.14, { closed: true, color: fade(ink, 0.6) });
  }
}

export function lashedBeam(p: Pen, a: Point, b: Point) {
  const across = a[1] === b[1];
  const bar = (inset: number, half: number) =>
    across
      ? box(Math.min(a[0], b[0]) + inset, a[1] - half, Math.abs(b[0] - a[0]) - 2 * inset, 2 * half)
      : box(a[0] - half, Math.min(a[1], b[1]) + inset, 2 * half, Math.abs(b[1] - a[1]) - 2 * inset);
  p.wash(
    bar(0, 1).map(([x, y]): Point => [x + 1.1, y + 2]),
    fade(dusk, 0.3),
  );
  p.shape(bar(-1.6, 1.05), "#c98c55", 0.44);
  p.wash(
    bar(-1, 0.4).map(([x, y]): Point => [x - (across ? 0 : 0.3), y - 0.3]),
    "#f3c88d",
  );
  for (const end of [a, b])
    for (const shift of [-0.7, 0, 0.7]) {
      const [x, y] = across ? [end[0] + shift, end[1]] : [end[0], end[1] + shift];
      p.tick(
        across ? [x, y - 1.3] : [x - 1.3, y],
        across ? [x, y + 1.3] : [x + 1.3, y],
        0.34,
        lit("#f6e3bb", 0.95),
      );
    }
}

// Boughs cut and stacked on the bed, waiting for the next hour of work.
export function boughs(p: Pen) {
  p.wash(ellipse(15.6, 21, 6.6, 1.5), fade(dusk, 0.3));
  for (const [y, tone] of [
    [18.2, "#c98c55"],
    [19.4, "#b27647"],
    [20.5, "#d9a067"],
  ] as const) {
    p.shape(box(9.4, y - 0.6, 11, 1.2), tone, 0.32);
    p.shape(ellipse(20.4, y, 0.5, 0.62), "#f7dba8", 0.24);
  }
  tuft(p, 8.6, 18.2, 1.6);
  tuft(p, 7.8, 20, 1.4);
  p.shape(box(14.2, 17.3, 0.9, 4), "#f6e3bb", 0.24);
}
