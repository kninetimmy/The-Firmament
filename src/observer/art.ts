import { crown, fruitMark, tree, wash } from "./grove";
import { illustration } from "./illustration";
import type { World } from "./model";
import { grain, growth, meadowPlant, plant, vegetation } from "./vegetation";

export const tile = 24;
// At local zooms, give each plot more ground around people and yard equipment.
export const plotSpacing = 1.5;
export const margin = 6 * tile;
// Up close a tree fills as much of the screen as a house, so ink it as finely.
const treeDensity = 5;
type Brush = CanvasRenderingContext2D;

export function surface(width: number, height: number) {
  return illustration(width, height, 1);
}

export function block(g: Brush, color: string, x: number, y: number, w = 1, h = 1) {
  g.fillStyle = color;
  g.fillRect(Math.round(x), Math.round(y), w, h);
}

export const oval = wash;

export function sapling(kind: number, season?: World["season"]) {
  const g = illustration(36, 44, treeDensity);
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
  const g = illustration(width + 2 * margin, height + 2 * margin, 2);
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
  block(g, meadow[0], -margin, -margin, width + 2 * margin, height + 2 * margin);
  // Follow the banks with greener grazing ground; let broad patches of dry
  // grass and fern break up the open meadow without obscuring what is on it.
  for (let y = -margin; y < height + margin; y += 16) {
    for (let x = -margin; x < width + margin; x += 18) {
      const px = x + rand(15);
      const py = y + rand(13);
      const density = growth(seed, px / 16, py / 16);
      const damp = Math.abs(px - bank(Math.floor(py / tile)) - tile) < 95;
      const tint = damp || density > 0.68 ? meadow[1] : density < 0.36 ? meadow[2] : meadow[3];
      wash(g, `${tint}47`, px, py, 14 + rand(22), 5 + rand(12));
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

  // The valley has one two-plot river. Follow its surveyed centre with the
  // same dark bank, pale shelf and parallel pen strokes as the larger map.
  const channel = (y: number) => {
    const row = y / tile - 0.5;
    const i = Math.floor(row);
    const u = row - i;
    return bank(i) * (1 - u) + bank(i + 1) * u + tile + 1.4 * Math.sin(y * 0.15);
  };
  g.beginPath();
  g.moveTo(channel(-margin), -margin);
  for (let y = -margin + 2; y <= height + margin; y += 2) g.lineTo(channel(y), y);
  for (const [size, color] of [
    [60, `${meadow[1]}99`],
    [55, "#fae6b6"],
    [50, "#433d40"],
    [48, "#a0edd5"],
    [44, "#238c9f"],
    [43, "#63d7c8"],
    [38, "#197aa2"],
    [37, "#2cb7be"],
    [31, "#198eb1"],
    [22, "#106da1"],
    [12, "#15538d"],
  ] as const) {
    g.strokeStyle = color;
    g.lineWidth = size;
    g.stroke();
  }
  for (let y = -margin; y < height + margin; y += 2) {
    const x = channel(y) + rand(39) - 19;
    wash(g, rand(3) ? "#97efe049" : "#14587d80", x, y, 1.3 + rand(4), 0.52);
    if (!rand(4)) wash(g, "#fffbe2dc", x + 1, y - 1, 1.6, 0.4);
  }
  for (let row = 0; row < banks.length; row++) {
    const x = banks[row];
    const y = row * tile + tile / 2;
    if (world.terrain[row].includes("=")) {
      wash(g, "#9fdbb9b0", x + tile, y + 1, 26, 9);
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
  const g = illustration(tile, tile, treeDensity);
  if (cut) {
    // The survey leaves a felled tree out, so only the stump needs its shadow.
    wash(g, "#59477736", 15, 17.4, 7.4, 2.7);
    wash(g, "#2c304138", 12.6, 17, 4.6, 1.6);
    block(g, "#614234", 9, 13, 6, 4);
    block(g, "#986143", 10, 13, 3.5, 4);
    wash(g, "#473134", 12, 13, 4, 2.4);
    wash(g, "#eab571", 12, 13, 3.35, 1.85);
    wash(g, "#a16642", 12, 13, 2, 1.1);
    wash(g, "#ffda92", 12, 13, 1.4, 0.75);
  } else {
    wash(g, "#3b365632", 15, 19, 9, 3);
    for (const [color, width, x] of [
      ["#303237", 3, 12],
      ["#b7814f", 1.6, 11.7],
    ] as const) {
      g.beginPath();
      g.moveTo(x, 19.4);
      g.lineTo(x, 14);
      g.strokeStyle = color;
      g.lineWidth = width;
      g.stroke();
    }
    crown(g, 12, 9.5, 9, false, season);
  }
  return g.canvas;
}

// A soft edge of worn earth ties neighbouring roofs together without
// drawing a path where the settlement has never built one.
export function doorstep() {
  const g = illustration(36, 32, 2);
  wash(g, "#edce9730", 18, 17, 18, 14);
  wash(g, "#ffedbd60", 18, 18, 15, 12);
  for (const x of [14, 17, 21, 23]) {
    wash(g, "#87624488", x, 27 + (x % 3), 1.4, 0.48);
    wash(g, "#fff6d2", x, 26.6 + (x % 3), 1.2, 0.4);
  }
  return g.canvas;
}

export function stoneRing(ruins: boolean, debris = false) {
  const g = illustration(28, 20);
  wash(g, "#59426626", 15, 12, 12.5, 7);
  wash(g, ruins ? "#c3b58a99" : "#edc38a", 14, 10, 11, 6);
  if (!ruins) {
    wash(g, "#af744f", 14, 10, 5, 3.1);
    wash(g, "#745049", 14, 10, 3, 1.7);
    block(g, "#f7c088", 12, 9, 2, 0.7);
  }
  if (debris) {
    block(g, "#684439", 6, 8, 15, 3);
    block(g, "#e1a14c", 7, 8, 13);
    block(g, "#493629", 11, 12, 11, 3);
    block(g, "#c9894e", 12, 12, 9);
  }
  for (let i = 0; i < 12; i++) {
    if (ruins && (i === 2 || i === 8)) continue;
    const x = 14 + 10 * Math.cos((i * Math.PI) / 6);
    const y = 10 + 6 * Math.sin((i * Math.PI) / 6);
    wash(g, "#534a43", x, y, 2.45, 1.8);
    wash(g, ruins ? "#aa9a80" : "#c0ada0", x, y - 0.28, 2.1, 1.4);
    wash(g, ruins ? "#c5bf92" : "#fff0cc", x - 0.4, y - 0.7, 1.4, 0.65);
    if (ruins && i % 2 === 1) wash(g, "#82955d", x + 1, y + 0.5, 1.4, 0.6);
  }
  return g.canvas;
}

export function fruitKind(patch: World["patches"][number]) {
  return patch.isBlackberry ? "blackberry" : patch.id === 0 ? "currant" : "pear";
}

export function food(patch: World["patches"][number], full: boolean, season?: World["season"]) {
  const g = illustration(44, 44);
  const kind = fruitKind(patch);
  const bush = kind !== "pear";
  if (bush) {
    wash(g, "#48355245", 23, 36, 19, 5);
    crown(g, 13, 29, 9, false, season);
    crown(g, 30, 29, 10, false, season);
    crown(g, 21, 23, 10, false, season);
  } else {
    tree(g, 21, 37, full && season === "Winter" ? 2 : 1, season);
  }
  if (full) {
    for (const [x, y] of [
      [13, 16],
      [22, 11],
      [30, 17],
      [18, 22],
      [27, 25],
      [11, 25],
    ]) {
      fruitMark(g, x, y + (bush ? 6 : 0), kind);
    }
  }
  return g.canvas;
}
