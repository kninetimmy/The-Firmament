import { block, fruitKind, plotSpacing, stoneRing, tile } from "./art";
import { crown, fruitMark, wash } from "./grove";
import { illustration } from "./illustration";
import type { Camp, Cell, World } from "./model";

export const plotKey = ({ x, y }: Cell) => `${x},${y}`;

// A well takes a third of a plot's width, even beside a house. On a busy plot
// it stands at the west edge. Livestock and work share the same space at the
// east edge, two to a row, and leave the middle third open to the door.
export const wellSize = tile / 2 / plotSpacing;

// Without a well, work and visitors share one shallow row along the front.
export const rowDepth = 8 / plotSpacing;

export function yardSlot(
  camp: Camp,
  kind: "field" | "mill" | "well" | "bin" | "goat" | number,
  image: { width: number; height: number },
  visitors = 0,
) {
  const row = [
    (camp.field || camp.soil?.clover) && "field",
    camp.handMill && "mill",
    camp.granary && "bin",
    camp.herd && "goat",
  ].filter(Boolean);
  if (camp.well) {
    const near = tile / 2 - wellSize;
    const middle = near + wellSize / 2;
    if (kind === "well") return { x: -middle, y: middle, scale: wellSize / image.width };
    // Visitors take the remaining spaces in arrival order.
    const i = typeof kind === "number" ? row.length + kind : row.indexOf(kind);
    const count = row.length + visitors;
    const width = count > 1 ? wellSize / 2 : wellSize;
    const height = wellSize / Math.ceil(count / 2);
    return {
      x: near + (0.5 + (i % 2)) * width,
      y: near + (0.5 + Math.floor(i / 2)) * height,
      scale: Math.min(width / image.width, height / image.height),
    };
  }
  if (typeof kind === "number") throw new Error("Only wells have visitor slots.");
  const width = Math.min(10, tile / row.length) / plotSpacing;
  const edge = (tile - width) / 2;
  const left = row.length === 1 ? kind === "field" || kind === "mill" : row[0] === kind;
  const spread = ((row.indexOf(kind) + 0.5) / row.length - 0.5) * tile;
  return {
    x: row.length < 3 ? (left ? -edge : edge) : spread,
    y: (tile - rowDepth) / 2,
    scale: Math.min(width / image.width, rowDepth / image.height),
  };
}

// A fallen frame is salvage, unlike a bare ring or a beam still on its posts.
export function fallenTimber(several: boolean) {
  const ring = stoneRing(true);
  const g = ring.getContext("2d");
  if (!g) throw new Error("Cannot paint the fallen frame.");
  for (const start of several ? [6, 14] : [14]) {
    for (const [color, width] of [
      ["#533a33", 3.6],
      ["#cc915f", 2.5],
      ["#f3d09a", 0.7],
    ] as const) {
      g.beginPath();
      g.moveTo(6, start);
      g.lineTo(22, 20 - start);
      g.lineWidth = width;
      g.strokeStyle = color;
      g.stroke();
    }
    wash(g, "#503b30", 6, start, 1.4, 1.8);
    wash(g, "#f5ce94", 6, start, 0.95, 1.25);
  }
  return ring;
}

// A fruiting branch beside the eaves, with the same ink and fruit as the orchard.
export function bough(patch: World["patches"][number], full: boolean, season: World["season"]) {
  const g = illustration(8, 16);
  const kind = fruitKind(patch);
  wash(g, "#49344744", 4.5, 14, 3, 1);
  block(g, "#573928", 3, 4, 1.6, 10);
  block(g, "#bd8650", 3, 6, 0.65, 8);
  for (const [x, y] of [
    [3.2, 4],
    [4.9, 6.5],
    [3.4, 9.4],
  ]) {
    if (season !== "Winter" || kind !== "pear" || full) {
      crown(g, x, y, 2.35, kind === "pear", season);
    } else {
      block(g, "#674337", x < 4 ? 1 : 4, y, 2.9, 0.9);
    }
  }
  if (full) {
    fruitMark(g, 3, 4, kind);
    fruitMark(g, 5, 9, kind);
  }
  return g.canvas;
}
