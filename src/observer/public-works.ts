import { block, oval, surface, tile } from "./art";
import { circumference, longitude } from "./frontier";
import type { Camp, Cell } from "./model";

export function masonryStage({ windbreak }: Camp) {
  if (!windbreak?.footing) return;
  if (!windbreak.wall) return "footing";
  return windbreak.fitted ? "glazed" : "brick";
}

// The pane closes the gap under the eaves. The footing and brickwork can
// survive the fall of the covering, even when the pane shatters.
export function windbreak(stage: NonNullable<ReturnType<typeof masonryStage>>) {
  const g = surface(tile, tile);
  block(g, "#4a4138", 2, 15, 12, 3);
  block(g, "#c9b998", 3, 15, 10, 2);
  if (stage === "footing") return g.canvas;
  block(g, "#573327", 2, 9, 12, 7);
  for (let i = 0; i < 3; i++) {
    const x = i === 1 ? 5 : 3;
    block(g, "#c57244", 3, 10 + i * 2, 10);
    for (let j = x; j < 13; j += 4) block(g, "#6c3b2a", j, 10 + i * 2);
  }
  if (stage === "glazed") {
    block(g, "#4d3328", 2, 5, 12, 5);
    block(g, "#6bb5bb", 3, 6, 10, 3);
    block(g, "#e7f3de", 4, 6, 3, 1);
    block(g, "#e7f3de", 3, 7, 2, 1);
    block(g, "#784a33", 8, 6, 1, 3);
  }
  return g.canvas;
}

// Only the approach at the roof has been graded. Leave the rest of the
// route as bare ground until somebody has actually worked there.
export function gradedApproach() {
  const g = surface(tile, tile);
  for (let row = 0; row < 3; row++) {
    const y = 16 + row * 3;
    block(g, "#665646", 0, y, tile, 3);
    for (let j = 0; j < 5; j++) {
      const x = 6 * j - (row % 2) * 3;
      block(g, (j + row) % 3 === 0 ? "#bcab90" : "#a19880", x, y, 5, 2);
      block(g, "#d8c9a6", x, y, 4);
    }
  }
  return g.canvas;
}

function direction(from: Cell, to: Cell) {
  const dx = longitude(to.x - from.x, circumference / tile);
  if (dx !== 0) return dx > 0 ? 0 : 2;
  return to.y > from.y ? 1 : 3;
}

export function spanMask(bank: Cell, deck: Cell, landing: Cell) {
  return (1 << direction(deck, bank)) | (1 << direction(deck, landing));
}

// Include only the arms the workers actually joined, including at a bend or the date line.
export function streetMask(course: Cell[], i: number) {
  const back = i > 0 ? 1 << direction(course[i], course[i - 1]) : 0;
  const ahead = i + 1 < course.length ? 1 << direction(course[i], course[i + 1]) : 0;
  return back | ahead;
}

export function mainStreet(mask: number) {
  const g = surface(tile, tile);
  g.translate(tile / 2, tile / 2);
  for (const arm of [1, 2, 4, 8]) {
    if (mask & arm) {
      block(g, "#533824", 0, -5, 12, 10);
      block(g, "#e2ad58", 0, -4, 12, 8);
      for (let x = 0; x < 12; x += 4) {
        block(g, "#ffe6a1", x, -4, 3, 1);
        block(g, "#806141", x + 1, 3, 3, 1);
        block(g, "#ffd993", x, 0, 2, 1);
      }
    }
    g.rotate(Math.PI / 2);
  }
  block(g, "#e2ad58", -4, -4, 8, 8);
  block(g, "#ffd993", -3, -2, 4, 1);
  return g.canvas;
}

export function townHall() {
  const g = surface(26, 28);
  const timber = "#4b3025";
  oval(g, "#2d271c75", 13, 24, 13, 4);
  block(g, timber, 2, 11, 22, 14);
  block(g, "#deb677", 3, 13, 20, 10);
  for (const x of [4, 8, 16, 20]) block(g, "#785132", x, 13, 2, 10);
  block(g, timber, 10, 16, 6, 8);
  block(g, "#edad55", 12, 17, 2, 3);
  for (let y = 0; y < 7; y++) {
    const x = 12 - y * 2;
    block(g, timber, x, 6 + y, 26 - 2 * x, 2);
    if (y > 0) block(g, "#b85231", x + 2, 7 + y, 22 - 2 * x, 1);
  }
  block(g, timber, 12, 0, 2, 7);
  block(g, "#ffe69a", 14, 0, 7, 3);
  block(g, "#b9a88b", 7, 24, 12, 2);
  return g.canvas;
}

export function handMill() {
  const g = surface(13, 14);
  oval(g, "#4c4236", 6, 9, 6, 4);
  oval(g, "#938d83", 6, 7, 5, 4);
  oval(g, "#dbd3ba", 6, 6, 5, 3);
  block(g, "#625845", 5, 5, 3, 2);
  block(g, "#563929", 9, 0, 2, 6);
  block(g, "#d39a55", 9, 0, 1, 4);
  return g.canvas;
}

// Keep a small set of reusable textures, independent of dates and traffic.
export function laneStyle(site: Cell, lane: NonNullable<Camp["street"]>) {
  const drain = lane.drainedAt == null ? "none" : lane.siltAt == null ? "clear" : "silt";
  return {
    turns: direction(site, lane.approach),
    drain,
    muddy: lane.runoffAt != null,
    gate: lane.gateAt != null,
  };
}

export function pavedLane({ turns, drain, muddy, gate }: ReturnType<typeof laneStyle>) {
  const g = surface(tile * 2, tile * 2);
  g.translate(tile, tile);
  g.rotate((turns * Math.PI) / 2);
  block(g, "#51483d", 5, -4, 16, 8);
  for (let x = 5; x < 21; x += 4) {
    block(g, "#e6d4aa", x, -3, 3, 3);
    block(g, "#bfaa8a", x, 1, 3, 2);
  }
  if (drain !== "none") {
    block(g, "#373931", 5, 4, 16, 4);
    block(g, drain === "silt" ? "#b47c44" : "#74cbd2", 5, 5, 16, 2);
  }
  if (muddy) {
    block(g, "#855130", 7, -2, 8, 4);
    block(g, "#a16a39", 12, 0, 7, 3);
    block(g, "#95b2a6", 9, -1, 4);
  }
  if (gate) {
    for (const y of [-6, 2]) {
      block(g, "#4b3229", 10, y, 4, 4);
      block(g, "#ffd584", 11, y + 1, 2, 2);
    }
  }
  return g.canvas;
}

export function bridgeDeck(mask: number) {
  const g = surface(tile, tile);
  g.translate(tile / 2, tile / 2);
  for (const side of [1, 2, 4, 8]) {
    if (mask & side) {
      block(g, "#49362b", 0, -5, 12, 10);
      for (let x = 0; x < 12; x += 3) {
        block(g, "#99613a", x, -4, 2, 8);
        block(g, "#e6b66f", x, -4, 1, 8);
      }
      for (const y of [-6, 4]) {
        block(g, "#382e25", 9, y, 3, 3);
        block(g, "#eed090", 9, y, 2);
      }
    }
    g.rotate(Math.PI / 2);
  }
  block(g, "#523826", -4, -4, 8, 8);
  for (let y = -4; y < 4; y += 2) block(g, "#d49a5d", -4, y, 8);
  return g.canvas;
}

export function grainBin(filled: boolean) {
  const g = surface(14, 17);
  const dark = "#473427";
  oval(g, "#28231677", 7, 15, 7, 2);
  block(g, dark, 2, 4, 10, 12);
  block(g, "#b47137", 3, 5, 8, 8);
  for (const x of [3, 6, 9]) block(g, "#e7a756", x, 5, 1, 8);
  for (const y of [7, 12]) block(g, "#72412b", 2, y, 10);
  block(g, dark, 4, 8, 6, 4);
  if (filled) oval(g, "#ffda62", 7, 10, 2, 1);
  for (let y = 0; y < 5; y++) {
    block(g, dark, 5 - y, y, 4 + 2 * y, 2);
    block(g, "#efb555", 6 - y, y, 2 + y);
    block(g, "#a76034", 8, y, y);
  }
  return g.canvas;
}
