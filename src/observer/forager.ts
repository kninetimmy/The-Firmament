import { Rectangle, Sprite, Texture } from "pixi.js";
import { block, oval, surface } from "./art";
import type { Cell } from "./model";

// Three views share one sheet. The west profile mirrors the east one.
const size = 32;
const views = ["south", "side", "north"] as const;
type View = (typeof views)[number];

const faces = [
  ["#68372c", "#a65732", "#dc8543", "#fbc18a", "#cd7954"],
  ["#282435", "#493343", "#725052", "#c58054", "#904835"],
  ["#39263c", "#61324a", "#965264", "#ea9969", "#b95e4c"],
  ["#84402b", "#be6130", "#f09344", "#f6b47a", "#c26b47"],
];
const wraps = [
  ["#803f30", "#bb6340", "#efad77"],
  ["#364d59", "#658a96", "#b3cfcc"],
  ["#674656", "#a16e79", "#e2ac9a"],
  ["#87522e", "#c48c40", "#f4ce80"],
  ["#2c5955", "#55957c", "#aacda1"],
  ["#866445", "#d1b484", "#ffedbe"],
  ["#763838", "#ad5151", "#ee9b7a"],
  ["#4f435a", "#877a9d", "#cfc0d0"],
];

type Palette = Record<string, string>;
function dyes(id: number): Palette {
  const style = id % faces.length;
  const [h, a, l, s, t] = faces[style];
  const [d, c, b] = wraps[(style + Math.floor(id / faces.length)) % wraps.length];
  return {
    h,
    a,
    l,
    s,
    t,
    d,
    c,
    b,
    "#": "#252334", // ink
    w: "#fff2be", // linen
    y: "#ffc45a", // ochre
    r: "#985735",
  };
}

// In the field guide, a light edge faces the sun and the dark edge carries
// the outline. Each row is one pixel high; periods leave the layer below clear.
const head = {
  south: [
    "....######....",
    "..##allaaa##..",
    ".#allllaaahh#.",
    ".#laaaahhaaah#",
    "#aaaahhsshaah#",
    "#haahssssshhh#",
    "#hahsssssssth#",
    "#hhss#sss#sst#",
    "#thss#sss#sst#",
    ".#tsssstssst#.",
    "..#ttssssstt#.",
    "...#ttssstt#..",
    "....#######...",
  ],
  side: [
    "....######....",
    "..##aallaa##..",
    ".#aallllaaa#..",
    ".#laaaaahha#..",
    "#aaaahhhsssh#.",
    "#haahhssssst#.",
    "#hahhtstss#s#.",
    "#hhhhsstss#ss#",
    ".#hhhtstsssss#",
    ".#hhhttsssst#.",
    "..#hhhtsssst#.",
    "...##httttt#..",
    ".....######...",
  ],
  north: [
    "....######....",
    "..##allaaa##..",
    ".#allllaaahh#.",
    ".#laaaaaaaaah#",
    "#aaaahhaaaaah#",
    "#aahaahhhaaah#",
    "#hahaahhaaahh#",
    "#hhaahhaahhah#",
    "#thahhhahhhht#",
    ".#hhahhhhahh#.",
    "..#hhhhhhhh#..",
    "...#hhhhhah#..",
    "....#######...",
  ],
};

// One overlapping length of cloth from shoulder to knee in every pose.
const wrap = {
  south: [
    "....########....",
    "...#bbcctttt#...",
    "..#bbccccttdd#..",
    "..#cbbcccccdd#..",
    "...#cbbccccd#...",
    "...#ccbbccdd#...",
    "...#ccdcbbdd#...",
    "...#bcccddbb#...",
    "..#bbcccccddd#..",
    "..#bcccdcccdd#..",
    "..#cccdcccdcd#..",
    ".#bbccdccdddd#..",
    "..#######ddd#...",
    ".........###....",
  ],
  side: [
    ".....#######....",
    "....#bbccctt#...",
    "....#bbccctt#...",
    "....#ccbbccd#...",
    "....#dccbbcd#...",
    "....#dccdcbb#...",
    "....#dccdcdd#...",
    "....#cccccdd#...",
    "....#bcccccdd#..",
    "...#bbcccccdd#..",
    "...#bcccddcdd#..",
    "...#cccdccddd#..",
    "...#ddd######...",
    "....###.........",
  ],
  north: [
    "....########....",
    "...#ttttcbbd#...",
    "..#tttccbbccd#..",
    "..#ccccbbccdd#..",
    "...#ccbbccdd#...",
    "...#cbbcccdd#...",
    "...#bbccccdd#...",
    "...#dcccccdd#...",
    "..#bbcccccddd#..",
    "..#bcccdcccdd#..",
    "..#cccdcccdcd#..",
    "..#bbcdccdddd#..",
    "...#ccd######...",
    "....###.........",
  ],
};

function paint(
  g: CanvasRenderingContext2D,
  id: number,
  view: View,
  step: number,
  p: Palette,
  infant = false,
) {
  const side = view === "side";
  const back = view === "north";
  const style = id % faces.length;
  const box = (key: string, x: number, y: number, w = 1, h = 1) => block(g, p[key], x, y, w, h);
  function stamp(rows: string[], x: number, y: number) {
    rows.forEach((row, j) => {
      for (let i = 0; i < row.length; i++) if (row[i] !== ".") box(row[i], x + i, y + j);
    });
  }

  // Contact, load, pass and push off. The planted foot travels back six
  // pixels per half stride, matching four footfalls per 24-pixel cell.
  const walking = step >= 0;
  const swing = walking ? [3, 2, 0, -2, -3, -2, 0, 2][step] : 0;
  const rise = walking && step % 4 >= 2 ? 1 : 0;
  const sway = walking && !side && rise ? (step < 4 ? 1 : -1) : 0;
  oval(g, "#1d313455", 16, 28, 9, 2);
  for (const sign of [-1, 1]) {
    const phase = (step + (sign === 1 ? 0 : 4)) % 8;
    const lift = walking ? [0, 0, 0, 0, 0, 2, 3, 1][phase] : 0;
    const travel = walking ? swing * sign : 2 * sign;
    const ankle = side ? 16 + travel : 16 + 3 * sign;
    const sole = 29 - lift + (side || !walking ? 0 : Math.round((travel * (back ? -1 : 1)) / 3));
    const knee = side ? 16 + Math.round(travel / 2) + (lift ? 1 : 0) : ankle;
    box("#", knee - 2, 21 - rise, 4, 6);
    box("#", ankle - 2, sole - 3, 4, 4);
    box("#", ankle - 2 + (side ? 1 : sign), sole - 1, 4, 2);
    box(sign === 1 ? "s" : "t", ankle - 1, sole - 3, 2, 3);
    box("t", ankle - 1 + (side ? 1 : sign), sole - 1, 2);
  }

  function arm(x: number, y: number) {
    box("#", x - 2, y - 4, 4, 6);
    box("t", x - 1, y - 3, 2, 3);
    box("s", x - 1, y, 2, 2);
    box("#", x - 1, y + 2, 2);
  }
  if (side) arm(17 + swing, 21 - rise);
  else {
    arm(9 + sway, 21 - rise + Math.sign(swing));
    arm(23 + sway, 21 - rise - Math.sign(swing));
  }
  stamp(wrap[view], 8 + sway, 13 - rise);
  if (side) {
    const hand = 16 - swing;
    box("#", Math.min(14, hand - 1), 18 - rise, 4 + Math.abs(swing), 3);
    arm(hand, 21 - rise - Number(Math.abs(swing) === 3));
    box("s", 14, 17 - rise, 3);
    box("t", 14, 18 - rise, 3, 2);
  }

  if (infant) {
    g.clearRect(0, 0, size, size);
    oval(g, "#1d313455", 16, 27, 7, 2);
    oval(g, p["#"], 16, 18, 8, 9);
    oval(g, p.d, 16, 18, 7, 8);
    oval(g, p.c, 16, 17, 6, 7);
    for (let i = 0; i < 6; i++) box("b", 10 + i * 2, 15 + i, 3, 2);
  }
  const x = 9 + sway;
  const y = 3 - rise;
  stamp(head[view], x, y);
  if (style === 0) {
    const tail = x + (side ? -4 : back ? 4 : -3);
    box("#", tail + 2, y + 6, 5, 3);
    box("h", tail + 3, y + 6, 4, 2);
    stamp([".####.", "#laah#", "#aahh#", ".#hh#.", ".#ah#.", "..##.."], tail, y + 7 + rise);
    box("y", tail + 2, y + 7, 3);
  }
  if (style === 1 && !back && !infant) {
    box("h", x + 4, y + 10, 8, 2);
    box("h", x + 5, y + 12, 6);
    box("a", x + 6, y + 11, 3);
  }
  if (style === 2) {
    stamp(["..####..", ".#llaa#.", "#laaaah#", "#aahhhh#", ".#hhhh#."], x + (side ? 0 : 2), y - 2);
    box("y", x + (side ? 2 : 4), y + 2, 4);
  }
  if (style === 3) {
    box("y", x + 1, y + 4, 12);
    box("w", x + 2, y + 4, 5);
    box("r", x + 1, y + 5, 12);
    box("y", x, y + 6, 2, 3);
  }
}

export function portrait(id: number, infant = false) {
  const g = surface(20, 20);
  g.translate(-6, 0);
  paint(g, id, "south", -1, dyes(id), infant);
  return g.canvas;
}

function drawWalker(id: number) {
  const sheet = surface(size * 9, size * views.length);
  const palette = dyes(id);
  for (const [row, view] of views.entries()) {
    for (let col = 0; col < 9; col++) {
      sheet.setTransform(1, 0, 0, 1, size * col, size * row);
      paint(sheet, id, view, col - 1, palette);
    }
  }
  const source = Texture.from(sheet.canvas).source;
  source.scaleMode = "nearest";
  const poses = views.map((_, row) =>
    Array.from(
      { length: 9 },
      (_, col) => new Texture({ source, frame: new Rectangle(col * size, row * size, size, size) }),
    ),
  );
  return {
    poses,
    palette,
    seated: new Map<boolean, Texture>(),
    bundle: undefined as Texture | undefined,
  };
}

// Dyes cycle through every wrap for each face. Only the pictures repeat;
// each person keeps their own sprite, direction and stride.
const outfits: ReturnType<typeof drawWalker>[] = [];

export function walker(id: number) {
  const style = id % (faces.length * wraps.length);
  outfits[style] ??= drawWalker(style);
  const outfit = outfits[style];
  const { poses, palette, seated } = outfit;
  const body = new Sprite(poses[0][0]);
  body.anchor.set(0.5, 0.75);
  let row = 0;
  let flip = 1;
  function face(from: Cell, to: Cell) {
    if (from.x === to.x && from.y === to.y) return;
    row = from.x !== to.x ? 1 : from.y > to.y ? 2 : 0;
    flip = from.x > to.x ? -1 : 1;
  }
  function pose(progress: number, scale: number, infant = false, inside = false) {
    if (inside) {
      let face = seated.get(infant);
      if (!face) {
        face = Texture.from(portrait(id, infant));
        face.source.scaleMode = "nearest";
        seated.set(infant, face);
      }
      body.texture = face;
      body.scale.set(scale);
      return;
    }
    const column = progress >= 1 ? 0 : 1 + ((Math.floor(progress * 16) + (id % 2) * 4) % 8);
    if (infant && !outfit.bundle) {
      const g = surface(size, size);
      paint(g, id, "south", -1, palette, true);
      outfit.bundle = Texture.from(g.canvas);
      outfit.bundle.source.scaleMode = "nearest";
    }
    body.texture = infant && outfit.bundle ? outfit.bundle : poses[row][column];
    body.scale.set(flip * scale, scale);
  }
  return { body, face, pose };
}
