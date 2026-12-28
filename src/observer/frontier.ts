import { Container, Sprite } from "pixi.js";
import { block, sapling, surface, tile, timberTree } from "./art";
import type { Monitor } from "./metrics";
import { type Cell, element, type World } from "./model";
import { pixelTexture } from "./pixel-texture";
import { relief, shoreline, water, woodland } from "./terrain";
import { grain, growingSeason, growth, meadowPlant, plant, vegetation, wrap } from "./vegetation";

const size = 32;
export const extent = 512 * size * tile;
export const circumference = 4 * extent;
export const longitude = (x: number, period = circumference) => wrap(x, period);

// Region codes are part of frontier-1. Decorative pixels never feed the simulation.
const colors: Record<string, [string, string, string, string]> = {
  ".": ["#a7bb70", "#71984f", "#cad675", "Alder Vale"],
  "=": ["#b6cfaa", "#779687", "#d7dbb4", "River ford"],
  "~": ["#2c8894", "#216780", "#85d1bc", "River"],
  g: ["#b4ba70", "#889b55", "#e3d678", "Grassland · Mild"],
  f: ["#779961", "#395f44", "#99c467", "Woodland · Mild"],
  p: ["#789982", "#234f49", "#73ac78", "Pine forest · Cool"],
  r: ["#a1a998", "#6a7973", "#d9dbbf", "Uplands · Cold"],
  d: ["#d99757", "#ad6744", "#f5c678", "Badlands · Hot"],
  s: ["#c5b75e", "#937437", "#ecdb84", "Scrub · Hot"],
  m: ["#7eaa82", "#3d8270", "#b3cf75", "River marsh"],
  O: ["#214461", "#183957", "#315874", "Open ocean · Salt"],
  o: ["#28758a", "#205e78", "#66beb4", "Coastal sea · Salt"],
  l: ["#55baba", "#337e91", "#a2ebdb", "Lake · Fresh"],
  w: ["#83e4d2", "#389c98", "#d5f8e7", "Spring · Fresh"],
  b: ["#e6c78c", "#bb9461", "#ffe7b5", "Shore"],
  h: ["#a98972", "#735e58", "#f6ebcf", "Mountain ridge"],
  i: ["#d4e4dd", "#8fa6a7", "#f2f4e6", "Polar tundra"],
};

// The largest samples are farther apart than many groves. Count forest sightings
// instead of implying that a single tree or clearing covers a whole district.
const survey = 8;
const cover = ["#e0cb8a", "#c6c779", "#a2ba72", "#79a66a", "#568d65", "#36725a", "#215849"];
const thresholds = [16, 19, 22, 25, 28, 31];

function forests(rows: string[], x: number, y: number) {
  const left = Math.floor(x / survey) * survey;
  const top = Math.floor(y / survey) * survey;
  let count = 0;
  for (let j = top; j < top + survey; j++) {
    for (let i = left; i < left + survey; i++) {
      if (rows[j][i] === "p" || rows[j][i] === "f") count++;
    }
  }
  return count;
}

function overview(rows: string[], broad: boolean) {
  const g = surface(rows.length, rows.length);
  if (broad) {
    for (let y = 0; y < rows.length; y += survey) {
      for (let x = 0; x < rows.length; x += survey) {
        const count = forests(rows, x, y);
        g.fillStyle = cover[thresholds.filter((min) => count >= min).length];
        g.fillRect(x, y, survey, survey);
      }
    }
    g.fillStyle = "#183e3144";
    g.fillRect(0, 0, rows.length, 1);
    g.fillRect(0, 0, 1, rows.length);
    return g.canvas;
  }
  rows.forEach((row, y) => {
    for (let x = 0; x < row.length; x++) {
      g.fillStyle = relief(rows, x, y, colors[row[x]][0]);
      g.fillRect(x, y, 1, 1);
    }
  });
  return g.canvas;
}

const unit = 12;
const shallows = [
  "#225e81",
  "#246983",
  "#287589",
  "#29818c",
  "#2d8992",
  "#328e93",
  "#399990",
  "#41a393",
];
const coast: [string, string, string, string] = ["#ad8b64", "#b8a076", "#f3e0ab", "#b8a076"];
const brush: [string, string, string, string] = ["#8b7846", "#9c9654", "#ddc778", "#b39967"];
const damp: [string, string, string, string] = ["#456f54", "#749569", "#bdcb83", "#aa8555"];

type Survey = { rows: string[]; stems?: Set<number> };
type Detail = {
  center: Survey;
  neighbors: Map<number, Survey>;
  x: number;
  column: number;
  y: number;
};

function paint(
  { center, neighbors, column, y }: Detail,
  seed: number,
  period: number,
  season: World["season"],
  trees: HTMLCanvasElement[],
  standing: HTMLCanvasElement | undefined,
  resolution: number,
) {
  const { rows, stems } = center;
  const g = surface(size * resolution, size * resolution);
  g.scale(resolution / unit, resolution / unit);
  g.imageSmoothingEnabled = false;
  let pattern = seed ^ Math.imul(column, 7919) ^ Math.imul(y, 104729);
  const { meadow, grass } = vegetation(season);
  const rand = (n: number) => {
    pattern = (Math.imul(pattern, 1664525) + 1013904223) >>> 0;
    return Math.floor((pattern / 4294967296) * n);
  };
  const ground = (i: number, j: number, excludeStems = false) => {
    const dx = Math.floor(i / size);
    const dy = Math.floor(j / size);
    const sample = dx || dy ? neighbors.get(dx + dy * 3) : center;
    const row = j - dy * size;
    const col = i - dx * size;
    if (excludeStems && sample?.stems?.has(row * size + col)) return;
    return sample?.rows[row][col];
  };
  for (let j = 0; j < size; j++) {
    for (let i = 0; i < size; i++) {
      const code = rows[j][i];
      const [base, shade, light] = colors[code];
      const left = i * unit;
      const top = j * unit;
      const wx = column * size + i;
      const wy = y * size + j;
      const density = growth(seed, wx, wy, period);
      const mark = grain(seed, wx, wy);
      const woods = code === "f" || code === "p";
      const wet = water.includes(code);
      const open = code === "g" || code === ".";
      const floor = open
        ? meadow[density < 0.32 ? 2 : density > 0.66 ? 1 : 0]
        : code === "f" && season === "Autumn"
          ? "#938358"
          : woods && season === "Winter"
            ? code === "f"
              ? "#a2ada0"
              : "#819c91"
            : base;
      // Preserve the distinct lake and saltwater colours beside the river.
      block(g, code === "~" ? shallows[Math.round(density * 7)] : floor, left, top, unit, unit);
      if (!wet) {
        const shadeGround = density > 0.54 ? "#173c3c0e" : "#fff4ae10";
        block(g, shadeGround, left, top, unit, unit);
      }
      for (let k = 0; k < (wet ? 2 : 4); k++) {
        const tint = open ? meadow[rand(2) ? 1 : 3] : rand(2) ? shade : light;
        block(g, `${tint}${wet ? "70" : "85"}`, left + rand(9), top + rand(unit), 1 + rand(4));
      }
      const cx = left + 4 + rand(4);
      const cy = top + 6 + rand(4);
      if (wet) {
        if (code === "w") {
          block(g, shade, cx - 3, cy - 1, 6, 2);
          block(g, light, cx - 2, cy - 2, 4);
        } else if (mark < (code === "o" || code === "l" ? 0.34 : 0.22)) {
          block(g, code === "~" ? "#c6f3d9" : `${light}aa`, cx - 3, cy - 1, 4);
          block(g, `${shade}99`, cx - 1, cy + 1, 5);
        }
        if (code !== "w") shoreline(g, ground, i, j, mark, season);
      } else if (code === "h" || ((code === "r" || code === "d") && mark < 0.35)) {
        const rise = 3 + Math.floor(4 * mark);
        for (let k = 0; k <= rise; k++) {
          const ridge = Math.floor((rise - k) / 2);
          block(g, shade, cx - k, cy - rise + k, 2 * k + 1);
          block(g, light, cx - k, cy - rise + k, Math.max(1, k - ridge));
        }
        block(g, "#64443760", cx - 3, cy + 1, 8);
        if (code === "h" && rise > 4) block(g, "#fff3cf", cx - 1, cy - rise + 1, 3);
      } else if (code === "b") {
        shoreline(g, ground, i, j, mark, season);
        block(g, "#f5ddaa", left + rand(5), cy + 1, 5);
        if (mark > 0.8) {
          block(g, "#b4845c", cx - 2, cy - 3, 3);
          block(g, "#fff1bf", cx - 2, cy - 4, 2);
        }
        if (mark < 0.35) plant(g, "wrack", cx, cy, coast);
        else if (density > 0.63 && mark < 0.65) plant(g, "grass", cx, cy, brush);
      } else if (code === "m" && mark < 0.38 + density * 0.49) {
        plant(g, density > 0.36 ? "reeds" : "grass", cx, cy, season === "Winter" ? grass : damp);
      } else if ((code === "s" || code === "d" || code === "r") && mark < density * 0.76) {
        plant(g, density > 0.52 ? "heather" : "grass", cx, cy, brush);
      } else if ((open || woods) && mark < density * 0.72) {
        plant(g, woods ? "fern" : meadowPlant(season, density), cx, cy, grass);
      }
    }
  }
  g.scale(unit / tile, unit / tile);
  woodland(g, ground, size, column, y, seed, period, trees);
  if (standing && stems) {
    for (const i of stems)
      g.drawImage(standing, (i % size) * tile, Math.floor(i / size) * tile, tile, tile);
  }
  return g.canvas;
}

type Region = {
  request: AbortController;
  rows?: string[];
  detail?: Detail;
  sprite?: Sprite;
  painted?: World["season"];
  failed?: boolean;
};

export function openFrontier(
  scene: Container,
  planet: boolean,
  timber: boolean,
  seed = 0,
  meter?: Monitor,
) {
  const layer = scene.addChild(new Container());
  const period = planet ? circumference / tile : 0;
  let season = growingSeason(undefined);
  let standing = timber ? timberTree(false, season) : undefined;
  let trees = [0, 1, 2, 3].map((kind) => sapling(kind, season));
  const regions = new Map<string, Region>();
  const backdrop = new Map<string, Region>();
  const recent = new Map<string, Region>();
  let currentStep = 0;
  let reused = 0;
  const repaint = new Set<Region>();
  const note = element("terrain-note");
  const surveyKey = element("survey-key");
  if (planet) {
    element("survey-title").textContent = "World waters";
    element("survey-hint").textContent = "East joins west. Double-click to explore.";
    element("survey-labels").replaceChildren();
    element("swatches").classList.add("waters");
    element("swatches").removeAttribute("aria-hidden");
  }
  const palette = planet ? ["O", "l", "w", "~"] : cover;
  for (const color of palette) {
    const swatch = document.createElement("span");
    if (planet) {
      swatch.style.borderColor = colors[color][0];
      swatch.textContent = colors[color][3].split(" · ")[0];
    } else swatch.style.background = color;
    element("swatches").append(swatch);
  }
  note.hidden = false;
  let previous = "";
  let cursor: Cell | undefined;
  const view = element("view");
  view.onpointermove = (e) => {
    const box = view.getBoundingClientRect();
    cursor = { x: e.clientX - box.left, y: e.clientY - box.top };
  };
  view.onpointerleave = () => {
    cursor = undefined;
  };

  function setSeason(value: World["season"]) {
    const next = growingSeason(value);
    if (next === season) return;
    season = next;
    if (timber) standing = timberTree(false, season);
    trees = [0, 1, 2, 3].map((kind) => sapling(kind, season));
    for (const entry of regions.values()) {
      if (!entry.sprite || !entry.detail) continue;
      if (entry.painted !== season) repaint.add(entry);
    }
  }

  function retire(key: string, entry: Region) {
    repaint.delete(entry);
    if (!entry.sprite) {
      entry.request.abort();
      return;
    }
    entry.sprite.removeFromParent();
    recent.set(key, entry);
    // Keep the same pixel budget: a close-up costs four regular detail tiles.
    let budget = 24;
    for (const [oldest, cached] of Array.from(recent).reverse()) {
      budget -= cached.sprite && cached.sprite.texture.width > size * unit ? 4 : 1;
      if (budget >= 0) continue;
      recent.delete(oldest);
      cached.sprite?.destroy({ texture: true, textureSource: true });
    }
  }

  function settle() {
    if (!backdrop.size && !meter) return;
    let pending = 0;
    let failed = false;
    for (const entry of regions.values()) {
      if (entry.failed) failed = true;
      else if (!entry.sprite) pending++;
    }
    meter?.terrain(pending, reused);
    if (pending || failed) return;
    for (const [key, entry] of backdrop) retire(key, entry);
    backdrop.clear();
  }

  // Share just the immutable survey, not the neighbor's sprite or its own neighbors.
  // Both sides can then paint the same bank and the same overhanging crowns.
  function join(entry: Region) {
    const detail = entry.detail;
    if (!detail) return;
    for (let dy = -1; dy <= 1; dy++) {
      for (let dx = -1; dx <= 1; dx++) {
        const offset = dx + dy * 3;
        if (!offset) continue;
        const other = regions.get(`1:${detail.x + dx},${detail.y + dy}`);
        if (!other?.detail) continue;
        if (!detail.neighbors.has(offset)) {
          detail.neighbors.set(offset, other.detail.center);
          entry.painted = undefined;
        }
        if (!other.detail.neighbors.has(-offset)) {
          other.detail.neighbors.set(-offset, detail.center);
          other.painted = undefined;
          repaint.add(other);
        }
      }
    }
  }

  async function load(key: string, x: number, y: number, step: number, span: number) {
    const entry: Region = { request: new AbortController() };
    regions.set(key, entry);
    try {
      const column = planet ? longitude(x, circumference / span) : x;
      const path = `/api/regions/${column}/${y}?step=${step}`;
      const response = await fetch(timber && step === 1 ? `${path}&stems=true` : path, {
        signal: entry.request.signal,
      });
      if (!response.ok) throw new Error(`Region ${key}: ${response.status}`);
      const region: string[] | { rows: string[]; stems: number[] } = await response.json();
      const rows = Array.isArray(region) ? region : region.rows;
      const stems = Array.isArray(region) ? undefined : region.stems;
      if (entry.request.signal.aborted) return;
      entry.rows = rows;
      if (step === 1) {
        const center = { rows, stems: stems && new Set(stems) };
        entry.detail = { center, x, column, y, neighbors: new Map() };
        join(entry);
        repaint.add(entry);
        return;
      }
      const canvas = overview(rows, !planet && step >= 32);
      entry.sprite = layer.addChild(new Sprite(pixelTexture(canvas)));
      entry.sprite.scale.set(span / canvas.width);
      entry.sprite.position.set(x * span, y * span);
    } catch (error) {
      if (entry.request.signal.aborted) return;
      entry.failed = true;
      console.error(error);
    } finally {
      if (!entry.request.signal.aborted) settle();
    }
  }

  function draw(width: number, height: number, scale: number, fitted: boolean) {
    // Bound terrain requests by visible cells, including on ultrawide displays.
    const across = Math.max(width, height) / (scale * tile);
    const step =
      across <= 256 ? 1 : across <= 512 ? 2 : across <= 2048 ? 8 : across <= 8192 ? 32 : 64;
    const span = (step === 1 ? size : 128 * step) * tile;
    const limit = extent / span;
    const stop = planet ? 2 * limit : limit;
    const wrap = planet && !fitted && width < circumference * scale;
    const keyAt = (x: number, y: number) => `${step}:${x},${y}`;
    const column = (x: number) => Math.floor((x - scene.x) / (scale * span));
    const row = (y: number) => Math.floor((y - scene.y) / (scale * span));
    const resolution = across <= 80 ? tile : unit;
    const pad = step === 1 ? 2 * scale * tile : 0;
    const left = column(-pad);
    const top = row(-pad);
    const right = column(width + pad);
    const bottom = row(height + pad);
    const bounds = [step, resolution, left, top, right, bottom, wrap].join();
    if (previous !== bounds) {
      previous = bounds;
      surveyKey.hidden = step < 32;
      // Keep one painted scale underneath incoming tiles, even through a fast pinch.
      const retain = step !== currentStep && !backdrop.size;
      currentStep = step;
      const visible = new Set<string>();
      for (let y = Math.max(-limit, top); y <= Math.min(limit - 1, bottom); y++) {
        const first = wrap ? left : Math.max(-stop, left);
        const last = wrap ? right : Math.min(stop - 1, right);
        for (let x = first; x <= last; x++) {
          const key = keyAt(x, y);
          visible.add(key);
          if (regions.has(key)) continue;
          const cached = backdrop.get(key) ?? recent.get(key);
          if (cached?.sprite) {
            backdrop.delete(key);
            recent.delete(key);
            regions.set(key, cached);
            layer.addChild(cached.sprite);
            join(cached);
            reused++;
          } else void load(key, x, y, step, span);
        }
      }
      for (const [key, entry] of regions) {
        if (visible.has(key)) {
          if (
            entry.detail &&
            (entry.painted !== season || entry.sprite?.texture.width !== size * resolution)
          )
            repaint.add(entry);
          continue;
        }
        if (retain && entry.sprite) {
          repaint.delete(entry);
          backdrop.set(key, entry);
        } else retire(key, entry);
        regions.delete(key);
      }
      settle();
    }
    // Coalesce arriving neighbors, zoom changes and seasonal repaints per frame.
    let remaining = 4;
    for (const entry of repaint) {
      repaint.delete(entry);
      if (!entry.detail) continue;
      const texture = pixelTexture(
        paint(entry.detail, seed, period, season, trees, standing, resolution),
      );
      if (entry.sprite) {
        const old = entry.sprite.texture;
        entry.sprite.texture = texture;
        old.destroy(true);
      } else {
        entry.sprite = layer.addChild(new Sprite(texture));
        entry.sprite.position.set(entry.detail.x * span, entry.detail.y * span);
      }
      entry.sprite.scale.set(tile / resolution);
      entry.painted = season;
      if (--remaining === 0) break;
    }
    if (remaining < 4) settle();
    const point = cursor ?? { x: width / 2, y: height / 2 };
    const x = Math.floor((point.x - scene.x) / (scale * tile));
    const y = Math.floor((point.y - scene.y) / (scale * tile));
    const rx = column(point.x);
    const ry = row(point.y);
    const region = regions.get(keyAt(rx, ry));
    const sample = (cell: number, chunk: number) =>
      Math.floor((cell - (chunk * span) / tile) / step);
    const i = sample(x, rx);
    const j = sample(y, ry);
    const code = region?.rows?.[j]?.[i];
    let label = region?.failed ? "Region unavailable" : "Frontier";
    if (code && region?.rows) {
      label =
        !planet && step >= 32
          ? `${forests(region.rows, i, j)} of ${survey * survey} samples forested`
          : `${step > 1 ? "Sample · " : ""}${colors[code][3]}`;
    }
    const outside = (!wrap && (rx < -stop || rx >= stop)) || ry < -limit || ry >= limit;
    const east = planet ? longitude(x, circumference / tile) : x;
    const text = outside
      ? planet
        ? "Beyond the map"
        : "Beyond the frontier"
      : `${label}  ·  ${east}, ${y}`;
    if (note.textContent !== text) note.textContent = text;
  }

  // Only fine terrain has individual river and woodland cells.
  function groundAt(x: number, y: number) {
    if (currentStep !== 1) return;
    const rx = Math.floor(x / size);
    const ry = Math.floor(y / size);
    return regions.get(`1:${rx},${ry}`)?.rows?.[y - ry * size]?.[x - rx * size];
  }
  return Object.assign(draw, { setSeason, groundAt });
}
