import { Container, Sprite, Texture } from "pixi.js";
import { doorstep, food, fruitKind, stoneRing, tile, timberTree } from "./art";
import { circumference, longitude } from "./frontier";
import type { fruitStock } from "./fruit";
import { type Cell, campStatus, dependent, type ShelterPlot, type World } from "./model";
import { pixelTexture } from "./pixel-texture";
import {
  bridgeDeck,
  gradedApproach,
  grainBin,
  handMill,
  laneStyle,
  mainStreet,
  masonryStage,
  pavedLane,
  spanMask,
  streetMask,
  townHall,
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

export function openSites(scene: Container, planet: boolean) {
  const layer = scene.addChild(new Container());
  const shapes: Sprite[] = [];
  const crops = new Map<string, Texture[]>();
  const rings = [pixelTexture(stoneRing(false)), pixelTexture(stoneRing(true))];
  const yard = pixelTexture(doorstep());
  const debris = pixelTexture(stoneRing(true, true));
  const stump = pixelTexture(timberTree(true));
  const road = pixelTexture(gradedApproach());
  const bridges = new Map<number, Texture>();
  const lanes = new Map<string, Texture>();
  const streets = new Map<number, Texture>();
  const hall = pixelTexture(townHall());
  const mill = pixelTexture(handMill());
  const bins = [pixelTexture(grainBin(false)), pixelTexture(grainBin(true))];
  const walls = {
    footing: pixelTexture(windbreak("footing")),
    brick: pixelTexture(windbreak("brick")),
    glazed: pixelTexture(windbreak("glazed")),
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
    plan = false,
  ) {
    const camera = visibleCells(width, height, scene.scale.x, scene.x, scene.y, planet);
    const key = `${camera.key}:${wide}:${!!stock}:${plan}`;
    if (previous === world && previousStock === stock && key === lastBounds) return;
    previous = world;
    previousStock = stock;
    lastBounds = key;
    let count = 0;
    function place(site: Cell, image: Texture, anchor = 0.5) {
      shapes[count] ??= layer.addChild(new Sprite());
      const shape = shapes[count++];
      shape.texture = image;
      shape.alpha = 1;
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
      const image = beds.get(plot) ?? pixelTexture(built ? drawBed(plot) : treeCover(plot));
      visible.set(plot, image);
      const sprite = place(plot.site, image, (plot.covered && !plot.plan) || !built ? 2 / 3 : 0.5);
      if (plan) sprite.alpha = built ? 0.44 : 0.16;
    }

    function drawRoads() {
      for (const camp of world.camps ?? []) {
        if (camp.mainRoad?.openedAt == null || campStatus(camp, world.tick, false) === "ruins")
          continue;
        const { course } = camp.mainRoad;
        for (const [i, site] of course.entries()) {
          if (!camera.contains(site)) continue;
          const mask = streetMask(course, i);
          const image = streets.get(mask) ?? pixelTexture(mainStreet(mask));
          streets.set(mask, image);
          place(site, image);
        }
      }
    }

    fruit.clear();
    // Region already has settlement counts. Reserve individual buildings for the local views.
    if (!wide) {
      const { tick, timberRegrowHours } = world;
      for (const cut of world.fellings ?? []) {
        if (timberRegrowHours && tick - cut.tick >= timberRegrowHours) continue;
        if (camera.contains(cut.site)) place(cut.site, stump);
      }
      const homes = [...visibleHomes(world, camera.contains)];
      if (!plan) {
        for (const plot of homes) if (plot.covered) place(plot.site, yard);
        drawRoads();
      }
      for (const plot of homes) bed(plot, true);
      for (const camp of world.camps ?? []) {
        const span = camp.roadworks?.bridge;
        if (span && camera.contains(span.deck)) {
          const mask = spanMask(camp.site, span.deck, span.landing);
          const image = bridges.get(mask) ?? pixelTexture(bridgeDeck(mask));
          bridges.set(mask, image);
          place(span.deck, image);
        }
        if (!camera.contains(camp.site) || (camp.well && !camp.uses)) continue;
        const ruined = campStatus(camp, world.tick, false) === "ruins";
        const ring = place(camp.site, camp.debris ? debris : rings[Number(ruined)]);
        if (plan) ring.alpha = 0.35;
        if (camp.shelter) bed(camp.shelter, false);
        if (camp.roadworks && !ruined) place(camp.site, road);
        if (camp.street?.pavedAt != null && !ruined) {
          const style = laneStyle(camp.site, camp.street);
          const key = `${style.turns}:${style.drain}:${style.muddy}:${style.gate}`;
          const image = lanes.get(key) ?? pixelTexture(pavedLane(style));
          lanes.set(key, image);
          place(camp.site, image);
        }
        const stage = masonryStage(camp);
        if (stage) place(camp.site, walls[stage]);
      }
      // A lane on the next plot can overlap the roof. Keep the hall and its
      // approach legible when looking down on a crowded neighborhood.
      if (plan) drawRoads();
      for (const camp of world.camps ?? []) {
        if (!camp.hall && !camp.handMill && !camp.granary) continue;
        if (!camera.contains(camp.site) || campStatus(camp, tick, false) === "ruins") continue;
        if (camp.hall && camp.shelter?.covered) place(camp.site, hall, 0.68);
        if (camp.handMill) {
          const stone = place(camp.site, mill);
          stone.x += camp.granary || camp.hall ? -7 : 7;
          stone.y += 5;
        }
        if (camp.granary) {
          const bin = place(camp.site, bins[Number(camp.granary.stock.length > 0)]);
          bin.x += camp.hall ? 10 : 8;
          bin.y += camp.hall ? 4 : -2;
        }
      }
      for (const patch of world.patches) {
        if (!camera.contains(patch.site)) continue;
        const sight = stock ? stock.get(patch.id) : patch;
        if (!sight) continue;
        const kind = `${fruitKind(patch)}:${world.season}`;
        let pair = crops.get(kind);
        if (!pair) {
          pair = [
            pixelTexture(food(patch, false, world.season)),
            pixelTexture(food(patch, true, world.season)),
          ];
          crops.set(kind, pair);
        }
        const crown = place(patch.site, pair[Number(sight.portions > 0)], 0.8);
        if (plan) crown.alpha = 0.18;
        fruit.set(patch.id, crown);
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
