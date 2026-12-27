import { Container, Sprite, Texture } from "pixi.js";
import { food, fruitKind, stoneRing, tile, timberTree } from "./art";
import { circumference, longitude } from "./frontier";
import type { fruitStock } from "./fruit";
import { type Cell, campStatus, dependent, type ShelterPlot, type World } from "./model";
import {
  bridgeDeck,
  gradedApproach,
  grainBin,
  laneStyle,
  masonryStage,
  pavedLane,
  spanMask,
  windbreak,
} from "./public-works";
import { drawBed, treeCover } from "./shelters";

// Pad by two cells for crowns, roofs and the raised touch target above a tree.
export function visibleCells(
  width: number,
  height: number,
  scale: number,
  x: number,
  y: number,
  planet: boolean,
) {
  const edge = (value: number) => Math.floor(value / (scale * tile * 8)) * 8;
  const left = edge(-x) - 2;
  const top = edge(-y) - 2;
  const right = edge(width - x) + 10;
  const bottom = edge(height - y) + 10;
  const middle = (left + right) / 2;
  const column = (site: Cell) =>
    planet ? middle + longitude(site.x - middle, circumference / tile) : site.x;
  function contains(site: Cell) {
    if (site.y < top || site.y > bottom) return false;
    const cx = column(site);
    return cx >= left && cx <= right;
  }
  return { key: [left, top, right, bottom].join(), contains, column };
}

// The journal keeps a bed per person. Several generations can reuse one site.
export function visibleHomes(world: World, contains: (site: Cell) => boolean) {
  const homes = new Map<string, ShelterPlot>();
  world.shelters?.forEach((plot, i) => {
    if (contains(plot.site) && !dependent(world, world.people[i]))
      homes.set(`${plot.site.x},${plot.site.y}`, plot);
  });
  return homes.values();
}

function texture(canvas: HTMLCanvasElement) {
  const image = Texture.from(canvas);
  image.source.scaleMode = "nearest";
  return image;
}

export function openSites(scene: Container, planet: boolean) {
  const layer = scene.addChild(new Container());
  const shapes: Sprite[] = [];
  const crops = new Map<string, Texture[]>();
  const rings = [texture(stoneRing(false)), texture(stoneRing(true))];
  const debris = texture(stoneRing(true, true));
  const stump = texture(timberTree(true));
  const road = texture(gradedApproach());
  const bridges = new Map<number, Texture>();
  const lanes = new Map<string, Texture>();
  const bins = [texture(grainBin(false)), texture(grainBin(true))];
  const walls = {
    footing: texture(windbreak("footing")),
    brick: texture(windbreak("brick")),
    glazed: texture(windbreak("glazed")),
  };
  const fruit = new Map<number, Sprite>();
  let beds = new Map<ShelterPlot, Texture>();
  let previous: World | undefined;
  let lastBounds = "";
  let previousStock: ReturnType<typeof fruitStock> | undefined;

  function draw(
    world: World,
    width: number,
    height: number,
    wide: boolean,
    stock: ReturnType<typeof fruitStock> | undefined,
  ) {
    const camera = visibleCells(width, height, scene.scale.x, scene.x, scene.y, planet);
    const key = `${camera.key}:${wide}:${!!stock}`;
    if (previous === world && previousStock === stock && key === lastBounds) return;
    previous = world;
    previousStock = stock;
    lastBounds = key;
    let count = 0;
    function place(site: Cell, image: Texture, anchor = 0.5) {
      shapes[count] ??= layer.addChild(new Sprite());
      const shape = shapes[count++];
      shape.texture = image;
      shape.scale.set(image === stump ? tile / image.width : 1);
      shape.visible = true;
      shape.anchor.set(0.5, anchor);
      shape.position.set((camera.column(site) + 0.5) * tile, (site.y + 0.5) * tile);
      return shape;
    }

    const visible = new Map<ShelterPlot, Texture>();
    function bed(plot: ShelterPlot, home: boolean) {
      const built = plot.parts.length || plot.gathered || plot.plan?.foundation || plot.plan?.wall;
      if (!built && !home) return;
      const image = beds.get(plot) ?? texture(built ? drawBed(plot) : treeCover(plot));
      visible.set(plot, image);
      place(plot.site, image, (plot.covered && !plot.plan) || !built ? 2 / 3 : 0.5);
    }

    fruit.clear();
    // Region already has settlement counts. Reserve individual buildings for the local views.
    if (!wide) {
      const { tick, timberRegrowHours } = world;
      for (const cut of world.fellings ?? []) {
        if (timberRegrowHours && tick - cut.tick >= timberRegrowHours) continue;
        if (camera.contains(cut.site)) place(cut.site, stump);
      }
      for (const plot of visibleHomes(world, camera.contains)) bed(plot, true);
      for (const camp of world.camps ?? []) {
        const span = camp.roadworks?.bridge;
        if (span && camera.contains(span.deck)) {
          const mask = spanMask(camp.site, span.deck, span.landing);
          const image = bridges.get(mask) ?? texture(bridgeDeck(mask));
          bridges.set(mask, image);
          place(span.deck, image);
        }
        if (!camera.contains(camp.site) || (camp.well && !camp.uses)) continue;
        const ruined = campStatus(camp, world.tick, false) === "ruins";
        place(camp.site, camp.debris ? debris : rings[Number(ruined)]);
        if (camp.shelter) bed(camp.shelter, false);
        if (camp.roadworks && !ruined) place(camp.site, road);
        if (camp.street?.pavedAt != null && !ruined) {
          const style = laneStyle(camp.site, camp.street);
          const key = `${style.turns}:${style.drain}:${style.muddy}:${style.gate}`;
          const image = lanes.get(key) ?? texture(pavedLane(style));
          lanes.set(key, image);
          place(camp.site, image);
        }
        const stage = masonryStage(camp);
        if (stage) place(camp.site, walls[stage]);
        if (camp.granary && !ruined) {
          const bin = place(camp.site, bins[Number(camp.granary.stock.length > 0)]);
          bin.x += 8;
          bin.y -= 2;
        }
      }
      for (const patch of world.patches) {
        if (!camera.contains(patch.site)) continue;
        const sight = stock ? stock.get(patch.id) : patch;
        if (!sight) continue;
        const kind = fruitKind(patch);
        let pair = crops.get(kind);
        if (!pair) {
          pair = [texture(food(patch, false)), texture(food(patch, true))];
          crops.set(kind, pair);
        }
        fruit.set(patch.id, place(patch.site, pair[Number(sight.portions > 0)], 0.8));
      }
    }
    for (let i = count; i < shapes.length; i++) {
      shapes[i].visible = false;
      shapes[i].texture = Texture.EMPTY;
    }
    for (const [plot, image] of beds) if (!visible.has(plot)) image.destroy(true);
    beds = visible;
  }
  return { draw, fruit };
}
