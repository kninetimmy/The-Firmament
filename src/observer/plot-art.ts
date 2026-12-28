import { block, fruitKind, stoneRing, tile } from "./art";
import { crown, fruitMark, wash } from "./grove";
import { illustration } from "./illustration";
import type { Camp, Cell, World } from "./model";

export const plotKey = ({ x, y }: Cell) => `${x},${y}`;

// A well occupies one quarter of a plot, even beside a house. On a busy plot
// the livestock and work share the other front quarter, two to a row.
export const wellSize = tile / 2;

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
    if (kind === "well") return { x: -6, y: 6, scale: wellSize / image.width };
    // Visitors take the remaining spaces in arrival order.
    const i = typeof kind === "number" ? row.length + kind : row.indexOf(kind);
    const count = row.length + visitors;
    const width = count > 1 ? 6 : 12;
    const height = wellSize / Math.ceil(count / 2);
    return {
      x: (0.5 + (i % 2)) * width,
      y: (0.5 + Math.floor(i / 2)) * height,
      scale: Math.min(width / image.width, height / image.height),
    };
  }
  if (typeof kind === "number") throw new Error("Only wells have visitor slots.");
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
