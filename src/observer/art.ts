import type { World } from "./model";
import { grain, growth, meadowPlant, plant, vegetation } from "./vegetation";

export const tile = 24;
export const margin = 6 * tile;
type Brush = CanvasRenderingContext2D;

export function surface(width: number, height: number) {
  const canvas = document.createElement("canvas");
  canvas.width = width;
  canvas.height = height;
  const brush = canvas.getContext("2d");
  if (!brush) throw new Error("Cannot paint the valley.");
  return brush;
}

export function block(g: Brush, color: string, x: number, y: number, w = 1, h = 1) {
  g.fillStyle = color;
  g.fillRect(Math.round(x), Math.round(y), w, h);
}

// Horizontal runs keep the outlines stepped at every zoom level.
export function oval(g: Brush, color: string, x: number, y: number, rx: number, ry: number) {
  for (let i = -ry; i <= ry; i++) {
    const half = Math.round(rx * Math.sqrt(1 - (i / (ry + 0.4)) ** 2));
    block(g, color, x - half, y + i, 2 * half + 1);
  }
}

function crown(
  g: Brush,
  x: number,
  y: number,
  size: number,
  warm: boolean,
  season?: World["season"],
) {
  const [shade, mid, light, tip] = vegetation(season).leaves[warm ? 0 : 1];
  const ink = warm ? "#29382f" : "#193334";
  // Cut the sun-facing edge into fans, with a dark fold under each fan.
  for (let j = -size; j <= size; j++) {
    const half = Math.round(Math.sqrt((size + 0.3) ** 2 - j * j));
    const notch = (j + size) % 5 === 2;
    const left = x - half + Number(notch);
    const right = x + half - Number((j + size) % 4 === 0);
    block(g, ink, left, y + j, right - left + 1);
    if (j === -size || j === size) continue;
    block(g, shade, left + 1, y + j, right - left - 1);
    if (j > size - 3) continue;
    block(g, mid, left + 1, y + j, right - left - 2);
    if (j > size / 3) continue;
    const sun = Math.min(right - 2, x + Math.round(-0.5 * j) + ((j + size) % 3));
    block(g, light, left + 1, y + j, sun - left);
    if (j < 0 && !notch) block(g, tip, left + 1, y + j, j % 3 ? 2 : 3);
  }
  block(g, tip, x - 3, y - 3, 3);
  block(g, tip, x, y - 4, 2);
  block(g, mid, x - 2, y, 3);
  block(g, mid, x - 4, y - 1, 2);
  block(g, light, x - 3, y + 1, 3);
  block(g, shade, x - 3, y + 3, 2);
  block(g, shade, x, y + 2, 4);
  block(g, light, x + 1, y + 1, 2);
  block(g, light, x + 3, y, 2);
  block(g, mid, x + 3, y - 3, 2);
  if (size >= 8) {
    block(g, shade, x + 2, y + 5, 4);
    block(g, light, x + 3, y + 4, 2);
    block(g, light, x + 5, y + 3, 2);
    block(g, mid, x - 2, y - 6, 2);
    block(g, tip, x + 1, y - 6, 3);
    block(g, light, x - 5, y + 4, 2);
  }
}

function tree(g: Brush, x: number, y: number, kind: number, season?: World["season"]) {
  oval(g, "#243e3e36", x + 4, y + 2, 13, 4);
  oval(g, "#203a3a61", x + 2, y + 1, 9, 3);
  block(g, "#342d2c", x - 2, y - 14, 5, 16);
  block(g, "#8d5136", x - 1, y - 10, 2, 11);
  block(g, "#ce8b4c", x - 1, y - 5, 1, 4);
  block(g, "#392f2b", x - 4, y, 9, 2);
  block(g, "#ac663d", x - 3, y, 3);
  block(g, "#4c603e", x + 5, y - 1, 2);
  if (kind === 0) {
    const frost = season === "Winter";
    const light = frost ? "#99b8ad" : "#639958";
    const sun = frost ? "#e4ecdb" : "#b4c971";
    for (let layer = 0; layer < 4; layer++) {
      const top = y - 18 - layer * 6;
      const spread = 13 - layer * 3;
      const axis = x - (layer % 2);
      for (let i = 0; i < 13; i++) {
        const w = Math.round((i * spread) / 12);
        const fringe = i && i % 4 === 0 ? 2 : 0;
        block(g, "#173437", axis - w - fringe, top + i, 2 * w + fringe + 1);
        if (!i || i === 12) continue;
        block(g, "#245444", axis - w, top + i, 2 * w);
        block(g, "#397654", axis - w, top + i, w + 1);
        block(g, light, axis - w, top + i, Math.ceil(w / 2));
        if (i % 4 === 3) {
          block(g, sun, axis - w - 1, top + i, 3);
          block(g, light, axis + 1, top + i - 1, 2);
        }
      }
      for (let dx = -spread + 1; dx < spread - 1; dx += 5) {
        const drop = dx < 0 ? 2 : 1;
        block(g, "#173437", axis + dx, top + 11, 4, drop + 1);
        block(g, "#245444", axis + dx + 1, top + 10, 2, drop + 1);
        block(g, light, axis + dx, top + 10, 2);
        block(g, dx < 0 ? sun : light, axis + dx + 2, top + 9, 2);
      }
    }
  } else if ((kind === 1 || kind === 3) && season === "Winter") {
    const high = kind === 3 ? 5 : 0;
    block(g, "#423b36", x - 1, y - 29 - high, 3, 18 + high);
    block(g, "#a5815f", x - 1, y - 25 - high, 1, 15 + high);
    for (const side of [-1, 1]) {
      for (let i = 1; i <= 11 - high; i++) {
        const branch = x + side * i;
        const fork = y - 13 - i - (side === 1 ? 3 : 0);
        block(g, "#493d33", branch, fork, 2, 3);
        if (i < 7) block(g, "#524439", branch, fork - 8, 2, 2);
        if (i > 4) block(g, "#e5e6cd", branch, fork - 1, 2);
        if (i === 5 || i === 9) {
          block(g, "#524439", branch, fork - 5, 1, 6);
          block(g, "#f2ecd4", branch - 1, fork - 5, 2);
        }
      }
    }
  } else {
    const warm = kind !== 2;
    if (kind === 3) {
      crown(g, x, y - 15, 9, true, season);
      crown(g, x + 4, y - 19, 7, true, season);
      crown(g, x - 3, y - 23, 7, true, season);
      crown(g, x, y - 29, 6, true, season);
    } else {
      const lean = warm ? -1 : 1;
      crown(g, x, y - 15, 10, warm, season);
      crown(g, x + lean * 9, y - 13, 7, warm, season);
      crown(g, x - lean * 8, y - 17, 8, warm, season);
      crown(g, x + lean * 3, y - (warm ? 22 : 25), 9, warm, season);
      crown(g, x - lean, y - 15, 6, warm, season);
    }
    if (kind === 1 && season === "Spring") {
      for (const [dx, dy] of [
        [-10, -25],
        [-6, -23],
        [4, -17],
        [7, -20],
        [-11, -14],
      ]) {
        block(g, "#ffd1a0", x + dx, y + dy, 2, 2);
        block(g, "#fff1cf", x + dx - 1, y + dy, 2);
      }
    }
  }
}

export function sapling(kind: number, season?: World["season"]) {
  const g = surface(36, 44);
  tree(g, 18, 37, kind, season);
  return g.canvas;
}

function stone(g: Brush, x: number, y: number) {
  oval(g, "#415756", x, y, 5, 3);
  oval(g, "#889989", x, y - 2, 4, 3);
  block(g, "#e6d7ab", x - 3, y - 4, 5, 2);
  block(g, "#c9c59b", x - 4, y - 2, 3);
}

export function landscape(world: World) {
  const { season, seed } = world;
  const { meadow, grass } = vegetation(season);
  const width = world.terrain[0].length * tile;
  const height = world.terrain.length * tile;
  const g = surface(width + 2 * margin, height + 2 * margin);
  g.translate(margin, margin);
  const frontier = world.rules.startsWith("frontier-");
  if (frontier) {
    g.save();
    g.beginPath();
    g.roundRect(0, 0, width, height, 64);
    g.clip();
  }
  let pattern = seed;
  const rand = (max: number) => {
    pattern = (Math.imul(1664525, pattern) + 1013904223) >>> 0;
    return Math.floor((pattern / 4294967296) * max);
  };

  const banks = world.terrain.map((row) => row.search(/[~=]/) * tile);
  const bank = (r: number) => banks[Math.max(0, Math.min(banks.length - 1, r))];
  block(g, meadow[0], -margin, -margin, g.canvas.width, g.canvas.height);
  // Follow the banks with greener grazing ground; let broad patches of dry
  // grass and fern break up the open meadow without obscuring what is on it.
  for (let y = -margin; y < height + margin; y += 16) {
    for (let x = -margin; x < width + margin; x += 18) {
      const px = x + rand(15);
      const py = y + rand(13);
      const density = growth(seed, px / 16, py / 16);
      const damp = Math.abs(px - bank(Math.floor(py / tile)) - tile) < 95;
      const tint = damp || density > 0.68 ? meadow[1] : density < 0.36 ? meadow[2] : meadow[3];
      oval(g, `${tint}47`, px, py, 14 + rand(22), 5 + rand(12));
    }
  }
  for (let y = -margin; y < height + margin; y += 8) {
    for (let x = -margin; x < width + margin; x += 9) {
      const px = x + rand(8);
      const py = y + rand(7);
      const density = growth(seed, px / 16, py / 16);
      block(g, `${meadow[rand(2) ? 1 : 3]}80`, px, py, 1 + rand(4));
      if (grain(seed, x, y) < 0.08 + 0.32 * density ** 2) {
        plant(g, meadowPlant(season, density), px, py, grass);
      }
    }
  }

  // Round the corners visually, keeping every water cell and the shallow crossing legible.
  for (let y = -margin; y < height + margin; y++) {
    const row = Math.floor(y / tile);
    const shift = Math.floor((y + tile / 2) / tile);
    const bend = (y + tile / 2) / tile - shift;
    const x = Math.round(
      bank(shift - 1) * (1 - bend) + bank(shift) * bend + Math.sin(y * 0.15) * 2,
    );
    const w = 48 + Math.round(3 * Math.cos(y * 0.21));
    block(g, meadow[1], x - 7, y, w + 14);
    block(g, "#d8b879", x - 4, y, w + 8);
    block(g, "#895e46", x - 2, y, w + 4);
    block(g, "#8fcfb0", x, y, w);
    block(g, "#4cafa4", x + 2, y, w - 4);
    block(g, "#318d94", x + 7 + rand(2), y, w - 15);
    block(g, "#296f82", x + 14 + rand(4), y, w - 28);
    block(g, "#e8d59d", x - 3, y, 2);
    block(g, "#557147", x + w + 3, y, 2);
    if ((y & 7) < 5) block(g, "#c4e4bc", x + 1, y, 1);
    if ((y & 15) === 3) block(g, "#56b8ad", x + 18, y, 8);
    if (!rand(3)) block(g, "#a3e2c9", x + 5 + rand(w - 14), y, 2 + rand(7));
    if (!rand(6)) block(g, "#fcf4c9", x + rand(w - 4), y, 3);
    if (world.terrain[row]?.includes("=")) {
      block(g, "#87ae9b", x - 2, y, w + 4);
      block(g, "#b6cfaa", x + rand(w - 6), y, 5);
    }
  }
  for (let row = 0; row < banks.length; row++) {
    const x = banks[row];
    const y = row * tile + tile / 2;
    if (world.terrain[row].includes("=")) {
      for (let i = 0; i < 6; i++) stone(g, x + 8 * i + 3, y + (i % 2) * 3);
    } else {
      const edge = rand(2) ? x - 8 : x + 57;
      if (growth(seed, 5, row) > 0.47) {
        for (let i = 0; i < 5; i++) {
          plant(g, "reeds", edge + rand(7) - 3, y + rand(14) - 7, grass);
        }
      } else {
        stone(g, edge, y + 2);
        if (rand(2)) stone(g, edge + 3, y + 7);
      }
    }
  }

  // Keep overhanging forest crowns clear of the founding plots.
  const plots = world.shelters ? world.people.filter((p) => (p.bornAt ?? 0) <= 0) : [];
  if (frontier) g.restore();
  for (let y = -margin; y < height + margin; y += 15) {
    for (let x = -margin; x < width + margin; x += 18) {
      const px = x + rand(9);
      const py = y + rand(6);
      const row = Math.min(banks.length - 1, Math.max(0, Math.floor(py / tile)));
      if (px > banks[row] - 20 && px < banks[row] + 68) continue;
      const border = Math.min(px, width - px, py, height - py);
      if (frontier && border < 16 * Math.sin(px / 38 + py / 41) - 5) continue;
      const grove = growth(seed ^ 37871, px / 19, py / 19);
      if (border < 36 || (border < 74 && rand(3)) || (py > 340 && rand(4))) {
        const kind = grove < 0.43 ? (rand(6) ? 0 : 2) : grove < 0.64 ? 1 : 2;
        const obscures = plots.some(({ home }) => {
          const dy = py - (home.y + 0.5) * tile;
          return Math.abs(px - (home.x + 0.5) * tile) < 25 && dy > -20 && dy < 38;
        });
        if (!obscures) {
          const variation = grain(seed, px, py);
          const species = variation < 0.15 ? (kind + 1) % 3 : kind;
          tree(g, px, py, species, season);
        }
      } else if (rand(10) === 0) {
        if (rand(2)) stone(g, px, py);
        else plant(g, "heather", px, py, grass);
      }
    }
  }
  // Tree cover becomes the first replaceable stage once people can build.
  if (world.shelters) return g.canvas;
  for (const p of world.people) {
    const x = (p.home.x + 0.5) * tile;
    const y = (p.home.y + 0.5) * tile;
    oval(g, "#cfaf70", x, y, 17, 8);
    tree(g, x - 15, y - 5, 0, season);
    tree(g, x + 13, y - 6, 1, season);
  }
  return g.canvas;
}

export function timberTree(cut: boolean, season?: World["season"]) {
  const g = surface(tile, tile);
  oval(g, "#233e395a", 13, 18, 10, 4);
  if (cut) {
    // Cover the standing survey mark with a patch of disturbed earth.
    oval(g, "#667b46", 12, 9, 10, 9);
    oval(g, "#978348", 12, 11, 9, 7);
    block(g, "#b59b54", 6, 7, 10, 3);
    block(g, "#556a3d", 4, 5, 5, 2);
    block(g, "#aab761", 7, 3, 4);
    block(g, "#352b2b", 6, 11, 12, 8);
    block(g, "#352b2b", 4, 17, 16, 3);
    block(g, "#85482c", 7, 12, 9, 6);
    block(g, "#bd6b36", 7, 13, 2, 5);
    block(g, "#55312c", 13, 15, 1, 3);
    oval(g, "#422e28", 11, 11, 7, 4);
    oval(g, "#efa857", 11, 11, 6, 3);
    oval(g, "#ac5e37", 11, 11, 4, 2);
    oval(g, "#f8c771", 11, 11, 3, 1);
    block(g, "#985235", 10, 11, 2);
    block(g, "#fff2a7", 8, 8, 6);
    block(g, "#ffe197", 6, 9, 2);
    block(g, "#e9ac60", 19, 15, 3);
    block(g, "#e9ac60", 2, 18, 2);
  } else {
    block(g, "#3c302b", 10, 9, 5, 11);
    block(g, "#a35d36", 11, 13, 2, 6);
    block(g, "#ffc572", 11, 15, 1, 3);
    crown(g, 9, 9, 6, true, season);
    crown(g, 15, 9, 6, true, season);
    crown(g, 12, 6, 6, true, season);
  }
  return g.canvas;
}

// A soft edge of worn earth ties neighbouring roofs together without
// drawing a path where the settlement has never built one.
export function doorstep() {
  const g = surface(36, 32);
  oval(g, "#31472f44", 18, 17, 18, 14);
  oval(g, "#a68852a1", 17, 17, 15, 12);
  oval(g, "#d0a768ae", 17, 17, 13, 11);
  block(g, "#80623f", 12, 27, 4);
  block(g, "#f2cb80", 17, 26, 3);
  block(g, "#583e29", 22, 25, 2);
  return g.canvas;
}

export function stoneRing(ruins: boolean, debris = false) {
  const g = surface(28, 20);
  oval(g, "#233d3955", 14, 12, 13, 7);
  oval(g, ruins ? "#738754" : "#895c3c", 14, 10, 11, 6);
  if (!ruins) {
    oval(g, "#d9a25c", 14, 10, 8, 4);
    block(g, "#f5cd80", 10, 8, 8, 2);
    block(g, "#b97d43", 8, 11, 6);
    block(g, "#f7ce81", 14, 12, 4);
    block(g, "#824e35", 18, 9, 2);
  }
  if (debris) {
    block(g, "#493629", 6, 8, 15, 3);
    block(g, "#e1a14c", 7, 8, 13);
    block(g, "#493629", 11, 12, 11, 3);
    block(g, "#c9894e", 12, 12, 9);
  }
  for (let i = 0; i < 10; i++) {
    if (ruins && (i === 2 || i === 8)) continue;
    const x = 14 + Math.round(10 * Math.cos((i * Math.PI) / 5));
    const y = 10 + Math.round(6 * Math.sin((i * Math.PI) / 5));
    oval(g, "#343a36", x, y, 3, 2);
    block(g, ruins ? "#899376" : "#aaa58c", x - 2, y - 1, 4, 2);
    block(g, ruins ? "#a8ae86" : "#e4dab7", x - 1, y - 2, 2);
    if (ruins && i % 2 === 1) {
      block(g, "#465c3f", x - 2, y, 3, 2);
      block(g, "#93aa5c", x - 3, y, 3);
    } else {
      block(g, "#716154", x + 1, y, 2);
    }
  }
  return g.canvas;
}

export function fruitKind(patch: World["patches"][number]) {
  return patch.isBlackberry ? "blackberry" : patch.id === 0 ? "currant" : "pear";
}

export function food(patch: World["patches"][number], full: boolean, season?: World["season"]) {
  const g = surface(44, 44);
  const bush = fruitKind(patch) !== "pear";
  if (bush) {
    oval(g, "#38643f66", 22, 36, 20, 5);
    crown(g, 13, 29, 9, false, season);
    crown(g, 30, 29, 10, false, season);
    crown(g, 21, 23, 10, false, season);
  } else {
    tree(g, 21, 37, full && season === "Winter" ? 2 : 1, season);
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
      const cy = y + (bush ? 6 : -3);
      block(g, "#533839", x, cy - 4, 1, 3);
      block(g, "#c7db6c", x + 1, cy - 4, 2);
      if (patch.isBlackberry) {
        oval(g, "#221d38", x, cy, 3, 3);
        oval(g, "#33224c", x, cy + 3, 2, 1);
        block(g, "#8b6dba", x - 2, cy - 2, 2, 2);
        block(g, "#e5ceff", x - 2, cy - 2);
        block(g, "#67559d", x + 1, cy - 1, 2, 2);
        block(g, "#594589", x - 1, cy + 1, 2, 2);
      } else if (bush) {
        for (const dx of [-2, 1]) {
          oval(g, "#76293a", x + dx, cy, 2, 2);
          block(g, "#eb4942", x + dx - 1, cy - 1, 3, 2);
          block(g, "#ffc78e", x + dx - 1, cy - 1);
        }
        oval(g, "#aa2b3d", x, cy + 2, 1, 1);
      } else {
        oval(g, "#85432a", x, cy + 1, 3, 3);
        block(g, "#ec872b", x - 2, cy, 5, 3);
        block(g, "#ffbd38", x - 1, cy - 2, 3, 4);
        block(g, "#ffcf47", x - 2, cy, 3, 2);
        block(g, "#fff1a1", x - 1, cy - 1, 1, 2);
      }
    }
  }
  return g.canvas;
}
