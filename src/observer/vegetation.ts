import type { World } from "./model";

type Season = NonNullable<World["season"]>;
export type Plant = "grass" | "flowers" | "heather" | "reeds" | "fern" | "wrack";
type Colors = [string, string, string, string];

const seasons: Record<Season, { meadow: Colors; leaves: [Colors, Colors]; grass: Colors }> = {
  Spring: {
    meadow: ["#e0e7ad", "#a6cc82", "#ffefba", "#eaf6bd"],
    leaves: [
      ["#4c713e", "#7daf49", "#b4d767", "#f2e999"],
      ["#2c5647", "#438958", "#83bb66", "#cee088"],
    ],
    grass: ["#507c54", "#88a95b", "#f4e7b7", "#d8abd2"],
  },
  Summer: {
    meadow: ["#e4e3ac", "#b4cc84", "#f7de9b", "#f5edbe"],
    leaves: [
      ["#495d3b", "#779343", "#a5b84e", "#e4d478"],
      ["#285654", "#417f52", "#6eaa60", "#b6c974"],
    ],
    grass: ["#608351", "#a0ad60", "#e5ce8b", "#bca2ba"],
  },
  Autumn: {
    meadow: ["#eed5a0", "#bec488", "#f0bf78", "#f4e0b6"],
    leaves: [
      ["#693d32", "#ab5331", "#e08a3f", "#ffce7c"],
      ["#554a33", "#988235", "#cbac49", "#f4d886"],
    ],
    grass: ["#847548", "#bca163", "#f3d2a3", "#cc9d73"],
  },
  Winter: {
    meadow: ["#e4ecdf", "#aacbc2", "#e7e2ce", "#f8f6ed"],
    leaves: [
      ["#54594a", "#7c8270", "#a8a98c", "#d4d5b9"],
      ["#314b48", "#506b5e", "#819689", "#c8d5bd"],
    ],
    grass: ["#747f64", "#afb7a1", "#e7e9d8", "#c8d1c5"],
  },
};

export const growingSeason = (season: World["season"]) => season ?? "Summer";
export const vegetation = (season: World["season"]) => seasons[growingSeason(season)];

const floor = { Spring: "#c4d896", Summer: "#cfdb99", Autumn: "#e9ca89", Winter: "#dce5dc" };
export const woodlandFloor = (season: World["season"]) => floor[growingSeason(season)];

export const wrap = (x: number, period: number) => x - Math.floor(x / period + 0.5) * period;

export function grain(seed: number, x: number, y: number) {
  let n = seed ^ Math.imul(x, 374761393) ^ Math.imul(y, 668265263);
  n = Math.imul(n ^ (n >>> 13), 1274126177);
  return ((n ^ (n >>> 16)) >>> 0) / 4294967296;
}

// A smooth field gives neighboring cells shared clearings and stands. Wrap the
// lattice, not just the sample, so the last clearing continues across longitude.
export function growth(seed: number, x: number, y: number, period = 0) {
  const span = 8;
  const col = Math.floor(x / span);
  const row = Math.floor(y / span);
  const smooth = (n: number) => n * n * (3 - 2 * n);
  const u = smooth(x / span - col);
  const v = smooth(y / span - row);
  const sample = (i: number, j: number) => {
    const loop = period / span;
    return grain(seed, loop ? ((i % loop) + loop) % loop : i, j);
  };
  const top = sample(col, row) * (1 - u) + sample(col + 1, row) * u;
  const bottom = sample(col, row + 1) * (1 - u) + sample(col + 1, row + 1) * u;
  return top * (1 - v) + bottom * v;
}

export function meadowPlant(season: World["season"], density: number): Plant {
  if (density > 0.77) return "fern";
  if (density > 0.44 && density < 0.67 && season === "Spring") return "flowers";
  if (density > 0.57 && density < 0.64 && growingSeason(season) === "Summer") return "flowers";
  return "grass";
}

export function plant(g: CanvasRenderingContext2D, kind: Plant, x: number, y: number, p: Colors) {
  const [shade, leaf, pale, petal] = p;
  if (kind === "wrack") {
    g.strokeStyle = shade;
    g.lineWidth = 0.55;
    g.beginPath();
    g.moveTo(x - 3, y);
    g.quadraticCurveTo(x - 1, y - 1.7, x + 3, y + 0.6);
    g.stroke();
    return;
  }
  const flowers = kind === "heather" || kind === "flowers";
  const height = kind === "reeds" ? 6 : kind === "fern" ? 4 : 3;
  for (let i = -1; i <= 1; i++) {
    const top = y - height + Math.abs(i);
    const tip = x + i * 2.3;
    g.beginPath();
    g.moveTo(x + i, y);
    g.quadraticCurveTo(x + i, top + 1, tip, top);
    g.lineWidth = kind === "fern" ? 1.35 : 0.6;
    g.strokeStyle = i > 0 ? leaf : shade;
    g.stroke();
    if (flowers || kind === "reeds") {
      g.fillStyle = i === 0 ? petal : pale;
      g.beginPath();
      g.ellipse(tip, top, flowers ? 1.1 : 0.45, 0.95, 0, 0, Math.PI * 2);
      g.fill();
    }
  }
}
