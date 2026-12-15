import type { World } from "./model";

export const tile = 24;
export const margin = 6 * tile;
type Brush = CanvasRenderingContext2D;

function surface(width: number, height: number) {
  const canvas = document.createElement("canvas");
  canvas.width = width;
  canvas.height = height;
  const brush = canvas.getContext("2d");
  if (!brush) throw new Error("Cannot paint the valley.");
  return brush;
}

function block(g: Brush, color: string, x: number, y: number, w = 1, h = 1) {
  g.fillStyle = color;
  g.fillRect(Math.round(x), Math.round(y), w, h);
}

// Horizontal runs keep the outlines stepped at every zoom level.
function oval(g: Brush, color: string, x: number, y: number, rx: number, ry: number) {
  for (let i = -ry; i <= ry; i++) {
    const half = Math.round(rx * Math.sqrt(1 - (i / (ry + 0.4)) ** 2));
    block(g, color, x - half, y + i, 2 * half + 1);
  }
}

function crown(g: Brush, x: number, y: number, size: number, warm: boolean) {
  const [shade, mid, light, tip] = warm
    ? ["#435e38", "#77933e", "#aec34b", "#d2d96c"]
    : ["#204f42", "#37734c", "#629d44", "#9cc554"];
  oval(g, shade, x, y, size, size - 1);
  oval(g, mid, x, y - 2, size - 1, size - 2);
  oval(g, light, x - 2, y - 4, size - 3, size - 4);
  block(g, tip, x - 4, y - size + 1, 4, 2);
  block(g, tip, x - 5, y - size + 3, 2);
  block(g, mid, x + 2, y - 3, 2, 2);
  block(g, light, x + size - 3, y, 2);
}

function tree(g: Brush, x: number, y: number, kind: number) {
  oval(g, "#294f3645", x + 4, y + 2, 14, 5);
  block(g, "#513e2b", x - 2, y - 12, 5, 14);
  block(g, "#946138", x - 1, y - 9, 2, 10);
  block(g, "#67492b", x - 4, y, 9, 2);
  if (kind === 0) {
    for (let layer = 0; layer < 3; layer++) {
      const top = y - 21 - layer * 7;
      for (let i = 0; i < 15; i++) {
        const w = Math.floor((i * (10 - layer * 2)) / 14);
        block(g, "#194f43", x - w, top + i, 2 * w + 1);
        if (i < 12) block(g, "#307754", x - w, top + i, w + 2);
        if (i % 5 < 3) block(g, "#75a955", x - w, top + i, 2);
      }
    }
  } else {
    crown(g, x + 1, y - 15, 12, kind === 1);
    crown(g, x - 7, y - 13, 7, kind === 1);
    crown(g, x + 8, y - 14, 7, kind === 1);
    crown(g, x, y - 23, 9, kind === 1);
  }
}

export function sapling(kind: number) {
  const g = surface(36, 44);
  tree(g, 18, 37, kind);
  return g.canvas;
}

function stone(g: Brush, x: number, y: number) {
  oval(g, "#54684e", x, y, 5, 3);
  oval(g, "#909883", x, y - 2, 4, 3);
  block(g, "#d4cda4", x - 3, y - 4, 5, 2);
  block(g, "#b8bc98", x - 4, y - 2, 3);
}

export function landscape(world: World) {
  const width = world.terrain[0].length * tile;
  const height = world.terrain.length * tile;
  const g = surface(width + 2 * margin, height + 2 * margin);
  g.translate(margin, margin);
  const frontier = world.rules === "frontier-1";
  if (frontier) {
    g.save();
    g.beginPath();
    g.roundRect(0, 0, width, height, 64);
    g.clip();
  }
  let pattern = world.seed;
  const rand = (max: number) => {
    pattern = (Math.imul(1664525, pattern) + 1013904223) >>> 0;
    return Math.floor((pattern / 4294967296) * max);
  };

  block(g, "#9cbf62", -margin, -margin, g.canvas.width, g.canvas.height);
  for (let i = 0; i < 760; i++) {
    const x = rand(g.canvas.width) - margin;
    const y = rand(g.canvas.height) - margin;
    const tint = ["#d8dc7044", "#67985544", "#97b44966", "#c8cf6566"][rand(4)];
    oval(g, tint, x, y, 15 + rand(32), 8 + rand(15));
  }
  for (let i = 0; i < 12500; i++) {
    const x = rand(g.canvas.width) - margin;
    const y = rand(g.canvas.height) - margin;
    block(g, rand(2) ? "#bed26b" : "#81ab53", x, y, 1 + rand(4));
    if (i % 7 === 0) {
      block(g, "#668f42", x, y - 2, 1, 3);
      block(g, "#719c46", x + 2, y - 1, 1, 2);
      if (!rand(5)) block(g, rand(2) ? "#fff1b4" : "#ffbd52", x - 1, y - 3, 2, 2);
    }
  }

  // Round the corners visually, keeping every water cell and the shallow crossing legible.
  const banks = world.terrain.map((row) => row.search(/[~=]/) * tile);
  for (let y = -margin; y < height + margin; y++) {
    const row = Math.floor(y / tile);
    const bank = (r: number) => banks[Math.max(0, Math.min(banks.length - 1, r))];
    const shift = Math.floor((y + tile / 2) / tile);
    const bend = (y + tile / 2) / tile - shift;
    const x = Math.round(
      bank(shift - 1) * (1 - bend) + bank(shift) * bend + Math.sin(y * 0.15) * 2,
    );
    const w = 48 + Math.round(3 * Math.cos(y * 0.21));
    block(g, "#7ca353", x - 7, y, w + 14);
    block(g, "#cdb573", x - 4, y, w + 8);
    block(g, "#92714a", x - 2, y, w + 4);
    block(g, "#78cbb0", x, y, w);
    block(g, "#41a9a4", x + 2, y, w - 4);
    block(g, "#328fa0", x + 7 + rand(2), y, w - 15);
    block(g, "#2d8398", x + 14 + rand(4), y, w - 28);
    if (!rand(3)) block(g, "#8ad5c6", x + 5 + rand(w - 14), y, 2 + rand(7));
    if (!rand(6)) block(g, "#e0f3c7", x + rand(w - 4), y, 3);
    if (world.terrain[row]?.includes("=")) {
      block(g, "#8ebcab", x - 2, y, w + 4);
      block(g, "#bad7af", x + rand(w - 6), y, 5);
    }
  }
  for (let row = 0; row < banks.length; row++) {
    const x = banks[row];
    const y = row * tile + tile / 2;
    if (world.terrain[row].includes("=")) {
      for (let i = 0; i < 6; i++) stone(g, x + 8 * i + 3, y + (i % 2) * 3);
    } else {
      const edge = rand(2) ? x - 5 : x + 53;
      if (rand(2)) stone(g, edge, y + 2);
      for (let i = 0; i < 6; i++) {
        const rx = edge + rand(10) - 5;
        block(g, "#577d39", rx, y - 4, 1, 6 + rand(5));
        block(g, "#ae7236", rx, y - 7, 1, 4);
      }
    }
  }

  // Forest borders, clear ground in the familiar walking corridors, and a tree at each home.
  if (frontier) g.restore();
  for (let y = -margin; y < height + margin; y += 15) {
    for (let x = -margin; x < width + margin; x += 18) {
      const px = x + rand(13);
      const py = y + rand(13);
      const row = Math.min(banks.length - 1, Math.max(0, Math.floor(py / tile)));
      if (px > banks[row] - 20 && px < banks[row] + 68) continue;
      const border = Math.min(px, width - px, py, height - py);
      if (frontier && border < 16 * Math.sin(px / 38 + py / 41) - 5) continue;
      if (border < 36 || (border < 74 && rand(3)) || (py > 340 && rand(4))) {
        tree(g, px, py, rand(6));
      } else if (rand(10) === 0) {
        if (rand(2)) stone(g, px, py);
        else crown(g, px, py, 6, false);
      }
    }
  }
  for (const p of world.people) {
    const x = (p.home.x + 0.5) * tile;
    const y = (p.home.y + 0.5) * tile;
    oval(g, "#d0ba70", x, y, 17, 8);
    tree(g, x - 15, y - 5, 0);
    tree(g, x + 13, y - 6, 1);
  }
  return g.canvas;
}

export function food(id: number, full: boolean) {
  const g = surface(44, 44);
  if (id === 0) {
    oval(g, "#38643f66", 22, 36, 20, 5);
    crown(g, 13, 29, 9, false);
    crown(g, 30, 29, 10, false);
    crown(g, 21, 23, 10, false);
  } else {
    tree(g, 21, 37, 1);
  }
  if (full) {
    for (const [x, y] of [
      [12, 15],
      [22, 12],
      [30, 18],
      [18, 22],
      [27, 25],
      [10, 24],
    ]) {
      const cy = y + (id === 0 ? 6 : -3);
      oval(g, id === 0 ? "#902e37" : "#a46723", x, cy, 3, 3);
      oval(g, id === 0 ? "#ec4842" : "#ffbf32", x, cy - 1, 2, 2);
      block(g, "#fff3aa", x - 1, cy - 2, 2);
    }
  }
  return g.canvas;
}

export function figure(id: number, stride = false) {
  const g = surface(24, 24);
  const style = id % 4;
  const [hair, skin] = [
    ["#733921", "#ffcc89"],
    ["#302529", "#b87046"],
    ["#422633", "#e79d69"],
    ["#9e5732", "#f1bc80"],
  ][style];
  const [coat, fold] = [
    ["#e55531", "#a42d26"],
    ["#579aca", "#2f517e"],
    ["#bf81d4", "#713f8b"],
    ["#ffbb3c", "#ae6026"],
    ["#69c2b1", "#287265"],
    ["#f0e6ba", "#ac8757"],
    ["#e97796", "#943e5d"],
    ["#8282dc", "#404179"],
  ][(style + Math.floor(id / 4)) % 8];
  const ink = "#33282a";
  oval(g, "#263d3059", 12, 21, 8, 2);
  block(g, ink, 8, 17, 3, stride ? 4 : 5);
  block(g, ink, 13, 17, 3, stride ? 6 : 5);
  block(g, ink, 6, 11, 12, 8);
  block(g, fold, 7, 12, 10, 6);
  block(g, coat, 7, 12, 8, 5);
  block(g, "#ffe39a", 9, 12, 6, 2);
  block(g, skin, 6, 15, 2, 2);
  block(g, skin, 16, 15, 2, 2);
  oval(g, ink, 11, 7, 7, 6);
  oval(g, hair, 11, 7, 6, 5);
  block(g, skin, 8, 6, 9, 5);
  block(g, skin, 10, 11, 5);
  block(g, hair, 7, 5, 5, 3);
  block(g, hair, 12, 5, 4, 2);
  block(g, ink, 11, 8, 1, 2);
  block(g, ink, 15, 8, 1, 2);
  if (style === 0 || style === 2) {
    oval(g, hair, style === 0 ? 5 : 9, style === 0 ? 9 : 3, 3, 3);
    block(g, coat, 5, 5, 3, 2);
  }
  if (style === 1) block(g, hair, 9, 11, 7, 2);
  if (style === 3) block(g, "#ffe192", 5, 4, 14, 2);
  return g.canvas;
}
