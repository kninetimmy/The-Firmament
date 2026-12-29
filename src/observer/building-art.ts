import {
  along,
  box,
  distance,
  dusk,
  ellipse,
  fade,
  hull,
  ink,
  lit,
  type Pen,
  type Point,
  strip,
} from "./pen";
import { growth } from "./vegetation";

type Covering = "tile" | "slate" | "thatch" | "shingle";
export type Finish = {
  covering: Covering;
  roof: string;
  wall: string;
  structure: "plaster" | "timber" | "stone";
  trim: string;
};
export type Form = {
  width: number;
  depth: number;
  eaves: number;
  rise: number;
  // Degrees clockwise from an east-west ridge. Ninety turns the gable south.
  turn: number;
  hip?: boolean;
  chimney?: number;
  dormers?: number[];
};

type Wall = { at: (s: number, z: number) => Point; length: number; light: number };
const bark = "#7b4d35";
const straw = "#6d4527";
const overhang = 0.8;
const seam = (color: string) => lit(color, 0.35);

function plate({ at }: Wall, left: number, right: number, low: number, high: number) {
  return [at(left, low), at(right, low), at(right, high), at(left, high)];
}

function masonry(p: Pen, wall: Wall, top: number, cover: number) {
  const { at, length, light } = wall;
  for (let z = 0, row = 0; z < top; z += 0.95, row++) {
    for (let u = (row % 2) * 0.8; u < length; u += p.between(1.4, 2.1)) {
      if (!p.chance(cover)) continue;
      const left = u / length;
      const right = Math.min(1, left + p.between(1, 1.5) / length);
      p.wash(plate(wall, left, right, z, z + 0.85), p.vary(lit("#d8caae", light), 0.16));
      p.tick(at(left, z), at(right, z), 0.17, fade(ink, 0.5));
      p.tick(at(left, z), at(left, z + 0.85), 0.14, fade(ink, 0.42));
    }
  }
}

function face(p: Pen, wall: Wall, height: number, apex: Point | undefined, finish: Finish) {
  const { at, length, light } = wall;
  const outline = [at(0, 0), at(1, 0), at(1, height), ...(apex ? [apex] : []), at(0, height)];
  const plaster = lit(finish.wall, light);
  p.shape(outline, plaster, 0.36);
  p.within(outline, () => {
    for (let i = 0; i < 3; i++) {
      const [x, y] = at(p.between(0, 1), p.between(0, height));
      p.wash(ellipse(x, y, p.between(1.4, 3.6), p.between(0.8, 2)), fade(lit(plaster, 1.08), 0.5));
    }
    if (finish.structure === "stone") masonry(p, wall, height + (apex ? 4 : 0), 0.6);
    else masonry(p, wall, 1, 0.85);
    if (finish.structure === "timber") {
      const beam = (a: Point, b: Point, width = 0.62) =>
        p.shape(strip(a, b, width), lit(bark, light), 0.14);
      beam(at(0, height - 0.4), at(1, height - 0.4));
      beam(at(0, 1.25), at(1, 1.25), 0.5);
      const bays = Math.max(2, Math.round(length / 4.4));
      for (let i = 0; i <= bays; i++) beam(at(i / bays, 1.2), at(i / bays, height));
      beam(at(0, 1.4), at(1 / bays, height - 0.5), 0.45);
      beam(at(1, 1.4), at(1 - 1 / bays, height - 0.5), 0.45);
      if (apex) beam(at(0.5, height), [apex[0], apex[1] + 0.7]);
    }
    // The eaves throw a cool band across the top of the wall.
    p.wash(plate(wall, 0, 1, height - 1.7, height + 0.4), fade(dusk, 0.3));
    for (let u = length * 0.78; u < length; u += 0.6)
      p.tick(
        at(u / length, height - 1),
        at(u / length + 0.02, height * 0.3),
        0.12,
        fade(dusk, 0.4),
      );
  });
}

export function door(p: Pen, foot: Point, width: number, height: number, color: string) {
  const [x, y] = foot;
  const arch = (w: number, h: number): Point[] => [
    [x - w / 2, y],
    [x - w / 2, y - h * 0.78],
    [x - w * 0.27, y - h],
    [x + w * 0.27, y - h],
    [x + w / 2, y - h * 0.78],
    [x + w / 2, y],
  ];
  p.shape(box(x - width * 0.8, y - 0.1, width * 1.6, 1), "#eadcc0", 0.28);
  p.shape(arch(width + 0.9, height + 0.5), "#94694a", 0.32);
  p.shape(arch(width, height), color, 0.26);
  for (const u of [-0.18, 0.16])
    p.tick([x + width * u, y - 0.2], [x + width * u, y - height + 0.4], 0.16, fade(ink, 0.5));
  p.dot(x + width * 0.3, y - height * 0.44, 0.27, "#ffe07c");
}

function casement(p: Pen, center: Point, trim: string, width = 2.3, height = 2.5, box = false) {
  const [x, y] = center;
  const pane = (left: number, top: number, w: number, h: number): Point[] => [
    [x + left, y + top],
    [x + left + w, y + top],
    [x + left + w, y + top + h],
    [x + left, y + top + h],
  ];
  const left = -width / 2;
  const top = -height / 2;
  for (const side of [left - 0.95, width / 2])
    p.shape(pane(side, top - 0.1, 0.95, height + 0.2), trim, 0.22);
  p.shape(pane(left, top, width, height), "#3f6f8c", 0.3);
  p.wash(pane(left + 0.15, top + 0.15, width / 2 - 0.15, height * 0.45), "#9ccbd0");
  p.tick([x, y + top], [x, y - top], 0.26, "#fbf0d4");
  p.tick([x + left, y], [x - left, y], 0.26, "#fbf0d4");
  if (!box) return;
  p.shape(pane(left - 0.4, height / 2, width + 0.8, 0.75), "#b17544", 0.2);
  for (let i = 0; i < 5; i++)
    p.dot(
      x + (i - 2) * width * 0.24,
      y + height / 2 - p.between(-0.1, 0.35),
      p.between(0.26, 0.38),
      p.pick(["#e34d43", "#f6bc43", "#f08aa0", "#6da14f"]),
    );
}

type Slope = { ridge: [Point, Point]; eave: [Point, Point]; facing: Point };

function slope(
  p: Pen,
  { ridge, eave, facing }: Slope,
  covering: Covering,
  color: string,
  seed: number,
) {
  const at = (s: number, t: number) =>
    along(along(ridge[0], eave[0], t), along(ridge[1], eave[1], t), s);
  const light = 1 - 0.17 * facing[0] - 0.05 * facing[1];
  const base = lit(color, light);
  const outline = [ridge[0], ridge[1], eave[1], eave[0]];
  const drop = distance(along(...ridge, 0.5), along(...eave, 0.5));
  // Leave quiet patches of wash where the pen skipped a few courses.
  const inked = ([x, y]: Point) => growth(seed, x * 1.3, y * 1.6) < 0.62;
  p.wash(outline, base);
  p.within(outline, () => {
    for (let i = 0; i < 6; i++) {
      const [x, y] = at(p.between(0, 1), p.between(0, 1));
      p.wash(ellipse(x, y, p.between(2, 5), p.between(1, 2.4)), fade(p.vary(base, 0.3), 0.4));
    }
    if (covering === "thatch") {
      for (let i = 0; i < drop * 14; i++) {
        const a = at(p.between(0, 1), p.between(0, 0.95));
        const b = along(a, [a[0] + eave[0][0] - ridge[0][0], a[1] + eave[0][1] - ridge[0][1]], 0.2);
        const reed: Point = [b[0] + p.between(-0.2, 0.2), b[1]];
        if (p.chance(0.5)) p.tick(a, reed, 0.34, fade(lit(base, p.chance(0.6) ? 1.2 : 0.86), 0.6));
        else if (inked(a)) p.tick(a, reed, 0.14, fade(straw, 0.6));
      }
    } else {
      const rows = Math.max(1, Math.round(drop / (covering === "tile" ? 1.3 : 1.45)));
      const pitch = covering === "slate" ? 2 : 1.7;
      for (let row = 0; row < rows; row++) {
        const high = row / rows;
        const low = (row + 1) / rows;
        const count = Math.max(1, Math.round(distance(at(0, low), at(1, low)) / pitch));
        for (let i = -1; i <= count; i++) {
          const left = Math.max(0, (i + (row % 2) / 2) / count);
          const right = Math.min(1, (i + 1 + (row % 2) / 2) / count);
          if (left >= right) continue;
          const a = at(left, low);
          const b = at(right, low);
          if (p.chance(0.6))
            p.wash([at(left, high), at(right, high), b, a], fade(p.vary(base, 0.26), 0.75));
          if (!inked(a) && !p.chance(0.25)) continue;
          const line = fade(seam(color), p.between(0.55, 0.9));
          if (covering === "tile") {
            const sag = (t: number): Point => {
              const [x, y] = along(a, b, t);
              return [x, y + 0.36];
            };
            p.tick(sag(0.28), a, 0.2, line);
            p.tick(sag(0.26), sag(0.74), 0.24, line);
            p.tick(sag(0.72), b, 0.2, line);
          } else {
            p.tick(a, b, 0.2, line);
            p.tick(a, along(a, at(left, high), 0.9), 0.16, line);
          }
        }
      }
    }
    p.wash([at(0, 0.84), at(1, 0.84), eave[1], eave[0]], fade(dusk, 0.16));
    if (facing[0] > 0.35)
      for (let s = 0.04; s < 1; s += 0.07)
        p.tick(
          at(s, p.between(0.02, 0.2)),
          at(s + 0.02, p.between(0.6, 0.95)),
          0.13,
          fade(ink, 0.28),
        );
  });
  p.line(outline, 0.38, { closed: true });
  if (facing[1] <= 0.15) return;
  const board = [eave[0], eave[1], ...[...eave].reverse().map(([x, y]): Point => [x, y + 0.6])];
  p.shape(board, lit(covering === "thatch" ? "#c79a4c" : "#875a3f", light), 0.3);
}

function chimney(p: Pen, [x, y]: Point) {
  const stack = box(x - 1, y - 2.5, 2, 3);
  p.shape(stack, "#cc7552", 0.34);
  p.within(stack, () => {
    for (let z = 0; z < 3; z += 0.65)
      p.tick([x - 1, y - 2.5 + z], [x + 1, y - 2.5 + z], 0.13, fade(ink, 0.5));
    p.wash(box(x + 0.35, y - 2.5, 1, 3), fade(dusk, 0.35));
  });
  p.shape(box(x - 1.3, y - 3.4, 2.6, 1.1), "#e09a72", 0.32);
  p.wash(ellipse(x, y - 2.95, 0.6, 0.28), "#3a2a3a");
}

function dormer(p: Pen, [x, y]: Point, roof: string, trim: string) {
  p.shape(
    [
      [x - 1.6, y],
      [x + 1.6, y],
      [x + 1.6, y - 2],
      [x, y - 3.5],
      [x - 1.6, y - 2],
    ],
    "#f8ead0",
    0.3,
  );
  p.shape(box(x - 0.75, y - 2.1, 1.5, 1.6), seam(trim), 0.22);
  p.wash(box(x - 0.6, y - 1.95, 0.6, 0.65), "#9ccbd0");
  for (const side of [-1, 1])
    p.shape(
      [
        [x, y - 4.2],
        [x + side * 2.3, y - 1.8],
        [x + side * 2.1, y - 3.4],
        [x + side * 0.3, y - 5.6],
      ],
      lit(roof, side < 0 ? 1.14 : 0.86),
      0.3,
    );
}

// Draw a building with its doorstep at `foot`, seen from the south and above.
// `after` receives the middle of the ridge for a belfry or a flag.
export function house(
  p: Pen,
  foot: Point,
  form: Form,
  finish: Finish,
  seed: number,
  after?: (ridge: Point) => void,
) {
  const { width, depth, eaves, rise, turn, hip } = form;
  const { covering, roof, trim } = finish;
  const cos = Math.cos((turn * Math.PI) / 180);
  const sin = Math.sin((turn * Math.PI) / 180);
  const gabled = Math.abs(sin) > 0.7;
  const front: Point = gabled
    ? [(width / 2) * cos, (width / 2) * sin]
    : [(-depth / 2) * sin, (depth / 2) * cos];
  const at = (u: number, v: number, z = 0): Point => [
    foot[0] - front[0] + u * cos - v * sin,
    foot[1] - front[1] + u * sin + v * cos - z,
  ];
  const U = width / 2;
  const V = depth / 2;
  const top = eaves + rise;
  const lip = eaves - (overhang * rise) / V;
  const inset = hip ? Math.min(V, U * 0.6) : 0;

  const ground = [at(-U, -V), at(U, -V), at(U, V), at(-U, V)];
  const cast = ground.map(([x, y]): Point => [x + eaves * 0.2, y + eaves * 0.13]);
  p.wash(hull([...ground, ...cast]), fade(dusk, 0.34));

  const sides = [
    { facing: [-sin, cos], ends: [at(-U, V), at(U, V)], length: width, apex: undefined },
    { facing: [cos, sin], ends: [at(U, V), at(U, -V)], length: depth, apex: at(U, 0, top) },
    { facing: [-cos, -sin], ends: [at(-U, -V), at(-U, V)], length: depth, apex: at(-U, 0, top) },
  ].filter(({ facing }) => facing[1] > 0.12);
  for (const { facing, ends, length, apex } of sides) {
    const [a, b] = ends[0][0] < ends[1][0] ? ends : [ends[1], ends[0]];
    const wall: Wall = {
      at: (s, z) => {
        const [x, y] = along(a, b, s);
        return [x, y - z];
      },
      length,
      light: 1 - facing[0] * 0.2,
    };
    face(p, wall, eaves, hip ? undefined : apex, finish);
    const middle = eaves * 0.47;
    for (const s of [0.19, 0.81])
      casement(p, wall.at(s, middle), lit(trim, wall.light), 2.1, eaves * 0.29, p.chance(0.5));
    door(p, wall.at(0.5, 0), 3, eaves * 0.7, trim);
    if (gabled && !hip) casement(p, wall.at(0.5, eaves + rise * 0.28), trim, 1.5, 1.5);
  }

  const west = at(-U - overhang + (hip ? inset + overhang : 0), 0, top);
  const east = at(U + overhang - (hip ? inset + overhang : 0), 0, top);
  const corner = (u: number, v: number) => at(u * (U + overhang), v * (V + overhang), lip);
  const slopes: Slope[] = [
    { ridge: [east, west], eave: [corner(1, -1), corner(-1, -1)], facing: [sin, -cos] },
    { ridge: [west, east], eave: [corner(-1, 1), corner(1, 1)], facing: [-sin, cos] },
  ];
  if (hip)
    slopes.push(
      { ridge: [west, west], eave: [corner(-1, -1), corner(-1, 1)], facing: [-cos, -sin] },
      { ridge: [east, east], eave: [corner(1, 1), corner(1, -1)], facing: [cos, sin] },
    );
  slopes.sort((a, b) => a.facing[1] - b.facing[1]);
  for (const plane of slopes) slope(p, plane, covering, roof, seed);

  const thick = covering === "thatch";
  p.shape(strip(west, east, thick ? 1.2 : 0.8), lit(thick ? "#c99846" : roof, 1.14), 0.3);
  const notches = Math.round(distance(west, east) / 1.3);
  for (let i = 1; i < notches; i++) {
    const [x, y] = along(west, east, i / notches);
    p.tick([x - (thick ? 0.35 : 0), y - 0.45], [x + (thick ? 0.35 : 0), y + 0.45], 0.14);
  }
  for (const u of form.dormers ?? [])
    dormer(p, at(u * width, V * 0.62, eaves + rise * 0.38), roof, trim);
  if (form.chimney !== undefined) chimney(p, at(form.chimney * width, -0.4, top - 0.6));
  after?.(along(west, east, 0.5));
}
