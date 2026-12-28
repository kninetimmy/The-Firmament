import { Container, Sprite } from "pixi.js";
import { sapling, tile, timberTree } from "./art";
import type { World } from "./model";
import { pixelTexture } from "./pixel-texture";
import type { TreeSite } from "./terrain";
import { wrap } from "./vegetation";

// The survey fixes the roots. The current settlement decides which ones still
// have space. Reuse the same small set of seasonal drawings at every zoom.
export function openForest(scene: Container, period: number) {
  const layer = scene.addChild(new Container());
  const shapes: Sprite[] = [];
  function art(season: World["season"]) {
    return [0, 1, 2, 3, 4].map((kind) =>
      pixelTexture(kind === 4 ? timberTree(false, season) : sapling(kind, season), true),
    );
  }
  const seasons = new Map<World["season"], ReturnType<typeof art>>();
  let previous: ReadonlySet<string> | undefined;
  let last = "";

  return (
    width: number,
    height: number,
    scale: number,
    season: World["season"],
    cleared: ReadonlySet<string>,
    revision: number,
    groves: Iterable<TreeSite[]>,
    opacity: number,
  ) => {
    layer.visible = scale > 0;
    layer.alpha = opacity;
    if (!layer.visible) return;
    const edge = (n: number) => Math.floor(n / (scale * tile * 4)) * 4;
    const left = edge(-scene.x) - 1;
    const top = edge(-scene.y) - 1;
    const right = edge(width - scene.x) + 5;
    const bottom = edge(height - scene.y) + 6;
    const key = [revision, season, left, top, right, bottom].join();
    if (key === last && cleared === previous) return;
    previous = cleared;
    last = key;
    const textures = seasons.get(season) ?? art(season);
    seasons.set(season, textures);
    const busy = (i: number, j: number) => cleared.has(`${period ? wrap(i, period) : i},${j}`);
    const rows: TreeSite[][] = [];
    for (const grove of groves) {
      for (const root of grove) {
        const [, x, y] = root;
        const i = Math.floor(x / tile);
        const j = Math.floor(y / tile);
        if (i < left || i > right || j < top || j > bottom || busy(i, j)) continue;
        rows[j - top] ??= [];
        rows[j - top].push(root);
      }
    }
    let count = 0;
    for (const row of rows) {
      if (!row) continue;
      // A crown from the next survey can reach north over the join.
      for (const [kind, x, y, height] of row.sort((a, b) => a[2] - b[2])) {
        const i = Math.floor(x / tile);
        const j = Math.floor(y / tile);
        shapes[count] ??= layer.addChild(new Sprite());
        const tree = shapes[count++];
        tree.visible = true;
        tree.texture = textures[kind];
        if (kind === 4) {
          tree.anchor.set(0.5, 0.8);
          tree.position.set(x, y);
          tree.scale.set(1);
          continue;
        }
        const west = busy(i - 1, j) || busy(i - 1, j - 1);
        const east = busy(i + 1, j) || busy(i + 1, j - 1);
        const north = busy(i, j - 1);
        const limit = Math.min(height, north ? 24 : west || east ? 31 : height);
        const h = busy(i, j - 2) ? Math.min(limit, ((y - j * tile + tile) * 44) / 37) : limit;
        const cx = (i + 0.5) * tile;
        tree.position.set((west && x < cx) || (east && x > cx) ? cx : x, north ? j * tile + 19 : y);
        tree.anchor.set(0.5, 37 / 44);
        tree.scale.set(h / 44);
      }
    }
    for (let i = count; i < shapes.length; i++) shapes[i].visible = false;
  };
}
