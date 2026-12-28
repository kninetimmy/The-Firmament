import { tile } from "./art";
import { grain, growth, wrap } from "./vegetation";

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

type Ground = (x: number, y: number, trunks?: boolean) => string | undefined;
export type TreeSite = [kind: number, x: number, y: number, height: number];

// A half-cell of jitter leaves half a cell between trunks, even across seams.
// A static sheet needs the crowns rooted just outside it. Live trees
// belong to the sheet with their roots and can overhang it freely.
export function treeSites(
  ground: Ground,
  size: number,
  column: number,
  row: number,
  seed: number,
  period: number,
  overhang = false,
) {
  const forest: TreeSite[] = [];
  const wet = (x: number, y: number) => {
    const code = ground(x, y);
    return code !== undefined && water.includes(code);
  };
  const pad = overhang ? 1 : 0;
  for (let j = -pad; j < size + 2 * pad; j++) {
    for (let i = -pad; i < size + pad; i++) {
      const code = ground(i, j, true);
      if (code === "timber") {
        forest.push([4, (i + 0.5) * tile, (j + 0.8) * tile, tile]);
        continue;
      }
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
  return forest;
}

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
  const forest = treeSites(ground, size, column, row, seed, period, true);
  for (const [kind, x, y, h] of forest.sort((a, b) => a[2] - b[2])) {
    const w = Math.round((h * 36) / 44);
    g.drawImage(trees[kind], x - Math.floor(w / 2), y - Math.round((h * 37) / 44), w, h);
  }
}

// Blend the survey at cell centres, including the samples on the adjoining
// sheet. Ink follows the halfway contour, so a one-cell crossing stays open.
export function washGround(
  g: CanvasRenderingContext2D,
  size: number,
  resolution: number,
  left: number,
  top: number,
  sample: (x: number, y: number) => { color: string; wet: boolean; shade: number },
) {
  const side = size * resolution;
  const stride = size + 2;
  const field = Array.from({ length: stride * stride }, (_, i) => {
    const { color, wet, shade } = sample((i % stride) - 1, Math.floor(i / stride) - 1);
    const rgb = Number.parseInt(color.slice(1), 16);
    return {
      r: (rgb >> 16) + shade,
      g: ((rgb >> 8) & 255) + shade,
      b: (rgb & 255) + shade,
      wet: +wet,
    };
  });

  // At most a small fraction of a cell of variation. The offset repeats
  // exactly at the date line, even when the two regions arrive separately.
  const ripple = (start: number, rate: number) =>
    Float32Array.from({ length: side }, (_, i) => {
      const t = (start + (i + 0.5) / resolution) * Math.PI;
      return 0.027 * Math.sin(t * rate) + 0.013 * Math.sin(t * 3.5);
    });
  const dx = ripple(left, 0.75);
  const dy = ripple(top, 1.25);
  const sheet = g.createImageData(side, side);
  const pixels = sheet.data;
  let index = 0;
  for (let j = 0; j < side; j++) {
    const y = (j + 0.5) / resolution + 0.5;
    const row = Math.floor(y);
    const v = y - row;
    for (let col = 0; col <= size; col++) {
      const k = row * stride + col;
      const a = field[k];
      const b = field[k + 1];
      const c = field[k + stride];
      const d = field[k + stride + 1];
      const start = Math.max(0, (col - 0.5) * resolution);
      const end = Math.min(side, (col + 0.5) * resolution);
      const first = (start + 0.5) / resolution + 0.5 - col;
      // Only stretches crossing the coastline need a contour calculation.
      // Between two land or water samples, interpolate a scanline once.
      if (a.wet === b.wet && a.wet === c.wet && a.wet === d.wet) {
        const red = a.r + (c.r - a.r) * v;
        const green = a.g + (c.g - a.g) * v;
        const blue = a.b + (c.b - a.b) * v;
        const dr = b.r + (d.r - b.r) * v - red;
        const dg = b.g + (d.g - b.g) * v - green;
        const db = b.b + (d.b - b.b) * v - blue;
        for (let i = start; i < end; i++) {
          const u = first + (i - start) / resolution;
          pixels[index++] = red + dr * u;
          pixels[index++] = green + dg * u;
          pixels[index++] = blue + db * u;
          pixels[index++] = 255;
        }
        continue;
      }
      for (let i = start; i < end; i++) {
        const u = first + (i - start) / resolution;
        const nw = (1 - u) * (1 - v);
        const ne = u * (1 - v);
        const sw = (1 - u) * v;
        const se = u * v;
        const depth = nw * a.wet + ne * b.wet + sw * c.wet + se * d.wet;
        const edge = depth - 0.5 + dx[i] + dy[j];
        const wet = edge > 0;
        const wa = a.wet === +wet ? nw : 0;
        const wb = b.wet === +wet ? ne : 0;
        const wc = c.wet === +wet ? sw : 0;
        const wd = d.wet === +wet ? se : 0;
        const total = wa + wb + wc + wd;
        let r = (wa * a.r + wb * b.r + wc * c.r + wd * d.r) / total;
        let green = (wa * a.g + wb * b.g + wc * c.g + wd * d.g) / total;
        let blue = (wa * a.b + wb * b.b + wc * c.b + wd * d.b) / total;
        if (edge > -0.19 && edge < 0.46) {
          // A pale margin above the bank, turquoise shallows below, and two
          // broken hairlines parallel to the shore, as on an engraved chart.
          const t = wet ? 1 - (edge / 0.46) ** 0.55 : 1 + edge / 0.19;
          r += ((wet ? 134 : 255) - r) * t;
          green += ((wet ? 238 : 236) - green) * t;
          blue += ((wet ? 211 : 180) - blue) * t;
          const pen = Math.max(0, 1 - Math.abs(edge) * 23);
          const line = Math.min(Math.abs(edge - 0.09), Math.abs(edge - 0.21));
          const dark = pen * 0.93 + Math.max(0, 1 - line * 57) * (0.26 + dx[i] * 4);
          r += (46 - r) * dark;
          green += (52 - green) * dark;
          blue += (74 - blue) * dark;
        }
        pixels[index++] = r;
        pixels[index++] = green;
        pixels[index++] = blue;
        pixels[index++] = 255;
      }
    }
  }
  g.putImageData(sheet, 0, 0);
}
