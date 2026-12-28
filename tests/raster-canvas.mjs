// Sample one point at each pixel centre. Paths, clips and transforms follow
// the browser's rules, and a translucent wash tints what is already there.
export class RasterCanvas {
  width = 300;
  height = 150;
  pixels = new Map();
  getContext() {
    const canvas = this;
    const stack = [];
    let matrix = [1, 0, 0, 1, 0, 0];
    let clips = [];
    let path = [];
    const apply = ([a, b, c, d, e, f], x, y) => [a * x + c * y + e, b * x + d * y + f];
    const at = (x, y) => apply(matrix, x, y);
    function combine(a, b, c, d, e, f) {
      const [p, q, r, s] = matrix;
      matrix = [p * a + r * b, q * a + s * b, p * c + r * d, q * c + s * d, ...at(e, f)];
    }
    function inverse() {
      const [a, b, c, d, e, f] = matrix;
      const area = a * d - b * c;
      return [d / area, -b / area, -c / area, a / area, (c * f - d * e) / area, (b * e - a * f) / area];
    }
    const inside = (loops, x, y) => {
      let winding = 0;
      for (const { points } of loops) {
        for (let i = 0; i < points.length; i++) {
          const [ax, ay] = points[i];
          const [bx, by] = points[(i + 1) % points.length];
          if (ay <= y === by <= y) continue;
          if (ax + ((y - ay) / (by - ay)) * (bx - ax) > x) winding += by > ay ? 1 : -1;
        }
      }
      return winding !== 0;
    };
    const channels = (color) => {
      const hex = color.length < 6 ? color.replace(/[\da-f]/gi, "$&$&") : color;
      return [1, 3, 5, 7].map((i) => i < hex.length ? Number.parseInt(hex.slice(i, i + 2), 16) / 255 : 1);
    };
    function dab(x, y, color) {
      if (x < 0 || y < 0 || x >= canvas.width || y >= canvas.height) return;
      if (!clips.every((loops) => inside(loops, x + 0.5, y + 0.5))) return;
      const [r, g, b, alpha] = channels(color);
      const top = alpha * brush.globalAlpha;
      if (!top) return;
      const key = `${x},${y}`;
      const [u, v, w, below] = channels(canvas.pixels.get(key) ?? "#00000000");
      const total = top + below * (1 - top);
      const blend = (over, under) => (over * top + under * below * (1 - top)) / total;
      const mixed = [blend(r, u), blend(g, v), blend(b, w), total]
        .map((n) => Math.round(n * 255).toString(16).padStart(2, "0"));
      canvas.pixels.set(key, `#${mixed.slice(0, total > 0.998 ? 3 : 4).join("")}`);
    }
    // Visit the pixel centres between the path's edges, padded for a stroke.
    function scan(points, pad, hit, color) {
      const xs = points.map(([x]) => x);
      const ys = points.map(([, y]) => y);
      const right = Math.min(canvas.width - 1, Math.max(...xs) + pad);
      const bottom = Math.min(canvas.height - 1, Math.max(...ys) + pad);
      for (let y = Math.max(0, Math.floor(Math.min(...ys) - pad)); y <= bottom; y++)
        for (let x = Math.max(0, Math.floor(Math.min(...xs) - pad)); x <= right; x++)
          if (hit(x + 0.5, y + 0.5)) dab(x, y, color(x + 0.5, y + 0.5));
    }
    const outline = () => path.flatMap(({ points }) => points);
    function curve(to, steps = 16) {
      for (let i = 1; i <= steps; i++) brush.lineTo(...to(i / steps));
    }
    const pen = () => path.at(-1)?.last;
    const brush = {
      canvas,
      fillStyle: "#000000",
      strokeStyle: "#000000",
      lineWidth: 1,
      globalAlpha: 1,
      save() {
        const { fillStyle, strokeStyle, lineWidth, globalAlpha } = brush;
        stack.push({ matrix, clips, style: { fillStyle, strokeStyle, lineWidth, globalAlpha } });
      },
      restore() {
        const saved = stack.pop();
        if (!saved) return;
        ({ matrix, clips } = saved);
        Object.assign(brush, saved.style);
      },
      translate(x, y) { combine(1, 0, 0, 1, x, y); },
      scale(x, y) { combine(x, 0, 0, y, 0, 0); },
      rotate(angle) {
        // Quarter turns must land exactly on the pixel grid.
        const [cos, sin] = [Math.cos(angle), Math.sin(angle)].map((n) => Math.round(n * 1e12) / 1e12);
        combine(cos, sin, -sin, cos, 0, 0);
      },
      beginPath() { path = []; },
      moveTo(x, y) { path.push({ points: [at(x, y)], last: [x, y] }); },
      lineTo(x, y) {
        if (!path.length) return brush.moveTo(x, y);
        let loop = path.at(-1);
        if (loop.closed) path.push(loop = { points: [loop.points[0]] });
        loop.points.push(at(x, y));
        loop.last = [x, y];
      },
      closePath() { if (path.length) path.at(-1).closed = true; },
      quadraticCurveTo(cx, cy, x, y) {
        const [ax, ay] = pen() ?? [cx, cy];
        curve((t) => [ax, ay].map((a, i) => (1 - t) ** 2 * a + 2 * t * (1 - t) * [cx, cy][i] + t * t * [x, y][i]));
      },
      ellipse(x, y, rx, ry, tilt, start, end, reverse = false) {
        let sweep = end - start;
        const turn = 2 * Math.PI;
        if (Math.abs(sweep) >= turn) sweep = reverse ? -turn : turn;
        else if (reverse && sweep > 0) sweep -= turn;
        else if (!reverse && sweep < 0) sweep += turn;
        const point = (t) => {
          const u = rx * Math.cos(start + t * sweep);
          const v = ry * Math.sin(start + t * sweep);
          return [x + u * Math.cos(tilt) - v * Math.sin(tilt), y + u * Math.sin(tilt) + v * Math.cos(tilt)];
        };
        brush.lineTo(...point(0));
        curve(point, 32);
      },
      fill() { if (path.length) scan(outline(), 0, (x, y) => inside(path, x, y), () => brush.fillStyle); },
      stroke() {
        if (!path.length) return;
        // Measure in the pen's own space, where the nib is round.
        const back = inverse();
        const loops = path.map(({ points, closed }) =>
          (closed ? [...points, points[0]] : points).map((p) => apply(back, ...p)));
        const pad = brush.lineWidth * Math.max(...matrix.slice(0, 4).map(Math.abs));
        scan(outline(), pad, (px, py) => {
          const [x, y] = apply(back, px, py);
          return loops.some((points) => points.slice(1).some(([bx, by], i) => {
            const [ax, ay] = points[i];
            const dx = bx - ax, dy = by - ay;
            const t = Math.max(0, Math.min(1, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy || 1)));
            return Math.hypot(x - ax - t * dx, y - ay - t * dy) <= brush.lineWidth / 2;
          }));
        }, () => brush.strokeStyle);
      },
      clip() { clips = [...clips, path.map((loop) => ({ ...loop, points: [...loop.points] }))]; },
      fillRect(x, y, w, h) {
        const points = [at(x, y), at(x + w, y), at(x + w, y + h), at(x, y + h)];
        scan(points, 0, (px, py) => inside([{ points }], px, py), () => brush.fillStyle);
      },
      drawImage(image, x, y, w = image.width, h = image.height) {
        const points = [at(x, y), at(x + w, y), at(x + w, y + h), at(x, y + h)];
        const back = inverse();
        scan(points, 0, (px, py) => inside([{ points }], px, py), (px, py) => {
          const [u, v] = apply(back, px, py);
          const column = Math.floor(((u - x) / w) * image.width);
          const row = Math.floor(((v - y) / h) * image.height);
          return image.pixels.get(`${column},${row}`) ?? "#00000000";
        });
      },
    };
    return brush;
  }
}
