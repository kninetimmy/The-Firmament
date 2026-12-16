import { Container, Sprite, Texture } from "pixi.js";
import { sapling, surface, tile, timberTree } from "./art";
import { type Cell, element } from "./model";

const size = 32;
export const extent = 512 * size * tile;
export const circumference = 4 * extent;
export const longitude = (x: number, period = circumference) =>
  x - Math.floor(x / period + 0.5) * period;

// Region codes are part of frontier-1. Decorative pixels never feed the simulation.
const colors: Record<string, [string, string, string, string]> = {
  ".": ["#a7bb70", "#71984f", "#cad675", "Alder Vale"],
  "=": ["#b6cfaa", "#779687", "#d7dbb4", "River ford"],
  "~": ["#318d94", "#296f82", "#8fcfb0", "River"],
  g: ["#b4ba70", "#889b55", "#e3d678", "Grassland · Mild"],
  f: ["#70965f", "#285d44", "#8ebf58", "Woodland · Mild"],
  p: ["#789982", "#234f49", "#73ac78", "Pine forest · Cool"],
  r: ["#a1a998", "#6a7973", "#d9dbbf", "Uplands · Cold"],
  d: ["#d99757", "#ad6744", "#f5c678", "Badlands · Hot"],
  s: ["#c5b75e", "#937437", "#ecdb84", "Scrub · Hot"],
  m: ["#7eaa82", "#3d8270", "#b3cf75", "River marsh"],
  O: ["#214461", "#183957", "#315874", "Open ocean · Salt"],
  o: ["#347588", "#265c77", "#519999", "Coastal sea · Salt"],
  l: ["#55baba", "#337e91", "#a2ebdb", "Lake · Fresh"],
  w: ["#83e4d2", "#389c98", "#d5f8e7", "Spring · Fresh"],
  b: ["#e1cb94", "#bf986d", "#f4dda2", "Shore"],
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
      g.fillStyle = colors[row[x]][0];
      g.fillRect(x, y, 1, 1);
    }
  });
  return g.canvas;
}

function paint(rows: string[], x: number, y: number, trees: HTMLCanvasElement[], stems?: number[]) {
  const canvas = document.createElement("canvas");
  const unit = 12;
  canvas.width = canvas.height = size * unit;
  const g = canvas.getContext("2d");
  if (!g) throw new Error("Cannot draw the frontier.");
  g.imageSmoothingEnabled = false;
  let pattern = Math.imul(x, 7919) ^ Math.imul(y, 104729);
  const forest: [HTMLCanvasElement, number, number, number][] = [];
  const rand = (n: number) => {
    pattern = (Math.imul(pattern, 1664525) + 1013904223) >>> 0;
    return Math.floor((pattern / 4294967296) * n);
  };
  const rect = (color: string, x: number, y: number, w: number, h: number) => {
    g.fillStyle = color;
    g.fillRect(x, y, w, h);
  };
  for (let j = 0; j < size; j++) {
    for (let i = 0; i < size; i++) {
      const code = rows[j][i];
      const [base, shade, light] = colors[code];
      const left = i * unit;
      const top = j * unit;
      rect(base, left, top, unit, unit);
      for (let k = 0; k < 4; k++)
        rect(rand(2) ? shade : light, left + rand(10), top + rand(12), 1 + rand(3), 1);
      const cx = left + 4 + rand(5);
      const cy = top + 7 + rand(4);
      if ((code === "p" || code === "f") && rand(5)) {
        const count = 1 + rand(2);
        for (let k = 0; k < count; k++) {
          const kind = code === "p" ? (rand(5) ? 0 : 2) : 1 + rand(2);
          forest.push([trees[kind], left + rand(unit), top + rand(unit), 11 + rand(12)]);
        }
      } else if (code === "h" || ((code === "r" || code === "d") && !rand(3))) {
        rect(shade, cx - 4, cy - 2, 9, 3);
        rect(shade, cx - 2, cy - 4, 5, 3);
        rect(light, cx - 3, cy - 3, 4, 2);
        rect(light, cx - 1, cy - 5, 3, 2);
      } else if (code === "w") {
        rect(shade, cx - 3, cy - 2, 6, 2);
        rect(light, cx - 2, cy - 3, 4, 1);
      } else if (code === "m" || (code === "s" && !rand(2))) {
        rect(shade, cx - 3, cy, 6, 1);
        rect("#597146", cx - 1, cy - 4, 1, 4);
        rect("#597146", cx + 1, cy - 3, 1, 3);
        rect(light, cx - 2, cy - 2, 1, 2);
      }
    }
  }
  // Let the canopies overlap the next tile, just like the trees around home.
  for (const [tree, cx, cy, h] of forest.sort((a, b) => a[2] - b[2])) {
    const w = Math.round(h * 0.82);
    g.drawImage(tree, cx - Math.floor(w / 2), cy - h + 2, w, h);
  }
  if (stems?.length) {
    const stem = timberTree(false);
    for (const i of stems) g.drawImage(stem, (i % size) * unit, Math.floor(i / size) * unit);
  }
  return canvas;
}

type Region = { request: AbortController; rows?: string[]; sprite?: Sprite; failed?: boolean };

export function openFrontier(scene: Container, planet: boolean, timber: boolean) {
  const layer = scene.addChild(new Container());
  const trees = [0, 1, 2].map(sapling);
  const regions = new Map<string, Region>();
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
      const canvas =
        step === 1 ? paint(rows, column, y, trees, stems) : overview(rows, !planet && step >= 32);
      const texture = Texture.from(canvas);
      texture.source.scaleMode = "nearest";
      entry.sprite = layer.addChild(new Sprite(texture));
      entry.sprite.scale.set(span / canvas.width);
      entry.sprite.position.set(x * span, y * span);
      entry.rows = rows;
    } catch (error) {
      if (entry.request.signal.aborted) return;
      entry.failed = true;
      console.error(error);
    }
  }

  return (width: number, height: number, scale: number, fitted: boolean) => {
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
    const bounds = [step, column(0), row(0), column(width), row(height), wrap].join();
    if (previous !== bounds) {
      previous = bounds;
      surveyKey.hidden = step < 32;
      const visible = new Set<string>();
      for (let y = Math.max(-limit, row(0)); y <= Math.min(limit - 1, row(height)); y++) {
        const first = wrap ? column(0) : Math.max(-stop, column(0));
        const last = wrap ? column(width) : Math.min(stop - 1, column(width));
        for (let x = first; x <= last; x++) {
          const key = keyAt(x, y);
          visible.add(key);
          if (!regions.has(key)) void load(key, x, y, step, span);
        }
      }
      for (const [key, entry] of regions) {
        if (visible.has(key)) continue;
        entry.request.abort();
        entry.sprite?.destroy({ texture: true, textureSource: true });
        regions.delete(key);
      }
    }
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
  };
}
