import { Container, Sprite, type Texture } from "pixi.js";
import { block, surface, tile } from "./art";
import { circumference, longitude } from "./frontier";
import type { World } from "./model";
import { pixelTexture } from "./pixel-texture";
import { water } from "./terrain";
import { grain, vegetation } from "./vegetation";

function glint(frame: number) {
  const g = surface(16, 8);
  const rise = Math.min(frame, 16 - frame);
  const x = 4 + Math.floor(frame / 3);
  const width = 1 + Math.floor(rise / 2);
  block(g, "#195c7c99", x - 2, 5, width + 1);
  block(g, "#acebdaca", x - 3, 4, width);
  if (rise > 2) block(g, "#e0f9d7", x + 1, 2, width);
  if (rise > 6) block(g, "#ffffdf", x + 2, 1, 1, 3);
  return pixelTexture(g.canvas);
}

function leaf(frame: number, season: World["season"]) {
  const g = surface(12, 12);
  const [shadow, , leaf, sun] = vegetation(season).leaves[0];
  const x = 2 + Math.floor(frame / 2) + Math.round(Math.sin(frame * 0.7));
  const y = 1 + Math.floor(frame * 0.55);
  const width = frame % 5 < 2 ? 1 : 3;
  block(g, shadow, x, y + 1, width);
  block(g, leaf, x, y, width);
  block(g, sun, x + 1, y - 1, 2);
  return pixelTexture(g.canvas);
}

// Use the visible terrain samples, never new region requests or a second clock.
export function openBreeze(
  scene: Container,
  groundAt?: (x: number, y: number) => string | undefined,
) {
  const layer = scene.addChild(new Container());
  const ripples = Array.from({ length: 16 }, (_, i) => glint(i));
  const leaves = new Map<World["season"], Texture[]>();
  const marks: Sprite[] = [];
  let last = 0;
  return (world: World, width: number, height: number, beat: number) => {
    layer.visible = !!beat;
    if (!beat || beat === last) return;
    last = beat;
    const span = scene.scale.x * tile;
    const left = Math.floor(-scene.x / span);
    const top = Math.floor(-scene.y / span);
    const right = Math.ceil((width - scene.x) / span);
    const bottom = Math.ceil((height - scene.y) / span);
    let count = 0;
    for (let y = top; y < bottom; y++) {
      for (let x = left; x < right; x++) {
        const east = world.wraps ? longitude(x, circumference / tile) : x;
        const sample = grain(world.seed ^ 73, east, y);
        if (sample > 0.23) continue;
        const code = world.terrain[y]?.[east] ?? groundAt?.(x, y);
        if (!code || code === "=") continue;
        const wet = water.includes(code);
        if (!wet && (sample > 0.08 || !".fgpm".includes(code))) continue;
        const phase = (beat + Math.floor(997 * sample)) % (wet ? 32 : 64);
        if (phase >= 16) continue;
        let frames = wet ? ripples : leaves.get(world.season);
        if (!frames) {
          frames = Array.from({ length: 16 }, (_, i) => leaf(i, world.season));
          leaves.set(world.season, frames);
        }
        marks[count] ??= layer.addChild(new Sprite());
        const mark = marks[count++];
        mark.visible = true;
        mark.texture = frames[phase];
        mark.anchor.set(0.5);
        mark.position.set((x + 0.5) * tile, (y + 0.5) * tile);
        mark.alpha = Math.min(1, phase / 3, (16 - phase) / 3);
      }
    }
    for (let i = count; i < marks.length; i++) marks[i].visible = false;
  };
}
