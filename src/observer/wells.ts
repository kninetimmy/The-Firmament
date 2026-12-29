import { tile } from "./art";
import { illustration } from "./illustration";
import type { WellStage } from "./model";
import {
  box,
  dusk,
  ellipse,
  fade,
  ink,
  openPen,
  type Pen,
  type Point,
  rounded,
  scallop,
  strip,
} from "./pen";

const oak = "#b67a4a";
const gilt = "#ffcb4d";

// Every stage of masonry shares one ring, so a well never changes size or
// place in the yard as its fortunes change.
const [x, y, rx, ry, deep] = [11.6, 13.6, 9, 5.3, 3.6];
const front = Array.from({ length: 17 }, (_, i) => (i / 16) * Math.PI);
const rim = (angle: number, drop: number): Point => [
  x + Math.cos(angle) * rx,
  y + drop + Math.sin(angle) * ry,
];

function ring(p: Pen, wall: string, coping: string) {
  p.wash(ellipse(x + 2.6, y + deep + 1.4, rx + 0.6, ry - 0.4, 0, 24), fade(dusk, 0.36));
  const drum = [...front.map((a) => rim(a, deep)), ...[...front].reverse().map((a) => rim(a, 0))];
  p.shape(drum, wall, 0.7);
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
  p.shape(ellipse(x, y, rx + 0.4, ry + 0.4, 0, 28), coping, 0.75);
  for (let i = 0; i < 12; i++) {
    const a = (i / 12) * 2 * Math.PI + 0.2;
    const cut = (r: number): Point => [x + Math.cos(a) * rx * r, y + Math.sin(a) * ry * r];
    p.tick(cut(1.02), cut(0.72), 0.34, fade(ink, 0.6));
  }
}

function pool(p: Pen) {
  const water = ellipse(x, y, 6.4, 3.5, 0, 24);
  p.shape(water, "#1d86b4", 0.6);
  p.within(water, () => {
    p.wash(ellipse(x - 0.4, y - 2.6, 6.4, 2), fade("#14406f", 0.7));
    p.wash(ellipse(x + 0.8, y + 1.7, 4.8, 1.6), "#4ccbd6");
    p.tick([x - 3.2, y + 0.9], [x + 1.6, y + 1.1], 0.7, "#effff6");
    p.tick([x + 1, y + 2.2], [x + 3.6, y + 2], 0.5, "#effff6");
  });
}

function windlass(p: Pen) {
  for (const side of [-1, 1]) {
    p.shape(box(x + side * 8 - 0.85, 4, 1.7, 10.4), oak, 0.5);
    p.wash(box(x + side * 8 - 0.5, 4.4, 0.5, 9.4), "#e3b07a");
  }
  p.shape(box(x - 8.4, 6.3, 16.8, 1.5), "#d59a60", 0.45);
  for (const u of [-0.9, 0, 0.9]) p.tick([x + u, 6.2], [x + u + 0.3, 7.9], 0.4, "#f8e6c0");
}

function pail(p: Pen, left: number, top: number) {
  p.shape(
    [
      [left, top],
      [left + 3.6, top],
      [left + 3.1, top + 3],
      [left + 0.5, top + 3],
    ],
    "#cf8a4c",
    0.45,
  );
  p.shape(ellipse(left + 1.8, top, 1.8, 0.7), "#7fdbe0", 0.35);
}

function canopy(p: Pen) {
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
}

// Neighbors have paved the approach, hung a crank and set out a trough.
function apron(p: Pen) {
  const paving = ellipse(x + 0.2, 18.1, 11.5, 5.5, 0, 28);
  p.shape(paving, "#f2e1be", 0.5);
  p.within(paving, () => {
    for (let i = 0; i < 9; i++) {
      const a = ((i + 0.5) / 9) * Math.PI;
      const cut = (r: number): Point => [x + Math.cos(a) * 11.5 * r, 18.1 + Math.sin(a) * 5.5 * r];
      p.tick(cut(0.7), cut(1), 0.4, fade(ink, 0.5));
    }
  });
}

function fittings(p: Pen) {
  p.line(
    [
      [x + 8.8, 7],
      [x + 10.9, 7],
      [x + 10.9, 10],
    ],
    0.8,
  );
  p.dot(x + 10.9, 10.2, 0.85, gilt);
  // Bunting hangs from the eaves. It is the brightest sign of a cared-for well.
  for (let i = -5; i <= 5; i++)
    p.shape(
      [
        [x + i * 2 - 0.95, 5.6],
        [x + i * 2 + 0.95, 5.6],
        [x + i * 2, 7.3],
      ],
      i % 2 ? "#e8574a" : gilt,
      0.26,
    );
  p.shape(box(0.7, 18.6, 7.4, 3.5), "#dccdb0", 0.5);
  p.shape(box(1.4, 18.9, 6, 1.5), "#4ccbd6", 0.32);
}

// Mud to the brim, a snapped post and weeds in the joints.
function silt(p: Pen) {
  const bed = ellipse(x, y, 6.5, 3.6, 0, 24);
  p.shape(bed, "#a5774c", 0.55);
  p.within(bed, () => {
    p.wash(ellipse(x + 0.8, y + 1.2, 5.2, 2), "#c79c69");
    for (const [dx, dy] of [
      [-5, 0.4],
      [1.2, -2.2],
      [3.8, 2.4],
    ])
      p.tick([x - 0.6, y + 0.9], [x + dx, y + dy], 0.42, fade("#5e3d2c", 0.85));
  });
  p.shape(box(x - 8.85, 7.2, 1.7, 7.2), "#9a7452", 0.5);
  p.shape(box(x + 7.15, 11.4, 1.7, 3), "#9a7452", 0.5);
  p.shape(strip([x - 6.6, 21.4], [x + 5.4, 16.2], 1.4), "#a98561", 0.45);
  for (const [a, b, s] of [
    [19.4, 21.2, 1.5],
    [22, 19.9, 1.1],
  ])
    p.shape(scallop(a, b, s, s * 0.7, 5, 0.2), "#d8ccb4", 0.4);
  for (const [a, b] of [
    [x - 3, y],
    [x + 3.4, y - 0.4],
    [x - 9.2, 20],
    [x + 1.4, y + 9],
  ])
    for (const lean of [-1.3, 0, 1.4])
      p.tick([a, b], [a + lean, b - 3 + Math.abs(lean) * 0.6], 0.75, lean ? "#5f8440" : "#8fb052");
}

// A scrape in wet ground, with no masonry and no firm outline. It should be
// easy to overlook beside a well.
function waterHole(p: Pen) {
  const patch: Point[] = [
    [5, 13.4],
    [8, 10.6],
    [12.6, 10.2],
    [17, 11.4],
    [19.2, 14],
    [16.6, 16.8],
    [11.6, 17.6],
    [7, 16.4],
  ];
  p.wash(rounded(patch), fade("#7b5138", 0.5));
  p.wash(ellipse(12, 13.8, 5.6, 2.8, 0, 20), "#8d6243");
  p.wash(ellipse(12.2, 14.2, 4.4, 2, 0, 20), "#6f9a94");
  p.wash(ellipse(11.6, 13.1, 3.9, 0.9, 0, 16), fade("#3f5a5c", 0.6));
  p.tick([10.4, 15], [13.6, 15.1], 0.5, "#d3e4d4");
  p.line(ellipse(12, 13.8, 5.6, 2.8, 0, 20), 0.45, { color: fade(ink, 0.55), gap: 0.62 });
  for (const [a, b, s] of [
    [6.6, 11.8, 1.3],
    [8.3, 10.7, 1],
  ])
    p.wash(scallop(a, b, s, s * 0.7, 5, 0.2), "#a87850");
}

// A hole is where somebody dug in a hurry. Stone means they stayed, and a roof
// means their neighbors keep it up. Older worlds never recorded the difference,
// so theirs keep the plain roof they have always had.
export function well(stage?: WellStage) {
  const g = illustration(tile, tile, 5);
  const p = openPen(g, 4243, 0.25);
  if (stage === "hole") {
    waterHole(p);
    return g.canvas;
  }
  if (stage === "silted") {
    ring(p, "#c4b79f", "#ddd1ba");
    silt(p);
    return g.canvas;
  }
  if (stage === "maintained") apron(p);
  ring(p, "#dccdb0", "#fff4dc");
  pool(p);
  windlass(p);
  if (stage === "lined") {
    p.tick([x, 7.6], [x, 10.6], 0.4, ink);
    pail(p, x - 1.8, 10.4);
    return g.canvas;
  }
  // The pail stands on the lip, clear of the water.
  pail(p, x + 4.4, y + 1.1);
  canopy(p);
  if (stage === "maintained") fittings(p);
  return g.canvas;
}
