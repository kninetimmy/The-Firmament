import { Container, Sprite, Texture } from "pixi.js";
import { sapling, tile } from "./art";
import { type Cell, element } from "./model";

const size = 32;
const span = size * tile;
const limit = 512;
export const extent = limit * span;

// Region codes are part of frontier-1. Decorative pixels never feed the simulation.
const colors: Record<string, [string, string, string, string]> = {
  ".": ["#9cbf62", "#71984f", "#cad675", "Alder Vale"],
  "=": ["#bad7af", "#779687", "#d7dbb4", "River ford"],
  "~": ["#369caa", "#278595", "#81d6c3", "River"],
  g: ["#aabb60", "#899e46", "#e3d678", "Grassland · Mild"],
  f: ["#679657", "#285d44", "#8ebf58", "Woodland · Mild"],
  p: ["#739876", "#234f49", "#73ac78", "Pine forest · Cool"],
  r: ["#a1a998", "#6a7973", "#d9dbbf", "Uplands · Cold"],
  d: ["#d99757", "#ad6744", "#f5c678", "Badlands · Hot"],
  s: ["#c5b75e", "#937437", "#ecdb84", "Scrub · Hot"],
  m: ["#72aa80", "#3d8270", "#b3cf75", "River marsh"],
};

function paint(rows: string[], x: number, y: number, trees: HTMLCanvasElement[]) {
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
      } else if ((code === "r" || code === "d") && !rand(3)) {
        rect(shade, cx - 4, cy - 2, 9, 3);
        rect(shade, cx - 2, cy - 4, 5, 3);
        rect(light, cx - 3, cy - 3, 4, 2);
        rect(light, cx - 1, cy - 5, 3, 2);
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
  const texture = Texture.from(canvas);
  texture.source.scaleMode = "nearest";
  const sprite = new Sprite(texture);
  sprite.scale.set(tile / unit);
  sprite.position.set(x * span, y * span);
  return sprite;
}

type Region = { request: AbortController; rows?: string[]; sprite?: Sprite; failed?: boolean };

export function openFrontier(scene: Container) {
  const layer = scene.addChild(new Container());
  const trees = [0, 1, 2].map(sapling);
  const regions = new Map<string, Region>();
  const note = element("terrain-note");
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

  async function load(key: string, x: number, y: number) {
    const entry: Region = { request: new AbortController() };
    regions.set(key, entry);
    try {
      const response = await fetch(`/api/regions/${x}/${y}`, { signal: entry.request.signal });
      if (!response.ok) throw new Error(`Region ${key}: ${response.status}`);
      const rows: string[] = await response.json();
      if (entry.request.signal.aborted) return;
      entry.sprite = layer.addChild(paint(rows, x, y, trees));
      entry.rows = rows;
    } catch (error) {
      if (entry.request.signal.aborted) return;
      entry.failed = true;
      console.error(error);
    }
  }

  return (width: number, height: number, scale: number) => {
    const column = (x: number) => Math.floor((x - scene.x) / (scale * span));
    const row = (y: number) => Math.floor((y - scene.y) / (scale * span));
    const bounds = [column(0), row(0), column(width), row(height)].join();
    if (previous !== bounds) {
      previous = bounds;
      const visible = new Set<string>();
      for (let y = Math.max(-limit, row(0)); y <= Math.min(limit - 1, row(height)); y++) {
        for (let x = Math.max(-limit, column(0)); x <= Math.min(limit - 1, column(width)); x++) {
          const key = `${x},${y}`;
          visible.add(key);
          if (!regions.has(key)) void load(key, x, y);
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
    const rx = Math.floor(x / size);
    const ry = Math.floor(y / size);
    const region = regions.get(`${rx},${ry}`);
    const code = region?.rows?.[y - ry * size][x - rx * size];
    const label = code ? colors[code][3] : region?.failed ? "Region unavailable" : "Frontier";
    const text = `${label}  ·  ${x}, ${y}`;
    if (note.textContent !== text) note.textContent = text;
  };
}
