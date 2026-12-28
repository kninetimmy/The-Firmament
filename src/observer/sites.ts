import { Container, Sprite, Texture } from "pixi.js";
import { doorstep, food, fruitKind, stoneRing, tile, timberTree } from "./art";
import { circumference, longitude } from "./frontier";
import type { fruitStock } from "./fruit";
import {
  alive,
  type Camp,
  type Cell,
  campStatus,
  dependent,
  type ShelterPlot,
  type World,
} from "./model";
import { pixelTexture } from "./pixel-texture";
import { bough, fallenTimber, plotKey, wellSize, yardSlot } from "./plot-art";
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
  well,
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
      homes.set(plotKey(plot.site), plot);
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
  const fallen = [pixelTexture(fallenTimber(false)), pixelTexture(fallenTimber(true))];
  const stumps = new Map<World["season"], Texture>();
  const road = pixelTexture(gradedApproach());
  const bridges = new Map<number, Texture>();
  const lanes = new Map<string, Texture>();
  const streets = new Map<number, Texture>();
  const hall = pixelTexture(townHall());
  const mill = pixelTexture(handMill());
  const water = pixelTexture(well());
  const bins = [pixelTexture(grainBin(false)), pixelTexture(grainBin(true))];
  const walls = {
    footing: pixelTexture(windbreak("footing")),
    brick: pixelTexture(windbreak("brick")),
    glazed: pixelTexture(windbreak("glazed")),
  };
  const fruit = new Map<number, Sprite>();
  const entrances = new Map<string, Sprite>();
  let beds = new Map<ShelterPlot, Texture>();
  let previous: World | undefined;
  let lastBounds = "";
  let previousStock: ReturnType<typeof fruitStock> | undefined;
  let previousVisitors: ReadonlyMap<string, number> | undefined;

  function draw(
    world: World,
    width: number,
    height: number,
    wide: boolean,
    stock: ReturnType<typeof fruitStock> | undefined,
    plan = false,
    visitors?: ReadonlyMap<string, number>,
  ) {
    const camera = visibleCells(width, height, scene.scale.x, scene.x, scene.y, planet);
    const key = `${camera.key}:${wide}:${!!stock}:${plan}`;
    if (
      previous === world &&
      previousStock === stock &&
      previousVisitors === visitors &&
      key === lastBounds
    )
      return;
    previousVisitors = visitors;
    previous = world;
    previousStock = stock;
    lastBounds = key;
    let count = 0;
    function place(site: Cell, image: Texture, anchor = 0.5) {
      shapes[count] ??= layer.addChild(new Sprite());
      const shape = shapes[count++];
      shape.texture = image;
      shape.alpha = 1;
      shape.tint = 0xffffff;
      shape.scale.set(1);
      shape.visible = true;
      shape.anchor.set(0.5, anchor);
      shape.position.set((camera.column(site) + 0.5) * tile, (site.y + 0.5) * tile);
      return shape;
    }

    const visible = new Map<ShelterPlot, Texture>();
    const lots = new Map<string, "home" | "camp">();
    const branches = new Set<string>();
    const yards = new Map<string, number>();
    const occupied = new Set<string>();

    function nearLot({ x, y }: Cell) {
      for (let i = x - 1; i <= x + 1; i++) {
        const column = planet ? longitude(i, circumference / tile) : i;
        for (let j = y - 1; j <= y + 1; j++) if (lots.has(`${column},${j}`)) return true;
      }
      return false;
    }

    // Leave the west edge for fruit and the front of the lot for the yard.
    function building(
      sprite: Sprite,
      site: Cell,
      width: number,
      height: number,
      rise = height / 2,
    ) {
      if (plan) return;
      const key = plotKey(site);
      const side = branches.has(key) ? 8 : 0;
      const front = yards.get(key) ?? (rise > height / 2 ? 4 : 0);
      const scale = Math.min(1, (tile - side) / width, (tile - front) / height);
      sprite.scale.set(scale);
      sprite.x += side / 2;
      sprite.y += (rise - height / 2) * scale - front / 2;
    }

    function bed(plot: ShelterPlot, home: boolean) {
      const built = plot.parts.length || plot.gathered || plot.plan?.foundation || plot.plan?.wall;
      if (!built && !home) return;
      const image = beds.get(plot) ?? pixelTexture(built ? drawBed(plot) : treeCover(plot));
      visible.set(plot, image);
      const sprite = place(plot.site, image, (plot.covered && !plot.plan) || !built ? 2 / 3 : 0.5);
      if (plot.covered) entrances.set(plotKey(plot.site), sprite);
      if (plan) sprite.alpha = built ? 0.44 : 0.16;
      else {
        if (!built) building(sprite, plot.site, 30, 30, 22);
        else building(sprite, plot.site, tile, tile, plot.covered && !plot.plan ? 17 : 12);
        if (home && !plot.covered && !occupied.has(plotKey(plot.site))) {
          sprite.alpha = built ? 0.72 : 0.36;
          sprite.tint = 0xb6c4ac;
        }
      }
    }

    function yardWork(camp: Camp, kind: "bin" | "mill" | "well", image: Texture) {
      const sprite = place(camp.site, image);
      if (plan) {
        if (kind === "mill") {
          sprite.x += camp.granary || camp.hall ? -7 : 7;
          sprite.y += 5;
        } else {
          sprite.x += camp.hall ? 10 : 8;
          sprite.y += camp.hall ? 4 : -2;
        }
        return;
      }
      const slot = yardSlot(camp, kind, image, visitors?.get(plotKey(camp.site)));
      sprite.x += slot.x;
      sprite.y += slot.y;
      sprite.scale.set(slot.scale);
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
    entrances.clear();
    // Region already has settlement counts. Reserve individual buildings for the local views.
    if (!wide) {
      const { tick, timberRegrowHours } = world;
      let stump = stumps.get(world.season);
      for (const cut of world.fellings ?? []) {
        if (timberRegrowHours && tick - cut.tick >= timberRegrowHours) continue;
        if (!camera.contains(cut.site)) continue;
        if (!stump) {
          stump = pixelTexture(timberTree(true, world.season));
          stumps.set(world.season, stump);
        }
        place(cut.site, stump);
      }
      const homes = [...visibleHomes(world, camera.contains)];
      if (!plan) {
        for (const plot of homes) {
          lots.set(plotKey(plot.site), "home");
          if (plot.covered) place(plot.site, yard);
        }
        world.shelters?.forEach((_, i, plots) => {
          const p = world.people[i];
          if (p.goal && !alive(p)) return;
          if (p.mount && camera.contains(p.at)) yards.set(plotKey(p.at), 8);
          if (p.base || dependent(world, p)) return;
          const home = plots[p.claim?.plotId ?? i];
          if (camera.contains(home.site)) occupied.add(plotKey(home.site));
        });
        for (const camp of world.camps ?? []) {
          if (!camera.contains(camp.site)) continue;
          const id = plotKey(camp.site);
          if (!lots.has(id)) lots.set(id, "camp");
          if (
            camp.field ||
            camp.soil?.clover ||
            camp.herd ||
            camp.handMill ||
            camp.granary ||
            camp.well
          )
            yards.set(id, camp.well ? wellSize : 8);
        }
        for (const animal of world.wildlife ?? []) {
          const id = plotKey(animal.site);
          if (camera.contains(animal.site) && !yards.has(id)) yards.set(id, 8);
        }
        for (const patch of world.patches) {
          if (!camera.contains(patch.site) || (stock && !stock.has(patch.id))) continue;
          const id = plotKey(patch.site);
          if (lots.has(id) || patch.orchard) branches.add(id);
        }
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
        const stones = camp.debris
          ? plan
            ? debris
            : fallen[Number(camp.debris.pieces > 1)]
          : rings[Number(ruined)];
        const ring = place(camp.site, stones);
        if (plan) ring.alpha = 0.35;
        else {
          building(ring, camp.site, stones.width, stones.height);
          if (ruined || camp.debris) {
            ring.scale.set(ring.scale.x * (camp.debris ? 0.88 : 0.74));
            ring.alpha = camp.debris ? 0.5 : 0.36;
          }
        }
        if (plan && camp.shelter) bed(camp.shelter, false);
        if (camp.roadworks && !ruined) place(camp.site, road);
        if (camp.street?.pavedAt != null && !ruined) {
          const style = laneStyle(camp.site, camp.street);
          const key = `${style.turns}:${style.drain}:${style.muddy}:${style.gate}`;
          const image = lanes.get(key) ?? pixelTexture(pavedLane(style));
          lanes.set(key, image);
          place(camp.site, image);
        }
        const shelter = camp.shelter;
        if (!plan && !ruined && !camp.debris && shelter && !(camp.hall && shelter.covered))
          bed(shelter, false);
        const stage = masonryStage(camp);
        if (stage) building(place(camp.site, walls[stage]), camp.site, tile, tile);
      }
      // A lane on the next plot can overlap the roof. Keep the hall and its
      // approach legible when looking down on a crowded neighborhood.
      if (plan) drawRoads();
      for (const camp of world.camps ?? []) {
        if (!camp.hall && !camp.handMill && !camp.granary && !camp.well) continue;
        if (!camera.contains(camp.site)) continue;
        if (camp.well && !plan) {
          const id = plotKey(camp.site);
          if (camp.uses || lots.get(id) === "home" || visitors?.has(id))
            yardWork(camp, "well", water);
          else {
            const pool = place(camp.site, water);
            pool.scale.set(wellSize / water.width);
            if (branches.has(id)) pool.x += 4;
          }
        }
        if (campStatus(camp, tick, false) === "ruins") continue;
        if (camp.hall && camp.shelter?.covered) {
          const face = place(camp.site, hall, 0.68);
          building(face, camp.site, hall.width, hall.height, hall.height * 0.68);
          entrances.set(plotKey(camp.site), face);
        }
        if (camp.handMill) yardWork(camp, "mill", mill);
        if (camp.granary) yardWork(camp, "bin", bins[Number(camp.granary.stock.length > 0)]);
      }
      for (const patch of world.patches) {
        if (!camera.contains(patch.site)) continue;
        const sight = stock ? stock.get(patch.id) : patch;
        if (!sight) continue;
        const branch = branches.has(plotKey(patch.site));
        const kind = `${fruitKind(patch)}:${world.season}:${branch}`;
        let pair = crops.get(kind);
        if (!pair) {
          const drawFruit = branch ? bough : food;
          pair = [
            pixelTexture(drawFruit(patch, false, world.season)),
            pixelTexture(drawFruit(patch, true, world.season)),
          ];
          crops.set(kind, pair);
        }
        const crown = place(patch.site, pair[Number(sight.portions > 0)], 0.8);
        if (plan) crown.alpha = 0.18;
        else if (branch) {
          // Fruit picking and its highlight both use (sprite.x, sprite.y - 12).
          crown.anchor.y = 1.5;
          if (lots.has(plotKey(patch.site))) crown.x -= 8;
          crown.y += 6;
          crown.scale.y = 0.75;
        } else if (nearLot(patch.site)) {
          crown.scale.set(tile / crown.texture.width);
          crown.anchor.y = 1;
          crown.y += tile / 2;
        }
        fruit.set(patch.id, crown);
      }
      if (plan)
        for (const camp of world.camps ?? [])
          if (camp.well && camp.uses === 0 && camera.contains(camp.site))
            place(camp.site, water).scale.set(wellSize / water.width);
    }
    for (let i = count; i < shapes.length; i++) {
      shapes[i].visible = false;
      shapes[i].texture = Texture.EMPTY;
    }
    for (const [plot, image] of beds) if (!visible.has(plot)) image.destroy(true);
    beds = visible;
  }
  return { draw, fruit, entrances };
}
