import { Container, Sprite } from "pixi.js";
import { sapling, surface, tile } from "./art";
import { atlas } from "./atlas";
import { openForest } from "./forest";
import { wash } from "./grove";
import type { Monitor } from "./metrics";
import { type Cell, element, type World } from "./model";
import { pixelTexture } from "./pixel-texture";
import { relief, type TreeSite, treeSites, washGround, water, woodland } from "./terrain";
import {
  grain,
  growingSeason,
  growth,
  meadowPlant,
  plant,
  vegetation,
  woodlandFloor,
  wrap,
} from "./vegetation";

const size = 32;
export const extent = 512 * size * tile;
export const circumference = 4 * extent;
export const longitude = (x: number, period = circumference) => wrap(x, period);

// Region codes are part of frontier-1. Decorative pixels never feed the simulation.
const colors: Record<string, [string, string, string, string]> = {
  ".": ["#a7bb70", "#71984f", "#cad675", "Alder Vale"],
  "=": ["#b6cfaa", "#779687", "#d7dbb4", "River ford"],
  "~": ["#126da4", "#216780", "#85d1bc", "River"],
  g: ["#dce0a5", "#889b55", "#e3d678", "Grassland · Mild"],
  f: ["#89b367", "#395f44", "#99c467", "Woodland · Mild"],
  p: ["#a2bf91", "#234f49", "#73ac78", "Pine forest · Cool"],
  r: ["#c4c2ab", "#6a7973", "#d9dbbf", "Uplands · Cold"],
  d: ["#eab276", "#ad6744", "#f5c678", "Badlands · Hot"],
  s: ["#e3ce89", "#937437", "#ecdb84", "Scrub · Hot"],
  m: ["#a7ce9d", "#3d8270", "#b3cf75", "River marsh"],
  O: ["#153771", "#183957", "#315874", "Open ocean · Salt"],
  o: ["#185c96", "#205e78", "#66beb4", "Coastal sea · Salt"],
  l: ["#178fae", "#337e91", "#a2ebdb", "Lake · Fresh"],
  w: ["#6cdcc3", "#389c98", "#d5f8e7", "Spring · Fresh"],
  b: ["#f4dfb4", "#bb9461", "#ffe7b5", "Shore"],
  h: ["#c29b7c", "#735e58", "#f6ebcf", "Mountain ridge"],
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
const coast: [string, string, string, string] = ["#ad8b64", "#b8a076", "#f3e0ab", "#b8a076"];
const brush: [string, string, string, string] = ["#8b7846", "#9c9654", "#ddc778", "#b39967"];
const damp: [string, string, string, string] = ["#456f54", "#749569", "#bdcb83", "#aa8555"];

type Survey = { rows: string[]; stems?: Set<number> };
type Detail = {
  center: Survey;
  neighbors: Map<number, Survey>;
  step: number;
  x: number;
  column: number;
  y: number;
};

function sampleAt({ center, neighbors }: Detail) {
  const size = center.rows.length;
  return (i: number, j: number, trunks = false) => {
    const dx = Math.floor(i / size);
    const dy = Math.floor(j / size);
    const sample = dx || dy ? neighbors.get(dx + dy * 3) : center;
    const row = j - dy * size;
    const col = i - dx * size;
    if (trunks && sample?.stems?.has(row * size + col)) return "timber";
    return sample?.rows[row][col];
  };
}

function paint(
  detail: Detail,
  seed: number,
  period: number,
  season: NonNullable<World["season"]>,
  trees: HTMLCanvasElement[],
  resolution: number,
) {
  const {
    column,
    y,
    center: { rows },
  } = detail;
  const g = surface(size * resolution, size * resolution);
  let pattern = seed ^ Math.imul(column, 7919) ^ Math.imul(y, 104729);
  const rand = (n: number) => {
    pattern = (Math.imul(pattern, 1664525) + 1013904223) >>> 0;
    return Math.floor((pattern / 4294967296) * n);
  };
  const ground = sampleAt(detail);
  const left = column * size;
  const top = y * size;
  const { meadow, grass } = vegetation(season);
  const woods = woodlandFloor(season);
  washGround(g, size, resolution, left, top, (i, j) => {
    const code =
      ground(i, j) ?? rows[Math.min(size - 1, Math.max(0, j))][Math.min(size - 1, Math.max(0, i))];
    const density = growth(seed, left + i, top + j, period);
    const wet = water.includes(code);
    const color =
      code === "f"
        ? woods
        : code === "p" && season === "Winter"
          ? "#c6dcd9"
          : code === "g" || code === "."
            ? meadow[0]
            : colors[code][0];
    return { color, wet, shade: (density - 0.5) * (wet ? 36 : 42) };
  });
  g.scale(resolution / tile, resolution / tile);
  // Short flecks of ink and light follow the surface rather than tile edges.
  for (let j = 0; j < size; j++) {
    for (let i = 0; i < size; i++) {
      const code = rows[j][i];
      const mark = grain(seed, left + i, top + j);
      const cx = i * tile + 5 + rand(15);
      const cy = j * tile + 7 + rand(13);
      if (water.includes(code)) {
        if (code === "=") {
          for (let k = 0; k < 3; k++) {
            const x = i * tile + 4 + k * 8;
            const y = j * tile + 11 + (k % 2) * 3;
            wash(g, "#534844", x, y, 3.5, 2.3);
            wash(g, "#ffe3ad", x - 0.4, y - 0.7, 2.8, 1.4);
          }
        } else if (code === "w") {
          wash(g, "#2c978a", cx, cy, 5, 3);
          wash(g, "#b7f2db", cx, cy, 4, 2);
          wash(g, "#3f9ea2", cx, cy, 3, 1);
        } else {
          // Thin, staggered strokes follow the current in open water.
          for (let k = 0; k < 3; k++) {
            const x = i * tile + 4 + rand(16);
            const y = j * tile + 4 + rand(16);
            const span = 1.5 + rand(4);
            g.beginPath();
            g.moveTo(x - span, y);
            g.quadraticCurveTo(x, y + 1.5, x + span, y - 0.5);
            g.lineWidth = k === 0 ? 0.62 : 0.42;
            g.strokeStyle =
              k === 0 && mark < 0.22 ? "#e5fff5cc" : k === 2 ? "#71efe967" : "#09295d55";
            g.stroke();
          }
        }
      } else if (code === "h" || ((code === "r" || code === "d") && mark < 0.32)) {
        const rise = 5 + 6 * mark;
        g.beginPath();
        g.moveTo(cx - 7, cy + 3);
        g.lineTo(cx, cy - rise);
        g.lineTo(cx + 8, cy + 3);
        g.fillStyle = "#f6ddad";
        g.fill();
        g.strokeStyle = "#684f48";
        g.lineWidth = 0.85;
        g.stroke();
        for (let h = 1; h <= 6; h++) {
          const v = cy - rise + (h * (rise + 3)) / 7;
          g.fillStyle = "#835245";
          g.fillRect(cx, v, h, 0.6);
        }
      } else if (code === "b") {
        wash(g, "#ac704555", cx, cy, 1.8, 0.48);
        wash(g, "#fff4cb", cx - 1, cy - 0.7, 1.4, 0.5);
        if (mark > 0.92) plant(g, "wrack", cx, cy, coast);
      } else if (code === "m" && mark < 0.6) {
        plant(g, "reeds", cx, cy, season === "Winter" ? grass : damp);
      } else if ((code === "s" || code === "d") && mark > 0.67) {
        plant(g, mark > 0.81 ? "heather" : "grass", cx, cy, brush);
      } else if (".gfp".includes(code) && mark < 0.29) {
        const density = growth(seed, left + i, top + j, period);
        plant(g, "fp".includes(code) ? "fern" : meadowPlant(season, density), cx, cy, grass);
      }
    }
  }
  if (trees.length) {
    g.imageSmoothingQuality = "high";
    woodland(g, ground, size, column, y, seed, period, trees);
  }
  return g.canvas;
}

type Region = {
  request: AbortController;
  rows?: string[];
  detail?: Detail;
  grove?: TreeSite[];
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
  density = 1,
) {
  const layer = scene.addChild(new Container());
  const period = planet ? circumference / tile : 0;
  let season = growingSeason(undefined);
  const ruins = timber ? scene.addChild(new Container()) : undefined;
  const forest = timber ? openForest(scene, period) : undefined;
  const treesForSeason = () => (timber ? [] : [0, 1, 2, 3].map((kind) => sapling(kind, season)));
  let trees = treesForSeason();
  let revision = 0;
  const empty = new Set<string>();
  const regions = new Map<string, Region>();
  const backdrop = new Map<string, Region>();
  let blending = false;
  let opacity = 1;
  const recent = new Map<string, Region>();
  let currentStep = 0;
  let lastScale = 0;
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
    trees = treesForSeason();
    for (const entry of regions.values()) {
      if (!entry.sprite || !entry.detail || entry.detail.step > 8) continue;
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
    // Charge larger close-ups against the same cache budget in pixels.
    let budget = 24;
    for (const [oldest, cached] of Array.from(recent).reverse()) {
      budget -= Math.max(1, ((cached.sprite?.texture.width ?? 0) / (size * unit)) ** 2);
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
    if (!backdrop.size || pending) return;
    if (failed) {
      // Keep the previous survey under gaps. Successful sheets and the
      // "Region unavailable" readout still need to come through.
      blending = false;
      opacity = 0;
      for (const { sprite } of backdrop.values()) {
        if (!sprite) continue;
        sprite.zIndex = -1;
        sprite.alpha = 1;
      }
    } else if (planet) blending = true;
    else {
      for (const [key, entry] of backdrop) retire(key, entry);
      backdrop.clear();
    }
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
        const other = regions.get(`${detail.step}:${detail.x + dx},${detail.y + dy}`);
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
      if (step === 1 || planet) {
        const center = { rows, stems: stems && new Set(stems) };
        entry.detail = { center, x, column, y, step, neighbors: new Map() };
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

  function draw(
    width: number,
    height: number,
    scale: number,
    fitted: boolean,
    cleared: ReadonlySet<string> = empty,
    reducedMotion = false,
  ) {
    // Bound terrain requests by visible cells, including on ultrawide displays.
    const across = Math.max(width, height) / (scale * tile);
    // Survey before a sample fills a large block of screen. Cap the number of
    // sheets along the longer edge for high-density and ultrawide displays.
    const samples = planet ? Math.min(640, Math.max(320, Math.max(width, height) / 1.8)) : 256;
    const step =
      across <= 256
        ? 1
        : across <= 2 * samples
          ? 2
          : across <= 8 * samples
            ? 8
            : across <= 32 * samples
              ? 32
              : 64;
    const span = (step === 1 ? size : 128 * step) * tile;
    const limit = extent / span;
    const stop = planet ? 2 * limit : limit;
    const wrap = planet && !fitted && width < circumference * scale;
    const keyAt = (x: number, y: number) => `${step}:${x},${y}`;
    const column = (x: number) => Math.floor((x - scene.x) / (scale * span));
    const row = (y: number) => Math.floor((y - scene.y) / (scale * span));
    const moving = lastScale !== scale;
    lastScale = scale;
    const resolution =
      step === 1
        ? across <= 28
          ? 36
          : across <= 80
            ? tile
            : unit
        : moving
          ? 2
          : Math.min(6, 2 * Math.ceil((density * scale * tile * step) / 2.7));
    const pad = step === 1 ? Math.max(2, Math.min(24, across / 8)) * scale * tile : 0;
    const left = column(-pad);
    const top = row(-pad);
    const right = column(width + pad);
    const bottom = row(height + pad);
    const bounds = [step, resolution, left, top, right, bottom, wrap].join();
    if (previous !== bounds) {
      previous = bounds;
      revision++;
      surveyKey.hidden = step < 32;
      // Keep one painted scale underneath incoming tiles, even through a fast pinch.
      const retain = step !== currentStep && !backdrop.size;
      if (retain) opacity = 1;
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
            cached.sprite.alpha = 1;
            cached.sprite.zIndex = 0;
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
            (entry.painted === undefined ||
              (step <= 8 && entry.painted !== season) ||
              ((!moving || step === 1) &&
                entry.sprite?.texture.width !== entry.detail.center.rows.length * resolution))
          )
            repaint.add(entry);
          continue;
        }
        if (retain && entry.sprite) {
          repaint.delete(entry);
          entry.sprite.zIndex = 1;
          backdrop.set(key, entry);
        } else retire(key, entry);
        regions.delete(key);
      }
      settle();
    }
    // Bring in new surveys during a pinch. Save the expensive redraws
    // for the scale the viewer settles on.
    const budget = step === 1 ? 4 : !moving && resolution <= 2 ? 3 : 1;
    let remaining = budget;
    // Fill the exposed edge of a pan before touching up the joins behind it.
    const queue = [...repaint].sort((a, b) => Number(!!a.sprite) - Number(!!b.sprite));
    for (const entry of queue) {
      if (moving && step > 1 && entry.sprite) continue;
      repaint.delete(entry);
      if (!entry.detail) continue;
      const { detail } = entry;
      const side = detail.center.rows.length;
      const texture = pixelTexture(
        step === 1
          ? paint(detail, seed, period, season, trees, resolution)
          : atlas(
              detail.center.rows,
              colors,
              resolution,
              detail.column * side,
              detail.y * side,
              step,
              seed,
              period / step,
              season,
              sampleAt(detail),
            ),
      );
      if (forest && step === 1) {
        entry.grove = treeSites(sampleAt(detail), size, detail.column, detail.y, seed, period);
        for (const root of entry.grove) {
          root[1] += detail.x * span;
          root[2] += detail.y * span;
        }
        revision++;
      }
      if (entry.sprite) {
        const old = entry.sprite.texture;
        entry.sprite.texture = texture;
        old.destroy(true);
      } else {
        entry.sprite = layer.addChild(new Sprite(texture));
        entry.sprite.position.set(entry.detail.x * span, entry.detail.y * span);
      }
      entry.sprite.scale.set(span / texture.width);
      entry.painted = season;
      if (--remaining === 0) break;
    }
    if (remaining < budget) settle();
    // The previous survey covers the incoming sheets until they can be
    // revealed together. A rapid reversal can reuse either set immediately.
    if (blending) {
      opacity = reducedMotion ? 0 : Math.max(0, opacity - 0.25);
      for (const [key, entry] of backdrop) {
        if (entry.sprite) entry.sprite.alpha = opacity;
        if (!opacity) retire(key, entry);
      }
      if (!opacity || !backdrop.size) {
        backdrop.clear();
        blending = false;
      }
    }
    forest?.(
      width,
      height,
      step === 1 ? scale : 0,
      season,
      cleared,
      revision,
      groves(),
      backdrop.size ? 1 - opacity : 1,
    );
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

  function* groves() {
    for (const entry of regions.values()) if (entry.grove) yield entry.grove;
  }

  // Only fine terrain has individual river and woodland cells.
  function groundAt(x: number, y: number) {
    if (currentStep !== 1) return;
    const rx = Math.floor(x / size);
    const ry = Math.floor(y / size);
    return regions.get(`1:${rx},${ry}`)?.rows?.[y - ry * size]?.[x - rx * size];
  }
  return Object.assign(draw, { setSeason, groundAt, ruins });
}
