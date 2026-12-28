// Pen and wash: the shared hand behind the atlas. Fills are flat washes, and
// every contour is a filled ribbon whose weight wavers like a dip pen.
export type Point = [number, number];

export const ink = "#2c1f2e";
export const dusk = "#56447c";

const channel = (color: string, i: number) =>
  Number.parseInt(color.slice(1 + 2 * i, 3 + 2 * i), 16);
const byte = (n: number) =>
  Math.round(Math.max(0, Math.min(255, n)))
    .toString(16)
    .padStart(2, "0");

export function mix(a: string, b: string, t: number) {
  const blend = (i: number) => byte(channel(a, i) + (channel(b, i) - channel(a, i)) * t);
  return `#${blend(0)}${blend(1)}${blend(2)}`;
}

export const fade = (color: string, alpha: number) => color + byte(alpha * 255);

// Sunlight drifts toward cream and shade toward violet, never toward grey.
export const lit = (color: string, light: number) =>
  light >= 1 ? mix(color, "#fff4d6", (light - 1) * 1.6) : mix(color, "#34224a", (1 - light) * 1.05);

export const along = (a: Point, b: Point, t: number): Point => [
  a[0] + (b[0] - a[0]) * t,
  a[1] + (b[1] - a[1]) * t,
];
export const distance = (a: Point, b: Point) => Math.hypot(a[0] - b[0], a[1] - b[1]);

export const box = (x: number, y: number, w: number, h: number): Point[] => [
  [x, y],
  [x + w, y],
  [x + w, y + h],
  [x, y + h],
];

export function ellipse(x: number, y: number, rx: number, ry = rx, tilt = 0, steps = 16) {
  const cos = Math.cos(tilt);
  const sin = Math.sin(tilt);
  return Array.from({ length: steps }, (_, i): Point => {
    const u = Math.cos((i / steps) * 2 * Math.PI) * rx;
    const v = Math.sin((i / steps) * 2 * Math.PI) * ry;
    return [x + u * cos - v * sin, y + u * sin + v * cos];
  });
}

// A straight timber, limb or ridge with blunt, slightly pointed ends.
export function strip(a: Point, b: Point, width: number): Point[] {
  const length = distance(a, b) || 1;
  const x = ((b[0] - a[0]) / length) * width;
  const y = ((b[1] - a[1]) / length) * width;
  return [
    [a[0] - y / 2, a[1] + x / 2],
    [b[0] - y / 2, b[1] + x / 2],
    [b[0] + x * 0.4, b[1] + y * 0.4],
    [b[0] + y / 2, b[1] - x / 2],
    [a[0] + y / 2, a[1] - x / 2],
    [a[0] - x * 0.4, a[1] - y * 0.4],
  ];
}

// The scalloped edge of a curl, a tuft of leaves or a rough stone.
export function scallop(
  x: number,
  y: number,
  rx: number,
  ry: number,
  lobes: number,
  depth: number,
) {
  return Array.from({ length: lobes * 5 }, (_, i): Point => {
    const angle = (i / (lobes * 5)) * 2 * Math.PI;
    const swell = Math.sin(((i % 5) / 5) * Math.PI) * depth;
    return [x + Math.cos(angle) * (rx + swell), y + Math.sin(angle) * (ry + swell)];
  });
}

// Ease a few chosen corners into one closed, drawn curve.
export function rounded(points: Point[], steps = 4) {
  const count = points.length;
  return points.flatMap((b, i) => {
    const a = points[(i + count - 1) % count];
    const c = points[(i + 1) % count];
    const d = points[(i + 2) % count];
    return Array.from({ length: steps }, (_, k): Point => {
      const t = k / steps;
      const at = (n: 0 | 1) =>
        0.5 *
        (2 * b[n] +
          (c[n] - a[n]) * t +
          (2 * a[n] - 5 * b[n] + 4 * c[n] - d[n]) * t ** 2 +
          (3 * b[n] - a[n] - 3 * c[n] + d[n]) * t ** 3);
      return [at(0), at(1)];
    });
  });
}

export function hull(points: Point[]) {
  const sorted = [...points].sort((a, b) => a[0] - b[0] || a[1] - b[1]);
  const half = (list: Point[]) => {
    const edge: Point[] = [];
    for (const q of list) {
      while (edge.length > 1) {
        const [o, a] = edge.slice(-2);
        if ((a[0] - o[0]) * (q[1] - o[1]) - (a[1] - o[1]) * (q[0] - o[0]) > 0) break;
        edge.pop();
      }
      edge.push(q);
    }
    return edge.slice(0, -1);
  };
  return [...half(sorted), ...half(sorted.reverse())];
}

type Stroke = { color?: string; closed?: boolean; wobble?: number; gap?: number; taper?: number };

// The seed fixes every waver, so a drawing is the same on each replay. `unit`
// is the length of one short pen movement in the caller's coordinates.
export function openPen(g: CanvasRenderingContext2D, seed: number, unit = 1) {
  let state = Math.imul(seed + 1, 2654435761) | 0;
  function random() {
    state = (state + 0x6d2b79f5) | 0;
    let n = Math.imul(state ^ (state >>> 15), 1 | state);
    n = (n + Math.imul(n ^ (n >>> 7), 61 | n)) ^ n;
    return ((n ^ (n >>> 14)) >>> 0) / 4294967296;
  }
  const between = (low: number, high: number) => low + (high - low) * random();
  const chance = (odds: number) => random() < odds;
  const pick = <T>(list: readonly T[]) => list[Math.floor(random() * list.length)];
  const vary = (color: string, amount: number) =>
    mix(color, chance(0.5) ? "#fff0c8" : "#4a2a3c", random() * amount);

  function trace(points: Point[]) {
    g.beginPath();
    points.forEach(([x, y], i) => {
      if (i) g.lineTo(x, y);
      else g.moveTo(x, y);
    });
    g.closePath();
  }

  function wash(points: Point[], color: string) {
    g.fillStyle = color;
    trace(points);
    g.fill();
  }

  function ribbon(points: Point[], width: number, color: string, taper: number) {
    if (points.length < 2) return;
    const last = points.length - 1;
    const phase = random() * 7;
    const left: Point[] = [];
    const right: Point[] = [];
    points.forEach(([x, y], i) => {
      const [ax, ay] = points[Math.max(0, i - 1)];
      const [bx, by] = points[Math.min(last, i + 1)];
      const length = Math.hypot(bx - ax, by - ay) || 1;
      const end = Math.min(1, (4 * Math.min(i, last - i)) / last);
      const half = (width / 2) * (1 + 0.18 * Math.sin(phase + i * 0.7)) * (1 - taper * (1 - end));
      const dx = ((bx - ax) / length) * half;
      const dy = ((by - ay) / length) * half;
      left.push([x - dy, y + dx]);
      right.push([x + dy, y - dx]);
    });
    wash([...left, ...right.reverse()], color);
  }

  // `gap` lifts the nib now and then so paper shows through a long contour.
  function line(points: Point[], width: number, options: Stroke = {}) {
    const {
      color = ink,
      closed = false,
      wobble = 0.12,
      gap = 0,
      taper = closed ? 0 : 0.4,
    } = options;
    const path = closed ? [...points, points[0]] : points;
    const phase = random() * 7;
    const drift = wobble * unit;
    let run: Point[] = [];
    let step = 0;
    function flush() {
      ribbon(run, width, color, gap ? 0.7 : taper);
      run = [];
    }
    path.slice(1).forEach((to, i) => {
      const from = path[i];
      const count = Math.max(1, Math.ceil(distance(from, to) / (3 * unit)));
      for (let k = i ? 1 : 0; k <= count; k++, step++) {
        const [x, y] = along(from, to, k / count);
        if (gap && Math.sin(phase + step * 0.55) + Math.sin(phase * 3 + step * 0.23) < 4 * gap - 2)
          flush();
        else
          run.push([
            x + Math.sin(phase + step * 0.9) * drift,
            y + Math.sin(phase * 2 + step * 0.7) * drift,
          ]);
      }
    });
    flush();
  }

  // One quick flick, heavier where the nib lands.
  function tick(a: Point, b: Point, width: number, color = fade(ink, 0.7)) {
    const length = distance(a, b) || 1;
    const x = ((b[0] - a[0]) / length) * (width / 2);
    const y = ((b[1] - a[1]) / length) * (width / 2);
    wash(
      [
        [a[0] - y, a[1] + x],
        [b[0] - y * 0.4, b[1] + x * 0.4],
        [b[0] + y * 0.4, b[1] - x * 0.4],
        [a[0] + y, a[1] - x],
      ],
      color,
    );
  }

  const dot = (x: number, y: number, r: number, color = ink) =>
    wash(ellipse(x, y, r, r, 0, 10), color);

  function shape(points: Point[], color: string, width: number, options?: Stroke) {
    wash(points, color);
    line(points, width, { closed: true, ...options });
  }

  function within(points: Point[], draw: () => void) {
    g.save();
    trace(points);
    g.clip();
    draw();
    g.restore();
  }

  return { between, chance, pick, vary, wash, line, tick, dot, shape, within };
}

export type Pen = ReturnType<typeof openPen>;
