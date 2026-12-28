import { Rectangle, Sprite, Texture } from "pixi.js";
import { block, oval, surface } from "./art";
import type { Cell } from "./model";
import { pixelTexture } from "./pixel-texture";

// Three views share one sheet. The west profile mirrors the east one.
const size = 32;
const views = ["south", "side", "north"] as const;
type View = (typeof views)[number];
const blinkColumn = 9;

const faces = [
  ["#68372c", "#a65732", "#dc8543", "#fbc18a", "#cd7954", "#ffe0a6"],
  ["#282435", "#493343", "#725052", "#c58054", "#904835", "#e5a66e"],
  ["#39263c", "#61324a", "#965264", "#ea9969", "#b95e4c", "#ffbb83"],
  ["#84402b", "#be6130", "#f09344", "#f6b47a", "#c26b47", "#ffd59a"],
];
const wraps = [
  ["#803f30", "#bb6340", "#efad77", "#63372d"],
  ["#364d59", "#658a96", "#b3cfcc", "#2c3f51"],
  ["#674656", "#a16e79", "#e2ac9a", "#533a49"],
  ["#87522e", "#c48c40", "#f4ce80", "#694328"],
  ["#2c5955", "#55957c", "#aacda1", "#234744"],
  ["#866445", "#d1b484", "#ffedbe", "#685038"],
  ["#763838", "#ad5151", "#ee9b7a", "#5d3035"],
  ["#4f435a", "#877a9d", "#cfc0d0", "#403747"],
];

type Palette = Record<string, string>;
function dyes(id: number): Palette {
  const style = id % faces.length;
  const [h, a, l, s, t, f] = faces[style];
  const [d, c, b, e] = wraps[(style + Math.floor(id / faces.length)) % wraps.length];
  return {
    h,
    a,
    l,
    s,
    t,
    f,
    d,
    c,
    b,
    e,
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
    "#haahfsssshhh#",
    "#hahfssssssth#",
    "#hhsf#sss#sst#",
    "#thss#fss#sst#",
    ".#tstsstsstt#.",
    "..#ttsfssstt#.",
    "...#ttststt#..",
    "....#######...",
  ],
  side: [
    "....######....",
    "..##aallaa##..",
    ".#aallllaaa#..",
    ".#laaaaahha#..",
    "#aaaahhhsssh#.",
    "#haahhssfsst#.",
    "#hahhtstsf#s#.",
    "#hhhhsstsf#fs#",
    ".#hhhtstssffs#",
    ".#hhhttstsst#.",
    "..#hhhtsssst#.",
    "...##httttt#..",
    ".....######...",
  ],
  north: [
    "....######....",
    "..##allaaa##..",
    ".#allllaaahh#.",
    ".#laallaaaaah#",
    "#aaalhhaaaaah#",
    "#aahlaahhaaah#",
    "#hahaahhlaahh#",
    "#hhaahhaahhah#",
    "#thahhhahhhht#",
    ".#hhahhhhahh#.",
    "..#hhhhhhhh#..",
    "...#hhhhhah#..",
    "....#######...",
  ],
};

// One overlapping leaf of cloth, with a lit fold over a darker hem.
const wrap = {
  south: [
    "....########....",
    "...#bbcctttt#...",
    "..#bbccccttdd#..",
    "..#cbbcccccdd#..",
    "...#cbbccccd#...",
    "...#ccbbccdd#...",
    "...#ccddbbde#...",
    "...#bcccdcbb#...",
    "..#bbccdccdde#..",
    "..#bccddcccde#..",
    "..#ccddccddce#..",
    ".#bbcdeccddee#..",
    "..#######dee#...",
    ".........###....",
  ],
  side: [
    ".....#######....",
    "....#bbccctt#...",
    "....#bbccctt#...",
    "....#ccbbccd#...",
    "....#dccbbcd#...",
    "....#dccdcbb#...",
    "....#eccdcde#...",
    "....#eccdcde#...",
    "....#dbcccdee#..",
    "...#bbcccdcde#..",
    "...#bccddccde#..",
    "...#cddcccdee#..",
    "...#dee######...",
    "....###.........",
  ],
  north: [
    "....########....",
    "...#ttttcbbd#...",
    "..#tttccbbccd#..",
    "..#ccccbbccdd#..",
    "...#ccbbccdd#...",
    "...#cbbccdde#...",
    "...#bbcdccde#...",
    "...#dccdecde#...",
    "..#bbccdcccde#..",
    "..#bccdccccde#..",
    "..#ccddeccdce#..",
    "..#bbcdeccdee#..",
    "...#cde######...",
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
  blink = false,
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
  oval(g, "#1d31343d", 17, 28, 10, 2);
  oval(g, "#25233442", 16, 29, 7, 1);
  for (const sign of [-1, 1]) {
    const phase = (step + (sign === 1 ? 0 : 4)) % 8;
    const lift = walking ? [0, 0, 0, 0, 0, 2, 3, 1][phase] : 0;
    const travel = walking ? swing * sign : 2 * sign;
    const ankle = side ? 16 + travel : 16 + 3 * sign;
    const sole = 29 - lift + (side || !walking ? 0 : Math.round((travel * (back ? -1 : 1)) / 3));
    const knee = side ? 16 + Math.round(travel / 2) + (lift ? 1 : 0) : ankle;
    const toe = side ? 1 : sign;
    const near = sign === 1;
    box("#", knee - 2, 21 - rise, 4, 6);
    box(near ? "t" : "h", knee - 1, 23 - rise, 2, 4);
    box("#", ankle - 2, sole - 3, 4, 4);
    box("#", ankle - 2 + toe, sole - 1, 4, 2);
    box(near ? "s" : "t", ankle - 1, sole - 3, 2, 3);
    box(near ? "t" : "h", ankle, sole - 3, 1, 2);
    box(near ? "f" : "s", ankle - 1 + toe, sole - 1);
    box("t", ankle + toe, sole - 1);
  }

  function arm(x: number, y: number, shaded = false) {
    box("#", x - 2, y - 4, 4, 6);
    box(shaded ? "h" : "t", x - 1, y - 3, 2, 3);
    box(shaded ? "t" : "s", x - 1, y - 2, 1, 3);
    box(shaded ? "t" : "s", x - 1, y + 1, 2);
    box("#", x - 1, y + 2, 2);
  }
  if (side) arm(17 + swing, 21 - rise + Number(swing > 0), true);
  else {
    const counter = Math.sign(swing) * (back ? -1 : 1);
    arm(9 + sway, 21 - rise + counter);
    arm(23 + sway, 21 - rise - counter, true);
  }
  stamp(wrap[view], 8 + sway, 13 - rise);
  const tie = (side ? 18 : back ? 17 : 13) + sway;
  box("e", tie, 17 - rise, 2);
  box("y", tie, 16 - rise, 2);
  box("w", tie, 16 - rise);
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
    oval(g, p.e, 16, 18, 7, 8);
    oval(g, p.d, 16, 18, 6, 7);
    oval(g, p.c, 15, 16, 5, 6);
    for (let i = 0; i < 6; i++) {
      const x = 10 + i * 2;
      box("d", x, 16 + i, 3, 2);
      box("b", x, 15 + i, 3);
    }
  }
  const x = 9 + sway;
  const y = 3 - rise;
  stamp(head[view], x, y);
  if (blink) {
    for (const eye of side ? [10] : [5, 9]) {
      const lid = y + (side ? 6 : 7);
      box(side ? "f" : "s", x + eye, lid);
      box("t", x + eye + 1, lid + 1);
    }
  }
  if (style === 0) {
    const tail = x + (side ? -4 : back ? 4 : -3);
    box("#", tail + 2, y + 6, 5, 3);
    box("h", tail + 3, y + 6, 4, 2);
    stamp([".####.", "#lahh#", "#alhh#", ".#la#.", ".#ah#.", "..##.."], tail, y + 7 + rise);
    box("y", tail + 2, y + 7, 3);
    box("w", tail + 2, y + 7);
  }
  if (style === 1) {
    box("l", x + 9, y + 2);
    box("l", x + 7, y + 3);
    if (!back && !infant) {
      stamp(["hhhahhhh", "hahhahhh", ".hhhhhh."], x + 4, y + 10);
    }
  }
  if (style === 2) {
    const bun = x + (side ? 0 : 2);
    stamp(["..####..", ".#llaa#.", "#laalah#", "#alaahh#", ".#hhhh#."], bun, y - 2);
    box("y", bun + 2, y + 2, 4);
    box("w", bun + 2, y + 2);
  }
  if (style === 3) {
    box("y", x + 1, y + 4, 12);
    box("w", x + 2, y + 4, 5);
    box("r", x + 1, y + 5, 12);
    box("y", x, y + 6, 2, 3);
    box("r", x + 1, y + 7, 1, 2);
  }
}

export function portrait(id: number, infant = false) {
  const g = surface(20, 20);
  g.translate(-6, 0);
  paint(g, id, "south", -1, dyes(id), infant);
  return g.canvas;
}

function drawWalker(id: number) {
  const sheet = surface(size * (blinkColumn + 1), size * views.length);
  const palette = dyes(id);
  const columns = views.map((view) => blinkColumn + Number(view !== "north"));
  for (const [row, view] of views.entries()) {
    for (let col = 0; col < columns[row]; col++) {
      sheet.setTransform(1, 0, 0, 1, size * col, size * row);
      const blink = col === blinkColumn;
      paint(sheet, id, view, blink ? -1 : col - 1, palette, false, blink);
    }
  }
  const source = pixelTexture(sheet.canvas).source;
  const poses = columns.map((length, row) =>
    Array.from(
      { length },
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
  function pose(progress: number, scale: number, infant = false, inside = false, beat = 0) {
    if (inside) {
      let face = seated.get(infant);
      if (!face) {
        face = pixelTexture(portrait(id, infant));
        seated.set(infant, face);
      }
      body.texture = face;
      body.scale.set(scale);
      return;
    }
    const column = progress >= 1 ? 0 : 1 + ((Math.floor(progress * 16) + (id % 2) * 4) % 8);
    // Schedule by person, not by outfit, even when the frames are shared.
    const blink =
      beat > 0 && column === 0 && !infant && views[row] !== "north" && (beat + id * 11) % 43 === 0;
    if (infant && !outfit.bundle) {
      const g = surface(size, size);
      paint(g, id, "south", -1, palette, true);
      outfit.bundle = pixelTexture(g.canvas);
    }
    body.texture =
      infant && outfit.bundle ? outfit.bundle : poses[row][blink ? blinkColumn : column];
    body.scale.set(flip * scale, scale);
  }
  return { body, face, pose };
}
