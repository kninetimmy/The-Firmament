import { Container, Graphics, Sprite, type Texture } from "pixi.js";
import { tile } from "./art";
import { circumference, longitude } from "./frontier";
import { illustration } from "./illustration";
import type { Cell } from "./model";
import { pixelTexture } from "./pixel-texture";
import { plotKey } from "./plot-art";
import { isHole, outline, type Territory, type TerritoryIndex } from "./territories";

export type Size = { width: number; height: number };
// Something on the screen, by its middle.
export type Box = Cell & Size;
// A territory on the screen, and how much room its name takes.
export type Plate = {
  width: number;
  left: number;
  top: number;
  right: number;
  bottom: number;
  crown: number;
  foot: number;
};

const paper = "#fff8e7";
const nameHeight = 26;
// Names stay below the compass, the scale buttons and the ground readout.
const clearance = 70;
const margin = 8;
const gap = 5;
const clamp = (n: number, low: number, high: number) => Math.max(low, Math.min(n, high));

const overlaps = (a: Box, b: Box) =>
  Math.abs(a.x - b.x) < (a.width + b.width) / 2 && Math.abs(a.y - b.y) < (a.height + b.height) / 2;

// Earlier plates choose first. Each name tries the edges of its own ground, away
// from the people counts and the controls. One without room is folded into a neighbor's.
export function placeNames(
  plates: Plate[],
  badges: Cell[],
  controls: Box[],
  { width, height }: Size,
) {
  const names: (Box & { plate: number })[] = [];
  const fixed = [...controls, ...badges.map(({ x, y }) => ({ x, y, width: 46, height: 30 }))];
  const half = nameHeight / 2;
  return plates.map((plate, i): Cell | { under: number } | undefined => {
    const reach = plate.width / 2 + margin;
    const column = (x: number) => clamp(x, reach, Math.max(reach, width - reach));
    const above = plate.top - gap - half;
    const below = plate.bottom + gap + half;
    const middle = clamp((plate.top + plate.bottom) / 2, clearance + half, height - margin - half);
    const spots = [{ x: column(plate.crown), y: above }];
    // Keep the name in view while its northern border is off the screen.
    if (above - half < clearance && clearance + nameHeight <= plate.bottom)
      spots.push({
        x: column((Math.max(0, plate.left) + Math.min(width, plate.right)) / 2),
        y: clearance + half,
      });
    spots.push({ x: column(plate.foot), y: below });
    // Slide out from under a control, toward ground that still shows beside it.
    for (const { x, y } of [...spots]) {
      for (const box of controls) {
        if (!overlaps(box, { x, y, width: plate.width, height: nameHeight })) continue;
        const beside = (box.width + plate.width) / 2 + gap;
        const past = (box.height + nameHeight) / 2 + gap;
        if (plate.left < box.x - box.width / 2) spots.push({ x: column(box.x - beside), y });
        if (plate.right > box.x + box.width / 2) spots.push({ x: column(box.x + beside), y });
        if (plate.bottom > box.y + box.height / 2) spots.push({ x, y: box.y + past });
        if (plate.top < box.y - box.height / 2) spots.push({ x, y: box.y - past });
      }
    }
    spots.push(
      { x: column(plate.crown), y: above - nameHeight },
      { x: column(plate.foot), y: below + nameHeight },
      { x: column(plate.right + gap + plate.width / 2), y: middle },
      { x: column(plate.left - gap - plate.width / 2), y: middle },
    );
    let under: number | undefined;
    for (const { x, y } of spots) {
      if (y - half < clearance || y + half > height - margin) continue;
      const box = { x, y, width: plate.width, height: nameHeight };
      const neighbor = names.find((name) => overlaps(name, box));
      if (neighbor) under ??= neighbor.plate;
      else if (!fixed.some((other) => overlaps(other, box))) {
        names.push({ x, y, width: plate.width + gap, height: nameHeight + gap, plate: i });
        return { x, y };
      }
    }
    return under === undefined ? undefined : { under };
  });
}

// Slanted strokes in each claimant's ink. The count divides evenly into a plot,
// so the pattern runs on across neighboring plots.
function hatching(colors: string[]) {
  const g = illustration(tile, tile, 4);
  g.fillStyle = `${paper}66`;
  g.fillRect(0, 0, tile, tile);
  const spacing = tile / (2 * colors.length);
  g.lineWidth = spacing * 0.42;
  for (let i = 0; i < 4 * colors.length; i++) {
    const c = (i + 0.5) * spacing;
    g.beginPath();
    g.moveTo(c + 2, -2);
    g.lineTo(-2, c + 2);
    g.strokeStyle = colors[i % colors.length];
    g.stroke();
  }
  return pixelTexture(g.canvas, true);
}

type Shape = {
  territory: Territory;
  loops: { points: number[]; hole: boolean }[];
  ground: Container;
  tint: Graphics;
  border: Graphics;
  size?: number;
};
type Name = { button: HTMLButtonElement; label: HTMLElement; width: number; small: boolean };

export function openTerritoryMap(
  scene: Container,
  planet: boolean,
  layer: HTMLElement,
  choose: (territory: Territory, small: boolean) => void,
) {
  const grounds = scene.addChild(new Container());
  // Draw every border last, so that two towns can share an edge in both colors.
  const borders = scene.addChild(new Container());
  const mark = borders.addChild(new Graphics());
  mark.zIndex = 1;
  borders.sortableChildren = true;
  const shapes = new Map<string, Shape>();
  const labels = new Map<string, Name>();
  const hatches = new Map<string, Texture>();
  let index: TerritoryIndex | undefined;
  let ranked: Territory[] = [];
  let chosen: string | undefined;
  let home: string | undefined;
  let marked: Cell | undefined;
  let markSize: number | undefined;
  let lastWidth = 0;
  let lastView = "";
  let detailed = false;

  function forget(shape: Shape) {
    shape.ground.destroy({ children: true });
    shape.border.destroy();
    shapes.delete(shape.territory.key);
  }

  function clear() {
    for (const shape of shapes.values()) forget(shape);
    for (const { button } of labels.values()) button.remove();
    labels.clear();
    index = undefined;
    ranked = [];
    marked = undefined;
    markSize = undefined;
    detailed = false;
    grounds.visible = borders.visible = false;
  }

  // The picked territory and the selected person's own get the first choice of
  // space, then the larger ones.
  function update(next: TerritoryIndex, picked?: string, own?: string, site?: Cell) {
    if (index === next && chosen === picked && home === own && marked === site) return;
    lastView = "";
    if (index !== next) {
      index = next;
      for (const shape of shapes.values()) forget(shape);
      for (const [key, { button }] of labels) {
        if (next.seats.get(key)?.plots.length) continue;
        button.remove();
        labels.delete(key);
      }
    }
    chosen = picked;
    home = own;
    const rank = ({ key }: Territory) => (key === picked ? 0 : key === own ? 1 : 2);
    ranked = next.list
      .filter((t) => t.plots.length)
      .sort((a, b) => rank(a) - rank(b) || b.plots.length - a.plots.length);
    for (const [key, { button }] of labels)
      button.setAttribute("aria-pressed", String(key === chosen));
    if (marked !== site) markSize = undefined;
    marked = site;
  }

  function shapeOf(territory: Territory) {
    const known = shapes.get(territory.key);
    if (known) return known;
    const ground = grounds.addChild(new Container());
    territory.claims.forEach(({ site }, i) => {
      const claimants = index?.ground.get(plotKey(site)) ?? [];
      // The oldest claimant draws the hatching for everyone.
      if (claimants.length < 2 || claimants[0].territory !== territory) return;
      const colors = claimants.map((c) => c.territory.ink);
      const key = colors.join();
      const image = hatches.get(key) ?? hatching(colors);
      hatches.set(key, image);
      const sprite = ground.addChild(new Sprite(image));
      sprite.position.set(territory.plots[i].x * tile, territory.plots[i].y * tile);
    });
    const shape: Shape = {
      territory,
      loops: outline(territory.plots).map((loop) => ({
        points: loop.flatMap(({ x, y }) => [x * tile, y * tile]),
        hole: isHole(loop),
      })),
      ground,
      tint: ground.addChild(new Graphics()),
      border: borders.addChild(new Graphics()),
    };
    shapes.set(territory.key, shape);
    return shape;
  }

  // Lines keep a steady width on the screen. Redraw them only when the scale
  // has changed enough to notice.
  function paint({ territory, loops, tint, border }: Shape, size: number) {
    const pixels = 2 ** (size / 4);
    const unit = tile / pixels;
    const line = unit * clamp(pixels / 14, 1.3, 3);
    const band = unit * clamp(pixels / 4, 2, 11);
    const { ink, claims, plots, contested } = territory;
    tint.clear();
    border.clear();
    claims.forEach(({ site }, i) => {
      if ((index?.ground.get(plotKey(site))?.length ?? 0) > 1) return;
      tint.rect(plots[i].x * tile, plots[i].y * tile, tile, tile);
    });
    if (contested < plots.length) tint.fill({ color: ink, alpha: 0.13 });
    for (const { points } of loops)
      tint.poly(points).stroke({ color: paper, alpha: 0.9, width: 2 * (line + unit) });
    for (const { points, hole } of loops) {
      const alignment = hole ? 0 : 1;
      tint.poly(points).stroke({ color: ink, alpha: 0.3, width: line + band, alignment });
      border.poly(points).stroke({ color: ink, width: line, alignment });
    }
  }

  function nameOf(territory: Territory) {
    const known = labels.get(territory.key);
    if (known) return known;
    const button = document.createElement("button");
    button.type = "button";
    button.className = "territory";
    button.title = territory.name;
    button.style.setProperty("--territory", territory.ink);
    button.setAttribute("aria-pressed", String(territory.key === chosen));
    const label = document.createElement("span");
    label.textContent = territory.name;
    button.append(label);
    layer.append(button);
    const entry = { button, label, width: 0, small: false };
    button.onclick = () => {
      const current = index?.seats.get(territory.key);
      if (current) choose(current, entry.small);
    };
    labels.set(territory.key, entry);
    return entry;
  }

  function draw(scale: number, screen: Size, badges: Cell[], controls: Box[]) {
    if (!index) return;
    // Nothing here moves by itself. Leave the names alone until the view does.
    const { width, height } = screen;
    const view = JSON.stringify([scale, scene.x, scene.y, width, height, badges, controls]);
    if (view === lastView) return;
    lastView = view;
    const pixels = tile * scale;
    const size = Math.round(4 * Math.log2(pixels));
    // Below two pixels a plot, a name still finds the town.
    detailed = pixels >= 2;
    grounds.visible = borders.visible = detailed;
    // A narrow map shortens long names, so measure them again after a resize.
    if (screen.width !== lastWidth) {
      for (const { button } of labels.values()) button.remove();
      labels.clear();
    }
    lastWidth = screen.width;
    const middle = (screen.width / 2 - scene.x) / scale;
    const near = (x: number) => (planet ? middle + longitude(x - middle, circumference) : x);
    const shown: Name[] = [];
    const plates: Plate[] = [];
    for (const territory of ranked) {
      const { seat, box, crown, foot, key } = territory;
      const x = near((seat.x + 0.5) * tile) - tile / 2;
      const y = seat.y * tile;
      const across = (offset: number) => scene.x + (x + offset * tile) * scale;
      const down = (offset: number) => scene.y + (y + offset * tile) * scale;
      const [left, right, top, bottom] = [
        across(box.left),
        across(box.right),
        down(box.top),
        down(box.bottom),
      ];
      const visible = right > 0 && bottom > 0 && left < screen.width && top < screen.height;
      const drawn = shapes.get(key);
      if (drawn) drawn.ground.visible = drawn.border.visible = visible;
      if (!visible) continue;
      if (detailed) {
        const shape = shapeOf(territory);
        if (shape.size !== size) paint(shape, size);
        shape.size = size;
        shape.ground.position.set(x, y);
        shape.border.position.set(x, y);
      }
      const name = nameOf(territory);
      name.small = Math.max(right - left, bottom - top) < 48;
      shown.push(name);
      plates.push({
        width: name.width,
        left,
        right,
        top,
        bottom,
        crown: across(crown),
        foot: across(foot),
      });
    }
    // Measure after adding every new name, so that they share one layout.
    shown.forEach((name, i) => {
      name.width ||= name.button.offsetWidth;
      plates[i].width = name.width;
    });
    showNames(shown, placeNames(plates, badges, controls, screen));

    mark.visible = !!marked;
    if (!marked) return;
    if (markSize !== size) {
      const unit = tile / 2 ** (size / 4);
      mark.clear();
      for (const [color, width] of [
        ["#533819", 5],
        ["#ffe093", 2.5],
      ] as const)
        mark.rect(0, 0, tile, tile).stroke({ color, width: width * unit });
      markSize = size;
    }
    mark.position.set(near((marked.x + 0.5) * tile) - tile / 2, marked.y * tile);
  }

  function showNames(shown: Name[], spots: ReturnType<typeof placeNames>) {
    const folded = new Map<number, string[]>();
    spots.forEach((spot, i) => {
      if (!spot || !("under" in spot)) return;
      const others = folded.get(spot.under) ?? [];
      others.push(shown[i].label.textContent ?? "");
      folded.set(spot.under, others);
    });
    const placed = new Set<Name>();
    shown.forEach((name, i) => {
      const spot = spots[i];
      if (!spot || "under" in spot) return;
      placed.add(name);
      const { button, label } = name;
      const others = folded.get(i) ?? [];
      const more = others.length ? `+${others.length}` : "";
      if ((button.dataset.more ?? "") !== more) {
        if (more) button.dataset.more = more;
        else delete button.dataset.more;
        button.title = [label.textContent, ...others].join(" · ");
      }
      const transform = `translate(${Math.round(spot.x)}px, ${Math.round(spot.y)}px) translate(-50%, -50%)`;
      if (button.style.transform !== transform) button.style.transform = transform;
    });
    for (const name of labels.values()) {
      const hidden = !placed.has(name);
      if (name.button.hidden !== hidden) name.button.hidden = hidden;
    }
  }

  // The claimed plot at a point on the map. When plots are smaller than a
  // fingertip, accept the nearest claim within reach.
  function pick(x: number, y: number, reach: number): Cell | undefined {
    if (!detailed || !index) return;
    const column = Math.floor(x / tile);
    const row = Math.floor(y / tile);
    const at = (dx: number, dy: number) => ({
      x: planet ? longitude(column + dx, circumference / tile) : column + dx,
      y: row + dy,
    });
    if (index.ground.has(plotKey(at(0, 0)))) return at(0, 0);
    let nearest: Cell | undefined;
    let closest = scene.scale.x * tile < 24 ? reach : 0;
    const around = Math.ceil(closest / tile);
    for (let dx = -around; dx <= around; dx++) {
      for (let dy = -around; dy <= around; dy++) {
        if (!index.ground.has(plotKey(at(dx, dy)))) continue;
        const beside = Math.abs((column + dx + 0.5) * tile - x) - tile / 2;
        const past = Math.abs((row + dy + 0.5) * tile - y) - tile / 2;
        const distance = Math.hypot(Math.max(0, beside), Math.max(0, past));
        if (distance >= closest) continue;
        nearest = at(dx, dy);
        closest = distance;
      }
    }
    return nearest;
  }

  clear();
  return { update, draw, pick, clear };
}
