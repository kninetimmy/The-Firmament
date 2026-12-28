import { surface } from "./art";
import { type Palette, type Place, populate, type Sample } from "./atlas-marks";
import type { World } from "./model";
import { water } from "./terrain";
import { grain, growth, vegetation, woodlandFloor, wrap } from "./vegetation";

// Shorelines and peaks on the next sheet can reach this many samples into ours.
const reach = 5;
// Engraved lines stop this far out to sea, still inside what both sheets read.
const offing = 4;
const streams = "~w=";

// How far each kind of country stands above its surroundings, for the light.
const rise: Record<string, number> = { h: 1, r: 0.45, d: 0.28, f: 0.34, p: 0.4, i: 0.2 };

// What meets around a sample decides how much work its pixels need.
const border = 1;
const coast = 2;
const stream = 4;
const slight = 8;

// The share of a pixel owed to the sample before, under and after it. Rounder
// than a straight blend, which leaves a diamond around every lone sample.
function shares(resolution: number) {
  const offsets = Array.from({ length: resolution }, (_, i) => (i + 0.5) / resolution - 0.5);
  return {
    before: offsets.map((t) => 0.5 * (0.5 - t) ** 2),
    under: offsets.map((t) => 0.75 - t * t),
    after: offsets.map((t) => 0.5 * (0.5 + t) ** 2),
  };
}

function read(
  rows: string[],
  codes: string[],
  look: Sample,
  place: Place,
  seed: number,
  period: number,
  step: number,
  resolution: number,
) {
  const size = rows.length;
  const stride = size + 2 * reach;
  const area = stride * stride;
  const kind = new Uint8Array(area);
  const wet = new Uint8Array(area);
  const edge = new Uint8Array(area);
  const bank = new Float32Array(area);
  const shade = new Float32Array(area);
  const shore = new Float32Array(area);
  const index = new Map(codes.map((code, i) => [code, i]));
  const heights = codes.map((code) => rise[code] ?? 0);
  const wets = codes.map((code) => Number(water.includes(code)));
  const flows = codes.map((code) => Number(streams.includes(code)));
  const inside = (n: number) => Math.max(0, Math.min(size - 1, n));
  let at = 0;
  for (let j = -reach; j < size + reach; j++) {
    for (let i = -reach; i < size + reach; i++, at++) {
      const code = look(i, j) ?? rows[inside(j)][inside(i)];
      const k = index.get(code);
      if (k === undefined) throw new Error(`Unknown terrain: ${code}`);
      const [x, y] = place(i, j);
      kind[at] = k;
      wet[at] = wets[k];
      // Uneven weights bend the shore. A sample keeps 9/16 of its own centre, so
      // it still shows there while no neighbour weighs over 9/7 as much. Lean on
      // that to keep a narrow stream open.
      const weight = flows[k] && step < 32 ? 1.27 : 1 + 0.25 * grain(seed ^ 8461, x, y);
      bank[at] = wets[k] ? weight : -weight;
      shade[at] = (growth(seed, x, y, period) - 0.5) * (wets[k] ? 5 : 30);
      shore[at] = wets[k] ? offing : 0;
    }
  }
  // Light falls from the northwest, so high ground shades what lies behind it.
  // Measure the way to land in two passes.
  for (at = stride + 1; at < area - stride - 1; at++) {
    if (!wet[at]) shade[at] += 34 * (heights[kind[at]] - heights[kind[at - stride - 1]]);
    const straight = Math.min(shore[at - 1], shore[at - stride]) + 1;
    const slant = Math.min(shore[at - stride - 1], shore[at - stride + 1]) + 1.4;
    shore[at] = Math.min(shore[at], straight, slant);
  }
  // A pond or a skerry on its own is a fleck, but never less than a pixel.
  const own = (0.75 - (0.5 / resolution) ** 2) ** 2;
  const fleck = (1.28 * (1 - own)) / own;
  for (at = area - stride - 2; at > stride; at--) {
    const straight = Math.min(shore[at + 1], shore[at + stride]) + 1;
    const slant = Math.min(shore[at + stride + 1], shore[at + stride - 1]) + 1.4;
    shore[at] = Math.min(shore[at], straight, slant);
    let afloat = 0;
    let flowing = 0;
    for (let dy = -stride; dy <= stride; dy += stride) {
      for (let near = at + dy - 1; near <= at + dy + 1; near++) {
        if (kind[near] !== kind[at]) edge[at] |= border;
        afloat += wet[near];
        flowing += flows[kind[near]];
      }
    }
    if (!afloat || afloat === 9) continue;
    edge[at] |= coast;
    if (flowing === afloat) edge[at] |= stream;
    if (afloat === (wet[at] ? 1 : 8)) bank[at] = wet[at] ? fleck : -fleck;
    // A full pen line would drown it.
    if (afloat === 1 || afloat === 8 || (flowing === afloat && step >= 32)) edge[at] |= slight;
  }
  return { size, stride, kind, wet, edge, bank, shade, shore, reach };
}

const channels = (color: string) =>
  [1, 3, 5].map((i) => Number.parseInt(color.slice(i, i + 2), 16));

// Lay flat washes that pool along their edges, then ink the shore over them.
function tint(
  pixels: Uint8ClampedArray,
  survey: ReturnType<typeof read>,
  washes: number[][],
  resolution: number,
) {
  const { size, stride, kind, wet, edge, bank, shade, shore } = survey;
  const side = size * resolution;
  const { before, under, after } = shares(resolution);
  const banks = new Float32Array(stride);
  const shades = new Float32Array(stride);
  const shores = new Float32Array(stride);
  const tally = new Float32Array(washes.length);
  const engraving = Math.min(1, (resolution - 1) / 5);
  const nib = 0.7 + resolution * 0.05;
  let index = 0;
  for (let v = 0; v < side; v++) {
    const row = (Math.floor(v / resolution) + reach) * stride;
    const north = before[v % resolution];
    const middle = under[v % resolution];
    const south = after[v % resolution];
    for (let i = 0; i < stride; i++) {
      const at = row + i;
      banks[i] = north * bank[at - stride] + middle * bank[at] + south * bank[at + stride];
      shades[i] = north * shade[at - stride] + middle * shade[at] + south * shade[at + stride];
      shores[i] = north * shore[at - stride] + middle * shore[at] + south * shore[at + stride];
    }
    for (let i = reach; i < size + reach; i++) {
      const at = row + i;
      const meets = edge[at];
      const base = washes[kind[at]];
      // Most samples lie inside one country, or well out to sea.
      const open = shores[i - 1] + shores[i] + shores[i + 1] > 3 * offing - 0.01;
      if (!meets && (open || !wet[at])) {
        for (let u = 0; u < resolution; u++, index += 4) {
          const light = before[u] * shades[i - 1] + under[u] * shades[i] + after[u] * shades[i + 1];
          pixels[index] = base[0] + light;
          pixels[index + 1] = base[1] + light;
          pixels[index + 2] = base[2] + light * 0.8;
          pixels[index + 3] = 255;
        }
        continue;
      }
      for (let u = 0; u < resolution; u++, index += 4) {
        const west = before[u];
        const here = under[u];
        const east = after[u];
        let light = west * shades[i - 1] + here * shades[i] + east * shades[i + 1];
        let r = base[0];
        let g = base[1];
        let b = base[2];
        let afloat = wet[at];
        let depth = 0;
        if (meets) {
          if (meets & coast) {
            depth = west * banks[i - 1] + here * banks[i] + east * banks[i + 1];
            afloat = depth > 0 ? 1 : 0;
          }
          for (let n = -1; n <= 1; n++) {
            const near = at + n * stride;
            const share = n ? (n < 0 ? north : south) : middle;
            if (wet[near - 1] === afloat)
              tally[kind[near - 1]] += share * west * Math.abs(bank[near - 1]);
            if (wet[near] === afloat) tally[kind[near]] += share * here * Math.abs(bank[near]);
            if (wet[near + 1] === afloat)
              tally[kind[near + 1]] += share * east * Math.abs(bank[near + 1]);
          }
          let sum = 0;
          let most = 0;
          r = g = b = 0;
          for (let k = 0; k < tally.length; k++) {
            const share = tally[k];
            if (!share) continue;
            tally[k] = 0;
            // Depths fade into each other. Two countries meet along a border.
            const square = share * share;
            const strength = afloat ? share : square * square * share;
            const color = washes[k];
            sum += strength;
            if (strength > most) most = strength;
            r += color[0] * strength;
            g += color[1] * strength;
            b += color[2] * strength;
          }
          r /= sum;
          g /= sum;
          b /= sum;
          if (!afloat) light -= 44 * (1 - most / sum);
        }
        r += light;
        g += light;
        b += light * 0.8;
        if (afloat && !open) {
          const out = west * shores[i - 1] + here * shores[i] + east * shores[i + 1] - 0.5;
          const flows = meets & stream;
          const near = Math.max(0, 1 - out / 1.7);
          let pale = (flows ? 0.34 : 0.62) * near * near;
          for (let n = 0; n < 3 && !flows; n++) {
            const line = 1 - Math.abs(out - 0.62 - n * 0.78) * resolution * 1.1;
            if (line > 0) pale += (1 - pale) * line * (0.5 - 0.13 * n) * engraving;
          }
          r += (142 - r) * pale;
          g += (232 - g) * pale;
          b += (212 - b) * pale;
        }
        if (meets & coast) {
          const flows = meets & stream;
          const gap = Math.abs(depth) * resolution * 0.5;
          const sand = afloat ? 0 : (flows ? 0.3 : 0.75) * (1 - gap / (0.42 * resolution));
          if (sand > 0) {
            r += (255 - r) * sand;
            g += (238 - g) * sand;
            b += (188 - b) * sand;
          }
          const ink = (meets & slight ? 0.16 : flows ? 0.5 : 0.86) * (1 - gap / nib);
          if (ink > 0) {
            r += (46 - r) * ink;
            g += (52 - g) * ink;
            b += (74 - b) * ink;
          }
        }
        pixels[index] = r;
        pixels[index + 1] = g;
        pixels[index + 2] = b;
        pixels[index + 3] = 255;
      }
    }
  }
}

const seasonal = new WeakMap<Palette, Map<World["season"], Palette>>();

function inSeason(colors: Palette, season: World["season"]) {
  const cache = seasonal.get(colors) ?? new Map<World["season"], Palette>();
  seasonal.set(colors, cache);
  const existing = cache.get(season);
  if (existing) return existing;
  const { meadow, grass, leaves } = vegetation(season);
  const floor = woodlandFloor(season);
  const inks: Palette = {
    ...colors,
    f: [floor, leaves[1][1], leaves[0][2], colors.f[3]],
    p: [floor, "#215953", season === "Winter" ? "#e5eee1" : "#59a275", colors.p[3]],
    g: [meadow[0], grass[0], meadow[2], colors.g[3]],
    ".": [meadow[0], grass[0], meadow[2], colors["."][3]],
  };
  cache.set(season, inks);
  return inks;
}

// One sheet of the distant map. `left` and `top` count samples from the origin,
// and `sample` can look past the edge at whichever neighbours have arrived.
// Pass the same palette object each time to reuse its printed marks.
export function atlas(
  rows: string[],
  colors: Palette,
  resolution: number,
  left: number,
  top: number,
  step: number,
  seed: number,
  period: number,
  season: World["season"],
  sample: Sample,
) {
  const size = rows.length;
  if (step <= 8) colors = inSeason(colors, season);
  const codes = Object.keys(colors);
  const washes = codes.map((code) => channels(colors[code][0]));
  const look: Sample = (i, j) => rows[j]?.[i] ?? sample(i, j);
  const place: Place = (i, j) => [wrap(left + i, period), top + j];
  const g = surface(size * resolution, size * resolution);
  const sheet = g.createImageData(size * resolution, size * resolution);
  const survey = read(rows, codes, look, place, seed, period, step, resolution);
  tint(sheet.data, survey, washes, resolution);
  populate(sheet.data, survey, look, place, seed, period, colors, resolution);
  g.putImageData(sheet, 0, 0);
  return g.canvas;
}
