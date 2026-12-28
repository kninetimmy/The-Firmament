import {
  dusk,
  ellipse,
  fade,
  ink,
  lit,
  mix,
  type Pen,
  type Point,
  rounded,
  scallop,
  strip,
} from "./pen";
import type { Outfit } from "./wardrobe";

export type View = "south" | "side" | "north";
type Pose = { step: number; blink: boolean };

const contour = 0.8;
const boots = "#6a4240";

// A resident about 38 units tall, standing on the origin with y upward in
// this file's notation. The side view faces east; mirror it to face west.
export function figure(p: Pen, look: Outfit, view: View, { step, blink }: Pose) {
  const side = view === "side";
  const back = view === "north";
  const { skin, top, bottom, garment } = look;
  const skirted = garment === "dress" || garment === "apron";

  // Contact, load, pass and push off. The planted foot travels back six map
  // pixels per half stride, matching four footfalls across a plot.
  const walking = step >= 0;
  const swing = walking ? [4.3, 2.9, 0, -2.9, -4.3, -2.9, 0, 2.9][step] : 0;
  const rise = walking && step % 4 >= 2 ? 1.3 : 0;
  const sway = rise && !side ? (step < 4 ? 0.9 : -0.9) : 0;
  const ground = (u: number, v: number): Point => [u, -v];
  const at = (u: number, v: number): Point => [u + sway, -v - rise];
  const limb = (a: Point, b: Point, width: number, color: string) =>
    p.shape(strip(a, b, width), color, contour * 0.9);

  function leg(sign: number) {
    const phase = (step + (sign === 1 ? 0 : 4)) % 8;
    const lift = walking ? [0, 0, 0, 0, 0, 2.6, 4, 1.4][phase] : 0;
    const travel = swing * sign;
    const depth = side ? 0 : (travel * (back ? 1 : -1)) / 2.6;
    const u = side ? travel + (walking ? 0 : sign * 1.9) : sign * 2.9;
    const cloth = skirted ? lit(skin, 0.94) : bottom;
    limb(
      at(side ? sign * 0.9 : sign * 2.5, 11),
      ground(u, 1.8 + lift + depth),
      4.2,
      lit(cloth, sign === 1 ? 1 : 0.88),
    );
    const [x, y] = ground(u + (side ? 1.2 : sign * 0.3), 1.1 + lift + depth);
    p.shape(ellipse(x, y, side ? 3 : 2.6, 1.8, 0, 12), boots, contour * 0.85);
  }

  function arm(sign: number) {
    const counter = side ? -swing * sign * 1.35 : swing * sign * (back ? 0.35 : -0.35);
    const shoulder = at(side ? sign * 0.6 : sign * 4.8, 20.6);
    const hand = side
      ? at(counter + 0.6, 11.4 + Math.abs(counter) * 0.2)
      : at(sign * 7.3, 11 + counter);
    const elbow = side ? at(counter * 0.4 - 0.9, 15.4) : at(sign * 6.9, 15.6 + counter / 2);
    const sleeve = lit(garment === "vest" ? "#f8ecd2" : top, sign === 1 ? 0.97 : 0.86);
    p.shape(ellipse(...hand, 1.9, 1.9, 0, 10), skin, contour * 0.8);
    limb(elbow, hand, 3.4, sleeve);
    limb(shoulder, elbow, 3.9, sleeve);
    // Cover the elbow seam so the sleeve reads as one piece of cloth.
    p.wash(ellipse(...elbow, 1.4, 1.4, 0, 8), sleeve);
    p.wash(ellipse(...hand, 1.4, 1.4, 0, 8), skin);
  }

  function body() {
    const hem = skirted ? 3.6 : 9;
    const flare = skirted ? 8.6 : 6.4;
    const kick = side ? swing * 0.25 : 0;
    const outline: Point[] = [
      at(-4.4, 22.6),
      at(4.4, 22.6),
      at(6, 19.4),
      at(5.4, 14),
      ground(flare + kick, hem),
      ground(flare * 0.35, hem - 1.2),
      ground(-flare * 0.35, hem - 1.2),
      ground(-flare + kick, hem),
      at(-5.4, 14),
      at(-6, 19.4),
    ];
    p.shape(outline, top, contour);
    p.within(outline, () => {
      const band = (u: number, v: number, w: number, h: number, color: string) =>
        p.wash([at(u, v), at(u + w, v), at(u + w, v - h), at(u, v - h)], color);
      if (skirted) {
        band(-12, 13.4, 24, 16, bottom);
        for (const u of [-4, 0, 4])
          p.tick(at(u * 0.6, 12), ground(u * 1.5, hem), 0.7, fade(ink, 0.45));
      }
      if (garment === "stripes")
        for (const v of [20.4, 17, 13.6, 10.6]) band(-9, v, 18, 1.6, lit(look.trim, 1.25));
      if (garment === "vest" && !back) {
        const middle = side ? 2.2 : -1.5;
        band(middle, 23, 3, 10, "#f8ecd2");
        for (const v of [18.6, 15.6]) p.dot(...at(middle + 1.5, v), 0.5, look.trim);
      }
      if (garment === "tunic") band(-9, 10.8, 18, 1.4, look.trim);
      if (garment === "apron") {
        if (back) {
          p.tick(at(-6, 13), at(0, 12), 1.1, "#fffaf0");
          p.tick(at(6, 13), at(0, 12), 1.1, "#fffaf0");
          p.tick(at(0, 12), at(-1.6, 7.6), 1, "#fffaf0");
          p.tick(at(0, 12), at(1.8, 7.2), 1, "#fffaf0");
        } else {
          const shift = side ? 2.6 : 0;
          p.shape(
            [
              at(shift - 3, 17.6),
              at(shift + 3, 17.6),
              ground(shift + 4.8, 4.6),
              ground(shift - 4.8, 4.6),
            ],
            "#fffaf0",
            0.6,
          );
        }
      }
      if (garment === "shawl") {
        const point = side ? -2 : 0;
        p.shape(
          [at(-9, 24), at(9, 24), at(7, 17.6), at(point, 11.6), at(-7, 17.6)],
          look.trim,
          0.7,
        );
        for (const u of [-3.4, 0, 3.4])
          p.dot(...at(point / 2 + u, 18 - Math.abs(u) * -0.3), 0.55, "#fff6de");
      }
      p.wash([at(1.8, 24), at(12, 24), ground(12, 0), ground(3.4, 0)], fade(dusk, 0.2));
    });
    if (!skirted && garment !== "shawl") p.tick(at(-5.3, 13.4), at(5.3, 13.4), 1, fade(ink, 0.7));
  }

  if (side) {
    arm(-1);
    leg(-1);
    leg(1);
  } else {
    leg(-1);
    leg(1);
  }
  if (!back) hairBehind(p, look, view, at);
  if (!side) {
    arm(-1);
    arm(1);
  }
  body();
  head(p, look, view, at, blink);
  if (side) arm(1);
}

type Place = (u: number, v: number) => Point;

// Hair that falls behind the shoulders, below the collar of the tunic.
function hairBehind(p: Pen, look: Outfit, view: View, at: Place) {
  const shift = view === "side" ? -2 : 0;
  if (look.cut === "long")
    p.shape(
      rounded([
        at(shift - 6.4, 30),
        at(shift + 6, 30),
        at(shift + 6.4, 18.6),
        at(shift, 16.8),
        at(shift - 6.6, 18.6),
      ]),
      look.hair,
      contour,
    );
}

function braid(p: Pen, look: Outfit, at: Place, u: number) {
  for (let i = 0; i < 4; i++) {
    const [x, y] = at(u, 25 - i * 3.1);
    p.shape(ellipse(x, y, 2.2 - i * 0.15, 2, 0, 10), look.hair, contour * 0.75);
  }
  const [x, y] = at(u, 12.6);
  p.shape(ellipse(x, y, 1.6, 0.9, 0, 8), look.trim, contour * 0.7);
}

function head(p: Pen, look: Outfit, view: View, at: Place, blink: boolean) {
  const { skin, cut, hat } = look;
  const side = view === "side";
  const back = view === "north";
  const covered = hat === "hood" || hat === "scarf";
  const hair = back ? lit(look.hair, 0.95) : look.hair;
  const round = (u: number, v: number, rx: number, ry: number, color: string, width = contour) => {
    const [x, y] = at(u, v);
    p.shape(ellipse(x, y, rx, ry, 0, 20), color, width);
  };
  const bump = (u: number, v: number, rx: number, ry: number, lobes: number) => {
    const [x, y] = at(u, v);
    p.shape(scallop(x, y, rx, ry, lobes, 1.2), hair, contour);
  };

  if (cut === "bun" && !covered) round(side ? -4.6 : 0, side ? 34 : 36, 3.2, 2.8, hair);
  if (cut === "braid" && side) braid(p, look, at, -5.6);
  round(side ? 0.5 : 0, 28.3, 6.3, 6.4, skin);

  if (back) {
    // Leave a little of the nape showing below a shorter cut.
    const nape = cut === "long" ? 17 : 24.4;
    p.shape(
      rounded([
        at(-6.4, 28),
        at(-5.6, 32.6),
        at(-2.6, 35.2),
        at(2.6, 35.2),
        at(5.6, 32.6),
        at(6.4, 28),
        at(cut === "long" ? 6.6 : 4.8, nape),
        at(0, nape - 1),
        at(cut === "long" ? -6.6 : -4.8, nape),
      ]),
      hair,
      contour,
    );
    if (cut === "curly") bump(0, 30.4, 6.4, 5.4, 9);
    for (const u of [-3, 0, 3])
      p.tick(at(u * 0.7, 33.6), at(u, nape + 1.6), 0.6, fade(mix(look.hair, "#9a7a68", 0.6), 0.7));
    if (cut === "braid") braid(p, look, at, 0);
  } else {
    if (cut === "curly") {
      bump(side ? -1.2 : 0, 33, 6, 3.2, 8);
      if (side) bump(-4.6, 29.4, 2.2, 2.8, 5);
      else for (const u of [-5.8, 5.8]) bump(u, 29.8, 1.3, 2, 5);
    } else if (side)
      p.shape(
        rounded([
          at(-5.4, 25.4),
          at(-6.4, 30),
          at(-4.6, 34),
          at(0, 35.6),
          at(4.6, 34.2),
          at(6.6, 30.8),
          at(3.6, 31.8),
          at(0.4, 31.2),
          at(-2.4, 29.4),
          at(-2.8, 26),
        ]),
        hair,
        contour,
      );
    else
      p.shape(
        rounded([
          at(-6.2, 27),
          at(-6.5, 31),
          at(-4, 34.7),
          at(0, 35.7),
          at(4, 34.7),
          at(6.5, 31),
          at(6.2, 27),
          at(5, 30.2),
          at(cut === "crop" ? 3 : 1.6, 32),
          at(cut === "crop" ? -3 : -2.8, cut === "crop" ? 32 : 31),
          at(-5, 29.6),
        ]),
        hair,
        contour,
      );
    if (cut === "beard")
      p.shape(
        rounded(
          side
            ? [at(-3, 26.6), at(1.4, 25.4), at(6.4, 26.4), at(5.6, 22), at(2.6, 20), at(-1, 22)]
            : [
                at(-6, 27),
                at(-2.4, 25.7),
                at(2.4, 25.7),
                at(6, 27),
                at(4.4, 22.2),
                at(0, 19.8),
                at(-4.4, 22.2),
              ],
        ),
        hair,
        contour * 0.9,
      );
    if (cut === "braid" && !side) {
      braid(p, look, at, -5.8);
    }
    face(p, look, side, at, blink);
  }
  if (hat) headwear(p, look, view, at);
}

function face(p: Pen, look: Outfit, side: boolean, at: Place, blink: boolean) {
  const middle = side ? 3.1 : 0;
  const spread = side ? 1.75 : 2.5;
  for (const sign of [-1, 1]) {
    const u = middle + sign * spread;
    if (blink) {
      p.line([at(u - 1, 28.1), at(u, 27.4), at(u + 1, 28.1)], 0.6, { wobble: 0, taper: 0 });
    } else {
      const [x, y] = at(u, 27.9);
      p.wash(ellipse(x, y, 0.8, 1.05, 0, 10), "#2a1c2c");
      p.dot(x - 0.25, y - 0.38, 0.27, "#fffaf0");
    }
    if (look.cut !== "beard")
      p.dot(
        ...at(middle + sign * (spread + (side ? 0.4 : 1.3)), 25.6),
        1.05,
        fade("#ea6a58", 0.45),
      );
  }
  if (side) p.tick(at(6.3, 27.2), at(7.3, 26.3), 1, look.skin);
  const lips = look.cut === "beard" ? "#f3b49a" : "#8c3b3b";
  p.line([at(middle - 1.1, 24.9), at(middle, 24.4), at(middle + 1.1, 24.9)], 0.55, {
    color: lips,
    wobble: 0,
    taper: 0,
  });
}

function headwear(p: Pen, look: Outfit, view: View, at: Place) {
  const { hat, trim } = look;
  const side = view === "side";
  const back = view === "north";
  const cap = (points: [number, number][], color = trim) =>
    p.shape(rounded(points.map(([u, v]) => at(u, v))), color, contour);
  if (hat === "straw") {
    const [x, y] = at(0, 32.8);
    p.shape(ellipse(x, y, 9.8, 3.3, side ? -0.05 : 0, 24), "#f3cf6c", contour);
    for (const u of [-7.4, -5.4, 5.6, 7.6])
      p.tick(at(u, 32), at(u * 0.8, 33.8), 0.5, fade("#8d5a2b", 0.7));
    cap(
      [
        [-4.8, 33.4],
        [-4, 37.4],
        [0, 38.6],
        [4, 37.4],
        [4.8, 33.4],
        [0, 32.6],
      ],
      "#eabf58",
    );
    p.line([at(-4.6, 34.2), at(0, 33.5), at(4.6, 34.2)], 1.5, { color: trim, taper: 0 });
  }
  if (hat === "cap") {
    cap([
      [-6.3, 31],
      [-5, 35.8],
      [0, 37.3],
      [5, 35.8],
      [6.3, 31],
      [0, back ? 30.2 : 31.6],
    ]);
    if (side)
      cap([
        [3.6, 31.8],
        [9.8, 30.6],
        [6, 30],
      ]);
    else if (!back)
      cap(
        [
          [-4.6, 31.9],
          [0, 32.6],
          [4.6, 31.9],
          [3.6, 30.5],
          [0, 30],
          [-3.6, 30.5],
        ],
        lit(trim, 0.8),
      );
  }
  if (hat === "beret") {
    const [x, y] = at(side ? -1 : -0.8, 34.2);
    p.shape(ellipse(x, y, 7.2, 3.3, -0.16, 20), trim, contour);
    p.tick(at(-0.6, 37), at(0, 38.6), 0.9);
  }
  if (hat === "band") {
    p.line(
      side || back
        ? [at(-6.4, 30.6), at(0, 31.6), at(6.4, 30.8)]
        : [at(-6.4, 30.6), at(0, 32), at(6.4, 30.6)],
      1.9,
      { taper: 0 },
    );
    p.line(
      side || back
        ? [at(-6.3, 30.6), at(0, 31.6), at(6.3, 30.8)]
        : [at(-6.3, 30.6), at(0, 32), at(6.3, 30.6)],
      1.1,
      { color: trim, taper: 0 },
    );
  }
  if (hat === "scarf") {
    if (back) {
      cap([
        [-6.6, 28],
        [-5.4, 34],
        [0, 36.4],
        [5.4, 34],
        [6.6, 28],
        [2.4, 23.6],
        [0, 20.4],
        [-2.4, 23.6],
      ]);
    } else if (side)
      cap([
        [-5.6, 24.4],
        [-6.8, 30],
        [-4.4, 35],
        [0.6, 36.6],
        [5.2, 34.4],
        [6.6, 31],
        [2, 31.8],
        [-1.6, 29.6],
        [-2.6, 25],
      ]);
    else
      cap([
        [-6.8, 25.6],
        [-6.8, 31],
        [-4.2, 35.2],
        [0, 36.6],
        [4.2, 35.2],
        [6.8, 31],
        [6.8, 25.6],
        [5.2, 30],
        [0, 32.2],
        [-5.2, 30],
      ]);
    for (const [u, v] of [
      [-3.4, 33.4],
      [0, 34.6],
      [3.4, 33.4],
    ])
      p.dot(...at(u, v), 0.7, "#fff6de");
  }
  if (hat === "hood") {
    if (back)
      cap([
        [-7, 23],
        [-7, 30.6],
        [-4.4, 35.8],
        [0, 38],
        [4.4, 35.8],
        [7, 30.6],
        [7, 23],
        [0, 20.6],
      ]);
    else if (side)
      cap([
        [-6.2, 22],
        [-7.4, 30],
        [-5, 35.6],
        [-0.6, 38],
        [5, 35.2],
        [6.8, 31],
        [2.4, 32.2],
        [-1.6, 30],
        [-2.4, 25],
        [-0.8, 21.6],
      ]);
    else
      cap([
        [-6, 21.8],
        [-7.4, 28],
        [-6, 34],
        [0, 38],
        [6, 34],
        [7.4, 28],
        [6, 21.8],
        [4.4, 23],
        [5.4, 28.6],
        [3, 31.8],
        [-3, 31.8],
        [-5.4, 28.6],
        [-4.4, 23],
      ]);
  }
}

// A child still carried by a parent: a round face in a folded blanket.
export function bundle(p: Pen, look: Outfit) {
  const at = (u: number, v: number): Point => [u, -v];
  p.shape(
    rounded([
      at(-7.4, 15),
      at(-5, 22),
      at(0, 24.4),
      at(5, 22),
      at(7.4, 15),
      at(6, 6),
      at(2.6, 1.4),
      at(-2.6, 1.4),
      at(-6, 6),
    ]),
    look.top,
    contour,
  );
  const [x, y] = at(0, 16.4);
  p.shape(ellipse(x, y, 5, 5, 0, 18), look.skin, contour * 0.8);
  p.shape([at(-3, 20.4), at(0, 22), at(3.2, 20.2), at(0.8, 19)], look.hair, contour * 0.7);
  face(p, look, false, (u, v) => at(u * 0.82, 16.6 + (v - 28) * 0.82), false);
  const fold = rounded([
    at(-7, 13.4),
    at(0, 8.4),
    at(7, 13.4),
    at(6.2, 6.4),
    at(2.6, 1.6),
    at(-2.6, 1.6),
    at(-6.2, 6.4),
  ]);
  p.shape(fold, lit(look.top, 1.2), contour);
  p.tick(at(-5.4, 9.6), at(2.4, 3.4), 0.8, look.trim);
  p.tick(at(5.4, 9.6), at(-1.4, 4.2), 0.8, look.trim);
}
