import { surface, tile } from "./art";
import { wash } from "./grove";
import { fade, mix } from "./pen";
import { grain, growth } from "./vegetation";

type Tones = [base: string, dark: string, light: string, label: string];
export type Palette = Record<string, Tones>;
export type Sample = (x: number, y: number) => string | undefined;
type Brush = CanvasRenderingContext2D;
export type Place = (i: number, j: number) => [number, number];

function trace(g: Brush, points: number[]) {
  g.beginPath();
  g.moveTo(points[0], points[1]);
  for (let i = 2; i < points.length; i += 2) g.lineTo(points[i], points[i + 1]);
}

function face(g: Brush, points: number[], color: string) {
  trace(g, points);
  g.closePath();
  g.fillStyle = color;
  g.fill();
}

function line(g: Brush, points: number[], color: string, width: number) {
  trace(g, points);
  g.strokeStyle = color;
  g.lineWidth = width;
  g.stroke();
}

const pen = "#2e344a";
const variants = [0, 1, 2, 3];
const crowns = [
  [[0, -0.6, 0.62]],
  [
    [0.3, -0.72, 0.46],
    [-0.26, -0.5, 0.54],
  ],
  [
    [0.02, -0.92, 0.46],
    [0.4, -0.5, 0.44],
    [-0.36, -0.44, 0.48],
  ],
  [[0, -0.46, 0.46]],
];

// One mark for each kind of country, in samples, drawn about its own foot.
type Mark = { width: number; height: number; draw: (g: Brush, tones: Tones, n: number) => void };
const marks: Record<string, Mark> = {
  f: {
    width: 2.2,
    height: 2,
    draw(g, [base, dark, light], n) {
      const leaf = mix(dark, n === 3 ? light : base, [0.34, 0.16, 0.26, 0.6][n]);
      wash(g, fade(pen, 0.3), 0.26, -0.16, 0.8, 0.4);
      for (const [x, y, r] of crowns[n]) wash(g, mix(dark, pen, 0.42), x, y, r + 0.08, r + 0.03);
      for (const [x, y, r] of crowns[n]) {
        wash(g, leaf, x, y - 0.02, r, r * 0.93);
        wash(g, mix(leaf, light, 0.42), x - r * 0.2, y - r * 0.26, r * 0.66, r * 0.52);
        wash(g, fade(light, 0.75), x - r * 0.42, y - r * 0.46, r * 0.26, r * 0.18);
        wash(g, fade(dark, 0.6), x + r * 0.34, y + r * 0.3, r * 0.3, r * 0.2);
      }
    },
  },
  p: {
    width: 2,
    height: 2.6,
    draw(g, [base, dark, light], n) {
      const top = -1.45 - n * 0.2;
      const w = 0.62 - n * 0.05;
      wash(g, fade(pen, 0.3), 0.26, -0.08, 0.62, 0.26);
      face(g, [-w, -0.1, 0, top - 0.14, w, -0.1], mix(dark, pen, 0.5));
      face(g, [-w + 0.1, -0.17, 0, top, w - 0.1, -0.17], mix(dark, base, n * 0.07));
      face(g, [-w + 0.1, -0.17, 0, top, -0.05, -0.3], fade(light, 0.85));
      line(g, [-0.24, top * 0.52, 0.3, top * 0.4], fade(pen, 0.45), 0.09);
    },
  },
  h: {
    width: 5,
    height: 4,
    draw(g, [base, dark, light], n) {
      const x = [-0.3, 0.1, 0.42, -0.05][n];
      const y = [-2.7, -2.3, -2.95, -1.9][n];
      const west = [-2, 0.1, x - 1.05, y * 0.36, x - 0.62, y * 0.48];
      const east = [x + 0.7, y * 0.5, x + 1.05, y * 0.42, 2.05, 0.1];
      const ridge = [x, y, x + 0.26, y * 0.72, x - 0.04, y * 0.46, x + 0.3, 0];
      face(g, [...west, ...ridge], mix(base, light, 0.66));
      face(
        g,
        [...ridge, ...east.slice(4), ...east.slice(2, 4), ...east.slice(0, 2)],
        mix(base, dark, 0.5),
      );
      for (let i = 0; i < 4; i++) {
        const u = x + 0.42 + i * 0.3;
        line(g, [u, y * (0.56 - i * 0.09), u + 0.18, -0.12], fade(pen, 0.34), 0.08);
      }
      line(g, [x - 0.8, y * 0.3, x - 1.05, -0.1], fade(dark, 0.55), 0.08);
      line(g, [x - 0.24, y * 0.56, x - 0.42, y * 0.2], fade(dark, 0.55), 0.08);
      line(g, [...west, x, y, ...east], fade(pen, 0.84), 0.13);
    },
  },
  r: {
    width: 3.4,
    height: 2,
    draw(g, [, dark, light], n) {
      const top = -0.7 - n * 0.12;
      const outline = [-1.2, 0, -0.75, top * 0.7, -0.1, top, 0.65, top * 0.72, 1.2, 0];
      face(g, [...outline.slice(0, 6), 0.2, 0], fade(light, 0.85));
      face(g, [...outline.slice(4), 0.2, 0], fade(dark, 0.62));
      line(g, outline, fade(pen, 0.62), 0.11);
    },
  },
  d: {
    width: 3,
    height: 2,
    draw(g, [, dark, light], n) {
      const top = -0.55 - n * 0.14;
      const outline = [-1, 0, -0.68 + n * 0.08, top, 0.6, top, 1, 0];
      face(g, outline, fade(dark, 0.55));
      face(g, [...outline.slice(0, 4), 0, top, -0.15, 0], fade(light, 0.75));
      line(g, [-0.8, top * 0.5, 0.78, top * 0.5], fade(dark, 0.6), 0.09);
      line(g, outline, fade(pen, 0.52), 0.1);
    },
  },
  s: {
    width: 2,
    height: 1.4,
    draw(g, [, dark, light], n) {
      for (let i = 0; i <= n % 3; i++) {
        const x = [-0.4, 0.32, 0.02][i];
        const y = [-0.3, -0.55, -0.12][i];
        wash(g, fade(dark, 0.72), x, y, 0.23, 0.17);
        wash(g, light, x - 0.06, y - 0.06, 0.12, 0.08);
      }
    },
  },
  g: {
    width: 2,
    height: 1.4,
    draw(g, [, dark], n) {
      for (const lean of [-0.3, 0, 0.3])
        line(g, [lean * 0.4, -0.2, lean, -0.58 - 0.07 * n], fade(dark, 0.7), 0.1);
    },
  },
  m: {
    width: 2.4,
    height: 1.4,
    draw(g, [, dark, light], n) {
      line(g, [-0.7, -0.2, 0.7, -0.2], fade(dark, 0.7), 0.11);
      line(g, [-0.3, 0.02, 0.4, 0.02], "#5fc3b4cc", 0.11);
      for (const x of [-0.3, 0, 0.32])
        line(g, [x, -0.2, x * 1.2, -0.7 - 0.05 * n], x ? dark : light, 0.1);
    },
  },
  i: {
    width: 2.6,
    height: 1.2,
    draw(g, [, dark], n) {
      line(g, [-0.8, -0.2, -0.2, -0.36 - 0.05 * n, 0.8, -0.24], fade(dark, 0.5), 0.1);
    },
  },
  b: {
    width: 2,
    height: 1.2,
    draw(g, [, dark], n) {
      wash(g, fade(dark, 0.5), -0.2, -0.4, 0.08, 0.06);
      wash(g, fade(dark, 0.5), 0.24 - n * 0.1, -0.62, 0.08, 0.06);
    },
  },
};

// How often a sample carries its mark. Woods and peaks have rules of their own.
const odds: Record<string, number> = { r: 0.2, d: 0.1, s: 0.17, g: 0.06, m: 0.3, i: 0.07, b: 0.25 };

// A mark's place on the printed page, trimmed to its ink and measured from its foot.
type Stamp = { start: number; x: number; y: number; width: number; height: number };
type Page = { ink: Uint8ClampedArray; stride: number; stamps: Record<string, Stamp[]> };
const pages = new WeakMap<Palette, Map<number, Page>>();
const sizes = [0.5, 0.66, 0.82, 1, 1.18];
const full = 3;

// Draw every mark at the sizes it will be printed, once per palette and scale.
// A wood has thousands of crowns, so read them back and blend them by hand.
function pageFor(colors: Palette, resolution: number) {
  const scales = pages.get(colors) ?? new Map<number, Page>();
  pages.set(colors, scales);
  const ready = scales.get(resolution);
  if (ready) return ready;
  const entries = Object.entries(marks).filter(([code]) => colors[code]);
  const largest = sizes[sizes.length - 1] * resolution;
  const cell = Math.ceil(Math.max(...entries.map(([, mark]) => mark.width)) * largest);
  const tall = Math.ceil(Math.max(...entries.map(([, mark]) => mark.height + 0.8)) * largest);
  const columns = sizes.length * variants.length;
  const stride = cell * columns;
  const g = surface(stride, tall * entries.length);
  const feet = Math.floor(tall - 0.8 * largest);
  const middle = cell >> 1;
  entries.forEach(([code, { draw }], row) => {
    for (let column = 0; column < columns; column++) {
      g.save();
      g.beginPath();
      g.rect(column * cell, row * tall, cell, tall);
      g.clip();
      g.translate(column * cell + middle, row * tall + feet);
      const scale = sizes[Math.floor(column / variants.length)] * resolution;
      g.scale(scale, scale);
      draw(g, colors[code], column % variants.length);
      g.restore();
    }
  });
  const ink = g.getImageData(0, 0, stride, tall * entries.length).data;
  const stamps: Page["stamps"] = {};
  entries.forEach(([code], row) => {
    stamps[code] = Array.from({ length: columns }, (_, column) => {
      let [left, top, right, bottom] = [cell, tall, 0, 0];
      const corner = row * tall * stride + column * cell;
      for (let y = 0; y < tall; y++) {
        for (let x = 0; x < cell; x++) {
          if (!ink[(corner + y * stride + x) * 4 + 3]) continue;
          left = Math.min(left, x);
          right = Math.max(right, x + 1);
          top = Math.min(top, y);
          bottom = y + 1;
        }
      }
      return {
        start: corner + top * stride + left,
        x: left - middle,
        y: top - feet,
        width: right - left,
        height: bottom - top,
      };
    });
  });
  const page = { ink, stride, stamps };
  scales.set(resolution, page);
  return page;
}

function print(
  pixels: Uint8ClampedArray,
  side: number,
  page: Page,
  stamp: Stamp,
  x: number,
  y: number,
) {
  const { ink, stride } = page;
  const left = x + stamp.x;
  const top = y + stamp.y;
  const first = Math.max(0, -left);
  const last = Math.min(stamp.width, side - left);
  const end = Math.min(stamp.height, side - top);
  for (let v = Math.max(0, -top); v < end; v++) {
    let from = (stamp.start + v * stride + first) * 4;
    let to = ((top + v) * side + left + first) * 4;
    for (let u = first; u < last; u++, from += 4, to += 4) {
      const cover = ink[from + 3] / 255;
      if (!cover) continue;
      pixels[to] += (ink[from] - pixels[to]) * cover;
      pixels[to + 1] += (ink[from + 1] - pixels[to + 1]) * cover;
      pixels[to + 2] += (ink[from + 2] - pixels[to + 2]) * cover;
    }
  }
}

// Marks stand on samples that carry them, north to south, starting with those
// that lean in from the next sheet. None of them reaches over open water.
export function populate(
  pixels: Uint8ClampedArray,
  { size, stride, wet, reach }: { size: number; stride: number; wet: Uint8Array; reach: number },
  look: Sample,
  place: Place,
  seed: number,
  period: number,
  colors: Palette,
  resolution: number,
) {
  const page = pageFor(colors, resolution);
  const { stamps } = page;
  function wetNear(i: number, j: number, north: number, side = 1) {
    for (let y = j - north; y <= j + 1; y++) {
      const at = (y + reach) * stride + i + reach;
      for (let n = -side; n <= side; n++) if (wet[at + n]) return true;
    }
    return false;
  }
  const ridge = (i: number, j: number) => look(i, j) === "h";
  for (let j = -2; j < size + 4; j++) {
    for (let i = -3; i < size + 3; i++) {
      const code = look(i, j);
      if (!code || !stamps[code]) continue;
      const [x, y] = place(i, j);
      const chance = grain(seed, x, y);
      const bits = Math.floor(grain(seed ^ 37871, x, y) * 4294967296);
      const mixture = (bits >>> 20) / 4096;
      let dx = (((bits >>> 4) & 15) / 15 - 0.5) * 0.7;
      let dy = 0.25 + ((bits >>> 8) & 15) / 25;
      let scale = full;
      let mark = code;
      let variant = bits & 3;
      if (code === "f" || code === "p") {
        const density = growth(seed, x, y, period);
        if (chance > 0.42 + 0.66 * density) continue;
        if (code === "f" ? mixture < 0.07 : mixture > 0.93) mark = code === "f" ? "p" : "f";
        // Old stands close up in the thick of a wood. Young trees fill its glades.
        else if (code === "f" && mixture + density < 0.62) variant = 3;
        scale = 2 + (((bits >>> 12) & 15) % 3);
        if (wetNear(i, j, 2)) {
          // Plant small trees on a bank, and lean them away from the water.
          const at = (j + reach) * stride + i + reach;
          dx = 0.14 * (wet[at - 1] - wet[at + 1]);
          dy = wet[at - stride] ? 0.5 : 0.3;
          scale = mark === "p" ? 0 : 1;
        }
      } else if (code === "h") {
        if (y & 1 || (x + (y & 2)) & 3 || chance < 0.12) continue;
        if (wetNear(i, j, 3, 2)) continue;
        // Foothills at the edge, high peaks well inside the range.
        const flanks = [1, 2, 3].filter((n) => ridge(i - n, j) && ridge(i + n, j)).length;
        dx *= 0.6 * flanks;
        dy = 0.2 + ((bits >>> 8) & 15) / 12;
        scale = flanks + (mixture > 0.6 ? 1 : 0);
      } else {
        if (chance > odds[code] || wetNear(i, j, 1)) continue;
        if ("rd".includes(code) && (look(i - 1, j) !== code || look(i + 1, j) !== code)) continue;
      }
      print(
        pixels,
        size * resolution,
        page,
        stamps[mark][scale * variants.length + variant],
        Math.round((i + 0.5 + dx) * resolution),
        Math.round((j + 0.5 + dy) * resolution),
      );
    }
  }
}

// A house as small as a grain of rice: a sunlit slope, a shaded one and a pale
// gable, on enough swept earth to stand clear of the woods.
export function regionalRoof() {
  const g = surface(tile, tile);
  wash(g, "#f6e5b4", 12, 14, 12, 9.5);
  wash(g, fade(pen, 0.36), 14.5, 19, 9, 3.4);
  face(g, [3, 11, 21, 11, 21, 20, 3, 20], pen);
  face(g, [4.5, 12, 19.5, 12, 19.5, 18.6, 4.5, 18.6], "#fff3dc");
  face(g, [10.5, 14, 13.5, 14, 13.5, 18.6, 10.5, 18.6], "#8a4a34");
  face(g, [1, 14.5, 5, 2.5, 19, 2.5, 23, 14.5], pen);
  face(g, [3, 13, 6.1, 4, 17.9, 4, 21, 13], "#cb4a34");
  face(g, [5.2, 6.6, 6.1, 4, 17.9, 4, 18.8, 6.6], "#f58a5c");
  return g.canvas;
}
