import { block } from "./art";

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

const banks = ["#936746", "#f8df9d", "#c4e5c4", "#6ec6ac", "#48aea4"];
const sea = ["#b58256", "#ffe5ae", "#d0f0d6", "#80d6c4", "#43b7b0"];
const turf = ["#89a562", "#9db569", "#b9be73"];

// Join adjacent banks across the corner, leaving the centre of every cell wet.
// The small ledges and bands of shallow water stay inside the sampled tile.
export function shoreline(
  g: CanvasRenderingContext2D,
  rows: string[],
  x: number,
  y: number,
  unit: number,
  mark: number,
) {
  const code = rows[y][x];
  const wet = water.includes(code);
  const palette = wet ? (code === "o" || code === "O" ? sea : banks) : turf;
  const land = (neighbor?: string) =>
    neighbor && (wet ? !water.includes(neighbor) : "fgm.".includes(neighbor)) ? neighbor : "";
  const west = land(rows[y][x - 1]);
  const east = land(rows[y][x + 1]);
  const north = land(rows[y - 1]?.[x]);
  const south = land(rows[y + 1]?.[x]);
  if (!(west || east || north || south)) return;
  const left = x * unit;
  const top = y * unit;
  if (!!west !== !!east && !!north !== !!south) {
    const ground = !wet
      ? "#94ad63"
      : (west || east) === "b" || (north || south) === "b"
        ? "#e7c88d"
        : "#7a995d";
    for (let v = 0; v < unit; v++) {
      const py = top + (north ? v : unit - 1 - v);
      const bend = Math.round(Math.sin(v * 0.45 + mark * 6));
      const bank = Math.max(0, unit - 4 - v + bend);
      if (bank) block(g, ground, left + (west ? 0 : unit - bank), py, bank);
      for (let i = 0; i < palette.length && bank + i < unit; i++) {
        const u = bank + i;
        if (v + u < unit + 1) block(g, palette[i], left + (west ? u : unit - 1 - u), py);
      }
    }
    return;
  }
  for (let i = 0; i < unit; i += 2) {
    const step = Math.round(Math.sin(i * 0.56 + mark * 6));
    const width = palette.length - 1 + step;
    for (let d = 0; d < width; d++) {
      const ink = d === 0 ? palette[0] : palette[palette.length - width + d];
      if (west) block(g, ink, left + d, top + i, 1, 2);
      if (east) block(g, ink, left + unit - 1 - d, top + i, 1, 2);
      if (north) block(g, ink, left + i, top + d, 2);
      if (south) block(g, ink, left + i, top + unit - 1 - d, 2);
    }
  }
}
