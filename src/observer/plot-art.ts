import { block, fruitKind, oval, stoneRing, surface, tile } from "./art";
import { woodcut } from "./building-art";
import type { Camp, Cell, World } from "./model";
import { vegetation } from "./vegetation";

export const plotKey = ({ x, y }: Cell) => `${x},${y}`;

// The two sprite layers share the same strip of yard below the sill. Keep
// the middle clear unless there are more than two things to fit there.
export function yardSlot(
  camp: Camp,
  kind: "field" | "mill" | "well" | "bin" | "goat",
  image: { width: number; height: number },
) {
  const row = [
    (camp.field || camp.soil?.clover) && "field",
    camp.handMill && "mill",
    camp.well && "well",
    camp.granary && "bin",
    camp.herd && "goat",
  ].filter(Boolean);
  const width = Math.min(10, tile / row.length);
  const left = row.length === 1 ? kind === "field" || kind === "mill" : row[0] === kind;
  const x = row.length < 3 ? (left ? -7 : 7) : (row.indexOf(kind) + 0.5) * width - tile / 2;
  return { x, y: 8, scale: Math.min(width / image.width, 8 / image.height) };
}

// A fallen frame is salvage, unlike a bare ring or a beam still on its posts.
export function fallenTimber(several: boolean) {
  const ring = stoneRing(true);
  const g = ring.getContext("2d");
  if (!g) throw new Error("Cannot paint the fallen frame.");
  if (several) {
    woodcut(g, 8, 5, [
      "###............",
      "#ot###.........",
      ".#btto###......",
      "...##bbtoo###..",
      ".....###bttto##",
      "........###bbb#",
      "...........###.",
    ]);
  }
  woodcut(g, 4, 6, [
    "..............###..",
    "...........###yo##.",
    "........###yootb#..",
    ".....###yootbb##...",
    "..###yottbb##......",
    ".#wyottbb##........",
    ".#otbb##...........",
    "..###..............",
  ]);
  block(g, "#485f3d", 5, 13, 5, 2);
  block(g, "#a9bc65", 6, 13, 2);
  return ring;
}

// A fruiting branch beside the eaves, not a second full-sized tree on the roof.
export function bough(patch: World["patches"][number], full: boolean, season: World["season"]) {
  const g = surface(8, 16);
  const kind = fruitKind(patch);
  const [shade, leaf, light, sun] = vegetation(season).leaves[kind === "pear" ? 0 : 1];
  oval(g, "#283b3266", 4, 14, 3, 1);
  woodcut(g, 0, 2, [
    "...#....",
    "...#....",
    ".#.#..#.",
    "..#t.#..",
    "...#b#..",
    "...#t#.#",
    ".#.#b##.",
    "..##t#..",
    "...#b#..",
    "...#t#..",
    "...#b#..",
    "..#btb#.",
  ]);
  if (season !== "Winter" || kind !== "pear" || full) {
    for (const [x, y] of [
      [3, 2],
      [5, 5],
      [2, 7],
      [5, 9],
    ]) {
      oval(g, shade, x, y, 2, 2);
      block(g, leaf, x - 1, y - 1, 3, 2);
      block(g, light, x - 1, y - 1, 2);
      block(g, sun, x - 1, y - 2);
    }
  }
  if (full) {
    for (const [x, y] of [
      [2, 4],
      [5, 8],
    ]) {
      if (kind === "pear") {
        block(g, "#85432a", x - 1, y - 1, 3, 4);
        block(g, "#ec872b", x - 1, y, 3, 2);
        block(g, "#ffcf47", x, y - 1, 1, 3);
        block(g, "#fff1a1", x - 1, y);
      } else {
        const dark = kind === "blackberry";
        oval(g, dark ? "#221d38" : "#76293a", x, y, 2, 2);
        block(g, dark ? "#67559d" : "#eb4942", x - 1, y - 1, 2, 2);
        block(g, dark ? "#e5ceff" : "#ffc78e", x - 1, y - 1);
      }
    }
  }
  return g.canvas;
}
