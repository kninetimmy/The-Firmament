import { block, oval, tile } from "./art";
import type { World } from "./model";
import { grain, growth, plant, vegetation, wrap } from "./vegetation";

export const water = "~=Oolw";

// At map scale the coast line and the shadow side of a ridge are one pixel wide.
// Keep the water swatches and the survey readings tied to the original sample.
export function relief(rows: string[], x: number, y: number, base: string) {
  const code = rows[y][x];
  const north = rows[y - 1]?.[x] ?? code;
  const west = rows[y][x - 1] ?? code;
  const south = rows[y + 1]?.[x] ?? code;
  const east = rows[y][x + 1] ?? code;
  if (water.includes(code)) {
    if (code === "w" || code === "~" || code === "=") return base;
    if (!water.includes(north) || !water.includes(west)) return "#489e98";
    if (!water.includes(east) || !water.includes(south)) return "#7dc4ac";
    if (code === "O" && (north === "o" || west === "o")) return "#285675";
  } else if (code === "h" || code === "r") {
    if (west !== code || north !== code) return code === "h" ? "#dec29b" : "#bdc2a4";
    if (east !== code || south !== code) return code === "h" ? "#855e4b" : "#78867c";
  } else if (water.includes(west) || water.includes(north)) {
    return code === "i" ? "#ecf1dc" : "#efda9c";
  } else if (west === "h" || north === "h") return "#857459";
  return base;
}

type Ground = (x: number, y: number, excludeStems?: boolean) => string | undefined;

// A half-cell of jitter leaves half a cell between trunks, even across seams.
// Paint from the roots north to south, including crowns rooted just off-canvas.
export function woodland(
  g: CanvasRenderingContext2D,
  ground: Ground,
  size: number,
  column: number,
  row: number,
  seed: number,
  period: number,
  trees: HTMLCanvasElement[],
) {
  const forest: [number, number, number, number][] = [];
  const wet = (x: number, y: number) => {
    const code = ground(x, y);
    return code !== undefined && water.includes(code);
  };
  for (let j = -1; j <= size + 1; j++) {
    for (let i = -1; i <= size; i++) {
      const code = ground(i, j, true);
      if (code !== "f" && code !== "p") continue;
      const east = column * size + i;
      const x = period ? wrap(east, period) : east;
      const y = row * size + j;
      const density = growth(seed, x, y, period);
      if (grain(seed, x, y) >= 0.22 + density * 0.8) continue;
      const bits = Math.floor(grain(seed ^ 37871, x, y) * 4294967296);
      const mix = (bits >>> 16) / 65536;
      let kind = mix + density < 0.93 ? 1 : 2;
      if (code === "p") kind = mix < 0.85 ? 0 : 2;
      else if (mix < 0.1) kind = 0;
      else if (mix > 0.8) kind = 3;
      let dx = 6 + ((bits & 15) % 13);
      let dy = 6 + (((bits >>> 4) & 15) % 13);
      let height = 29 + ((bits >>> 8) & 15);
      // Let leaves reach out over the bank, never across the middle of a channel.
      if (wet(i - 1, j) || wet(i - 1, j - 1)) dx = Math.max(dx, 10);
      if (wet(i + 1, j) || wet(i + 1, j - 1)) dx = Math.min(dx, 14);
      if (wet(i, j - 1)) {
        dy = Math.max(16, dy);
        height = Math.min(height, ground(i, j - 1) === "=" ? 25 : 30);
      }
      forest.push([kind, i * tile + dx, j * tile + dy, height]);
    }
  }
  for (const [kind, x, y, h] of forest.sort((a, b) => a[2] - b[2])) {
    const w = Math.round((h * 36) / 44);
    g.drawImage(trees[kind], x - Math.floor(w / 2), y - Math.round((h * 37) / 44), w, h);
  }
}

const banks = ["#704c37", "#c49252", "#ffe0a0", "#c9edc6", "#75cfab", "#52b8a3", "#379b98"];
const sea = ["#875537", "#d79a59", "#ffe5ae", "#d0f0d6", "#80d6c4", "#54bdae", "#389c9d"];
const turf = ["#809859", "#91a85f", "#a6b76b", "#c5be76"];

// Draw the cut bank, sunlit lip and a broken line of foam in native sprite pixels.
export function shoreline(
  g: CanvasRenderingContext2D,
  ground: Ground,
  x: number,
  y: number,
  mark: number,
  season: World["season"],
) {
  const code = ground(x, y);
  const wet = code !== "b";
  const salt = code === "o" || code === "O";
  const palette = wet ? (salt ? sea : banks) : turf;
  const land = (neighbor?: string) =>
    neighbor && (wet ? !water.includes(neighbor) : "fgm.".includes(neighbor)) ? neighbor : "";
  const west = land(ground(x - 1, y));
  const east = land(ground(x + 1, y));
  const north = land(ground(x, y - 1));
  const south = land(ground(x, y + 1));
  if (!(west || east || north || south) && code !== "=") return;
  const sand = [west, east, north, south].includes("b");
  const lip = sand
    ? "#e7c88d"
    : season === "Winter"
      ? "#a2ada0"
      : season === "Autumn"
        ? "#938358"
        : "#7a995d";
  g.save();
  g.scale(0.5, 0.5);
  g.translate(x * tile, y * tile);
  if (code === "=") {
    for (let i = 0; i < 3; i++) {
      const cx = 4 + i * 8;
      const cy = 11 + (i % 2) * 3;
      block(g, "#ddedc2", cx - 4, cy + 2, 7);
      oval(g, "#455654", cx, cy, 3, 2);
      block(g, "#9a9e82", cx - 2, cy - 2, 5, 3);
      block(g, "#fff1b5", cx - 2, cy - 2, 3);
    }
  } else if (!!west !== !!east && !!north !== !!south) {
    // Concentric arcs join the two banks, leaving the center wet on a tight bend.
    for (let v = 0; v < tile; v++) {
      const py = north ? v : tile - 1 - v;
      let start = 0;
      for (let i = 0; i <= palette.length; i++) {
        const chord = (tile - i) ** 2 - (tile - v - 0.5) ** 2;
        const end = tile - Math.round(Math.sqrt(Math.max(0, chord)));
        if (end > start)
          block(g, i ? palette[i - 1] : lip, west ? start : tile - end, py, end - start);
        start = end;
        if (end === tile) break;
      }
    }
  } else {
    for (let i = 0; i < tile; i++) {
      const lipWidth =
        1 + Math.round(Math.sin(i * 0.32 + mark * 6) * Math.sin((i * Math.PI) / tile));
      const foam = (i + Math.floor(mark * 17)) % 9 < 4;
      for (let d = 0; d < palette.length + lipWidth; d++) {
        const band = d - lipWidth;
        const ink = band < 0 ? lip : wet && band === 3 && !foam ? palette[4] : palette[band];
        if (west) block(g, ink, d, i);
        if (east) block(g, ink, tile - 1 - d, i);
        if (north) block(g, ink, i, d);
        if (south) block(g, ink, i, tile - 1 - d);
      }
    }
    if (wet) {
      const along = 5 + Math.floor(13 * mark);
      const cx = west ? 3 : east ? 20 : along;
      const cy = west || east ? along : north ? 3 : 20;
      if (mark < 0.24) {
        block(g, "#356e6c", cx - 2, cy, 5, 2);
        block(g, "#a89c71", cx - 2, cy - 1, 4, 2);
        block(g, "#ffe5ab", cx - 1, cy - 2, 3);
        block(g, "#f2f6c8", cx - 3, cy + 2, 3);
      } else if (!salt && mark > 0.67) {
        plant(g, "reeds", cx, Math.max(6, cy), vegetation(season).grass);
      }
    }
  }
  g.restore();
}
