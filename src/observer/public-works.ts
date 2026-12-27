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
