import type { World } from "./model";
import { grain, vegetation } from "./vegetation";

type Brush = CanvasRenderingContext2D;
type Season = World["season"];
const ink = "#303237";

function twig(g: Brush, color: string, width: number, x: number, y: number, u: number, v: number) {
  g.beginPath();
  g.moveTo(x, y);
  g.lineTo(u, v);
  g.strokeStyle = color;
  g.lineWidth = width;
  g.stroke();
}

export function wash(g: Brush, color: string, x: number, y: number, rx: number, ry: number) {
  g.beginPath();
  g.ellipse(x, y, rx, ry, 0, 0, Math.PI * 2);
  g.fillStyle = color;
  g.fill();
}

// Each scallop shares its end points with its neighbours. Only the outside
// contour gets a full pen line; within it, the washes overlap.
function lobes(g: Brush, x: number, y: number, r: number, count: number, color: string) {
  g.beginPath();
  const step = (Math.PI * 2) / count;
  g.moveTo(x + r, y);
  for (let i = 0; i < count; i++) {
    const mid = step * (i + 0.5);
    const tip = step * (i + 1);
    const reach = r * (1.12 + grain(i, count, 7) * 0.24);
    g.quadraticCurveTo(
      x + Math.cos(mid) * reach,
      y + Math.sin(mid) * reach * 0.9,
      x + Math.cos(tip) * r,
      y + Math.sin(tip) * r * 0.9,
    );
  }
  g.fillStyle = color;
  g.fill();
}

export function crown(g: Brush, x: number, y: number, r: number, warm: boolean, season: Season) {
  const [shade, leaf, light, sun] = vegetation(season).leaves[warm ? 0 : 1];
  lobes(g, x, y, r, 13, shade);
  g.strokeStyle = ink;
  g.lineWidth = 0.75;
  g.stroke();
  for (let i = 0; i < 12; i++) {
    const angle = 2.4 * i;
    const dx = Math.cos(angle) * (i % 3 === 0 ? 0.24 : 0.62);
    const dy = Math.sin(angle) * (i % 3 === 0 ? 0.24 : 0.62);
    const u = x + r * dx;
    const v = y + r * dy * 0.9;
    const lit = dx + dy < -0.1;
    lobes(g, u, v, r * (0.29 + grain(i, 3, 1) * 0.11), 7, lit ? light : leaf);
    g.strokeStyle = lit ? "#383d2c66" : "#2137318a";
    g.lineWidth = 0.34;
    g.stroke();
    twig(g, lit ? sun : light, 0.5, u - r * 0.16, v, u - r * 0.04, v - r * 0.14);
    wash(g, lit ? sun : shade, u + 0.5, v - 0.2, 0.43, 0.35);
  }
}

export function tree(g: Brush, x: number, y: number, kind: number, season: Season) {
  wash(g, "#59477736", x + 5, y, 12, 5);
  wash(g, "#2c304138", x + 1, y, 6, 2);
  twig(g, ink, 3.4, x, y, x - 0.5, y - 14);
  twig(g, "#b7814f", 1.9, x - 0.35, y, x - 0.85, y - 14);
  if (kind === 0) {
    for (let i = 0; i < 5; i++) {
      const base = y - 6 - i * 5.3;
      const w = 12 - i * 1.8;
      g.beginPath();
      g.moveTo(x + 0.4, base - 9);
      for (let j = -6; j <= 6; j++) {
        g.lineTo(x + (w * j) / 6, base + w * (0.19 - j * j * 0.006) + (j % 2 ? 0 : 1));
      }
      g.closePath();
      g.fillStyle = ["#215953", "#286b60", "#347865", "#398864", "#59a275"][i];
      g.fill();
      g.strokeStyle = ink;
      g.lineWidth = 0.7;
      g.stroke();
      for (const dx of [-0.72, -0.42, -0.12, 0.27, 0.58]) {
        const tint = season === "Winter" ? "#e5eee1" : dx < 0 ? "#aacc88" : "#193f42";
        twig(g, tint, 0.6, x + dx * w * 0.5, base - 3, x + dx * w, base + 0.6);
      }
    }
  } else if (season === "Winter" && kind !== 2) {
    twig(g, "#63483d", 1.7, x, y - 12, x - 1, y - 30);
    for (const side of [-1, 1]) {
      for (let i = 0; i < 3; i++) {
        const top = y - 17 - i * 6 + side * (i % 2 ? 2 : -1);
        const end = x + ((kind === 3 ? 8 : 12) - i * 2) * side;
        g.beginPath();
        g.moveTo(x, top + 7);
        g.quadraticCurveTo(end, top + 5, end, top - 2);
        g.strokeStyle = "#67483d";
        g.lineWidth = 1.15;
        g.stroke();
        for (let j = 0; j < 3; j++) {
          const tip = end + side * (4 - j * 4);
          const v = top - grain(kind, side * i, j) * 5;
          twig(g, "#604339", 0.7, end - 1.2 * side, top + 2, tip, v);
          twig(g, "#71574a", 0.48, tip, v, tip - side, v - 2);
          twig(g, "#fffdf1", 0.9, tip, v - 0.5, tip + 1.5, v - 1.4);
        }
      }
    }
  } else if (kind === 3) {
    for (let j = 0; j < 3; j++) crown(g, x, y - 12 - j * 8, 9 - j, true, season);
  } else {
    crown(g, x, y - 18, kind === 1 ? 14 : 15, kind === 1, season);
    if (kind === 1 && season === "Spring") {
      for (let i = 0; i < 9; i++) {
        const a = x + Math.cos(i * 2.4) * (i + 2);
        const b = y - 18 + Math.sin(i * 2.4) * (i + 2);
        wash(g, "#ffbcad", a, b, 1.4, 1);
        wash(g, "#fffbeb", a - 0.5, b - 0.45, 0.8, 0.65);
      }
    }
  }
}

export function fruitMark(g: Brush, x: number, y: number, kind: "pear" | "currant" | "blackberry") {
  const pear = kind === "pear";
  twig(g, "#483932", 0.8, x, y, x + 1, y - 3);
  wash(g, "#e3eb8a", x + 1.8, y - 2.2, 1.2, 0.5);
  wash(g, ink, x, y + 0.5, 2.4, 2.6);
  const blush = pear ? "#ff9e23" : kind === "currant" ? "#de384a" : "#684384";
  wash(g, blush, x, y + 0.5, 1.95, 2.05);
  if (pear) wash(g, "#ffc438", x, y - 0.6, 1.3, 1.3);
  wash(g, "#fff7cc", x - 0.65, y - 0.4, 0.65, 0.7);
}
