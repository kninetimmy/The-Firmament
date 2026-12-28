import type { World } from "./model";

type Season = NonNullable<World["season"]>;
export type Plant = "grass" | "flowers" | "heather" | "reeds" | "fern" | "wrack";
type Colors = [string, string, string, string];

const seasons: Record<Season, { meadow: Colors; leaves: [Colors, Colors]; grass: Colors }> = {
  Spring: {
    meadow: ["#a4bd70", "#739d66", "#d6cd79", "#cfdf88"],
    leaves: [
      ["#34593d", "#6a984a", "#a9c959", "#f2e999"],
      ["#204939", "#3b7855", "#77ac63", "#cee088"],
    ],
    grass: ["#507c54", "#88a95b", "#f4e7b7", "#d8abd2"],
  },
  Summer: {
    meadow: ["#aab970", "#759c62", "#d9bd6f", "#cfce7f"],
    leaves: [
      ["#364e39", "#687e3b", "#a5b84e", "#e4d478"],
      ["#193e3d", "#30674f", "#609452", "#b6c974"],
    ],
    grass: ["#608351", "#a0ad60", "#e5ce8b", "#bca2ba"],
  },
  Autumn: {
    meadow: ["#b0a36b", "#8d9360", "#cfad6a", "#d3bb78"],
    leaves: [
      ["#693d32", "#ab5331", "#e08a3f", "#ffce7c"],
      ["#554a33", "#988235", "#cbac49", "#f4d886"],
    ],
    grass: ["#847548", "#bca163", "#f3d2a3", "#cc9d73"],
  },
  Winter: {
    meadow: ["#b5c8bb", "#849f99", "#d2d5be", "#e1e8d5"],
    leaves: [
      ["#54594a", "#7c8270", "#a8a98c", "#d4d5b9"],
      ["#314b48", "#506b5e", "#819689", "#c8d5bd"],
    ],
    grass: ["#747f64", "#afb7a1", "#e7e9d8", "#c8d1c5"],
  },
};

export const growingSeason = (season: World["season"]) => season ?? "Summer";
export const vegetation = (season: World["season"]) => seasons[growingSeason(season)];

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
  const mark = (color: string, dx: number, dy: number, w = 1, h = 1) => {
    g.fillStyle = color;
    g.fillRect(x + dx, y + dy, w, h);
  };
  switch (kind) {
    case "grass":
      mark(shade, 0, -2, 1, 3);
      mark(leaf, -2, -1, 1, 2);
      mark(leaf, 2, -3, 1, 3);
      break;
    case "flowers":
      mark(shade, 0, -2, 1, 3);
      mark(shade, 2, -1, 1, 2);
      mark(petal, -1, -3, 3);
      mark(pale, 0, -4);
      mark(pale, 2, -2, 2);
      break;
    case "fern":
      mark(shade, -3, 0, 6);
      mark(shade, 0, -4, 1, 4);
      mark(shade, -2, -2, 4);
      mark(shade, 2, -3, 2);
      mark(leaf, -3, -3, 2);
      mark(leaf, -2, -1, 2);
      mark(leaf, 0, -5, 1, 2);
      mark(leaf, 1, -2, 2);
      mark(leaf, 2, -4, 2);
      mark(pale, -1, -4);
      mark(pale, 2, -4);
      break;
    case "heather":
      mark(shade, -3, -1, 7, 2);
      mark(leaf, -2, -2, 5);
      mark(leaf, -1, -3, 2);
      mark(petal, -2, -2);
      mark(petal, 2, -2);
      break;
    case "reeds":
      mark(shade, -2, -3, 1, 4);
      mark(shade, 0, -5, 1, 6);
      mark(shade, -3, 0, 7);
      mark(leaf, 2, -2, 1, 3);
      mark(leaf, -1, -2);
      mark(leaf, 1, -1);
      mark(pale, -2, -4);
      mark(petal, 0, -6, 1, 2);
      break;
    case "wrack":
      mark(shade, -3, 0, 3);
      mark(shade, 0, -1, 3);
      mark(leaf, -2, -1, 2);
      mark(pale, 2, 1, 2);
      break;
  }
}
