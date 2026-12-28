import { Container, Sprite, Texture } from "pixi.js";
import { doorstep, food, fruitKind, stoneRing, tile, timberTree } from "./art";
import { footpathCrossings, footpathTile, roadMouths, trailStyle } from "./footpaths";
import { circumference, longitude } from "./frontier";
import type { fruitStock } from "./fruit";
import { cottage, earthworks } from "./home-art";
import {
  alive,
  type Camp,
  type Cell,
  campStatus,
  dependent,
  type HomePlan,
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
  const paths = new Map<string, Texture>();
  const mouths = new Map<string, Texture>();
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
  // Neighbors share these paintings, so they outlive any one frame.
  const cottages = new Map<HTMLCanvasElement, Texture>();
  const edges = new Map<string, Texture>();
  let beds = new Map<ShelterPlot, Texture>();
  let previous: World | undefined;
  let lastBounds = "";
  let previousStock: ReturnType<typeof fruitStock> | undefined;
  let previousVisitors: ReadonlyMap<string, number> | undefined;
  // Halls, mills, bins and wells that stand on the streets of the town plan.
  let solid: Sprite[] = [];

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
    // Plots where a well is the only thing in the yard.
    const wells = new Set<string>();
    // A home and a camp can share a plot. Up close, show one building.
    const standing = new Map<string, ShelterPlot>();

    function nearLot({ x, y }: Cell) {
      for (let i = x - 1; i <= x + 1; i++) {
        const column = planet ? longitude(i, circumference / tile) : i;
        for (let j = y - 1; j <= y + 1; j++) if (lots.has(`${column},${j}`)) return true;
      }
      return false;
    }

    // Leave the west edge for fruit and the front of the lot for the yard.
    // Beside a lone well a house takes the east half of the plot. An open frame
    // stays larger, with its nearest post behind the well.
    function building(
      sprite: Sprite,
      site: Cell,
      width: number,
      height: number,
      roofed: boolean,
      rise = height / 2,
    ) {
      if (plan) return;
      const key = plotKey(site);
      const west = branches.has(key) ? 8 : 0;
      const side = wells.has(key) ? (roofed ? wellSize : Math.max(west, 6)) : west;
      const front = yards.get(key) ?? (roofed ? 4 : 0);
      const scale = Math.min(1, (tile - side) / width, (tile - front) / height);
      sprite.scale.set(scale);
      sprite.x += side / 2;
      sprite.y += (rise - height / 2) * scale - front / 2;
    }

    function houseImage(plot: ShelterPlot) {
      const painting = cottage(plot);
      const image = cottages.get(painting) ?? pixelTexture(painting);
      cottages.set(painting, image);
      return image;
    }

    function edgeImage(home: HomePlan) {
      const { foundation, wall, opening, neighborId } = home;
      const key = [foundation?.from, wall?.from, neighborId !== null, opening?.from].join();
      const image = edges.get(key) ?? pixelTexture(earthworks(home));
      edges.set(key, image);
      return image;
    }

    function bed(plot: ShelterPlot, home: boolean) {
      const built = plot.parts.length || plot.gathered || plot.plan?.foundation || plot.plan?.wall;
      if (!built && !home) return;
      const key = plotKey(plot.site);
      const vacant = !plan && home && !plot.covered && !occupied.has(key);
      function put(image: Texture, anchor = 0.5) {
        const sprite = place(plot.site, image, anchor);
        if (vacant) {
          sprite.alpha = built ? 0.72 : 0.36;
          sprite.tint = 0xb6c4ac;
        }
        return sprite;
      }
      const replaced = (standing.get(key) ?? plot) !== plot;
      // Neighbors can share a wall. Keep it on the edge at full size, even if
      // the house shrinks or another building stands for the plot.
      if (!plan && plot.plan && (plot.covered || replaced)) put(edgeImage(plot.plan));
      if (replaced) return;
      // The town plan keeps the small house inside its walls.
      const house = plot.covered && !(plan && plot.plan);
      const image = house
        ? houseImage(plot)
        : (beds.get(plot) ?? pixelTexture(built ? drawBed(plot) : treeCover(plot)));
      if (!house) visible.set(plot, image);
      const sprite = put(image, house || !built ? 2 / 3 : 0.5);
      if (plot.covered) entrances.set(key, sprite);
      if (plan) sprite.alpha = built ? 0.44 : 0.16;
      else if (!built) building(sprite, plot.site, 30, 30, true, 22);
      // A cottage is 22 units wide under its eaves.
      else if (house) building(sprite, plot.site, 22, tile, true, 17);
      else building(sprite, plot.site, tile, tile, false);
    }

    function masonry(camp: Camp) {
      const stage = masonryStage(camp);
      if (!stage) return;
      const roofed = !!standing.get(plotKey(camp.site))?.covered;
      building(place(camp.site, walls[stage]), camp.site, tile, tile, roofed);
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

    const inUse = (camp: Camp) =>
      !camp.debris && !(camp.well && !camp.uses) && campStatus(camp, world.tick, false) !== "ruins";

    const crossings = wide ? null : footpathCrossings(world, camera.contains);

    function drawPaths(paved?: boolean) {
      if (!crossings) return;
      for (const at of crossings.values()) {
        const hasPaving = at.paved > 0;
        if (paved !== undefined && paved !== hasPaving) continue;
        const style = trailStyle(at.site);
        const key = `${at.worn}:${at.paved}:${style}`;
        const image = paths.get(key) ?? pixelTexture(footpathTile(at, style));
        paths.set(key, image);
        place(at.site, image);
      }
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
          const at = crossings?.get(plotKey(site));
          const worn = at ? at.worn & ~mask : 0;
          const paved = at ? at.paved & ~mask : 0;
          if (!worn && !paved) continue;
          const key = `${worn}:${paved}`;
          const mouth = mouths.get(key) ?? pixelTexture(roadMouths({ worn, paved }));
          mouths.set(key, mouth);
          place(site, mouth);
        }
      }
    }

    function drawCamp(camp: Camp, ruined: boolean) {
      const home = standing.get(plotKey(camp.site));
      // A roofed home covers the stones of a camp on its plot.
      if (!home || home === camp.shelter) {
        const stones = camp.debris
          ? plan
            ? debris
            : fallen[Number(camp.debris.pieces > 1)]
          : rings[Number(ruined)];
        const ring = place(camp.site, stones);
        if (plan) ring.alpha = 0.35;
        else {
          building(ring, camp.site, stones.width, stones.height, false);
          if (ruined || camp.debris) {
            ring.scale.set(ring.scale.x * (camp.debris ? 0.88 : 0.74));
            ring.alpha = camp.debris ? 0.5 : 0.36;
          }
        }
      }
      if (plan && camp.shelter) bed(camp.shelter, false);
    }

    function drawCrowns() {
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
    }

    // A paid street usually joins two camps, often under a fruit tree. On the
    // plan, lay those faint outlines first so that they cannot wash it out.
    const lifted = plan && !!world.footpaths?.some((path) => path.pavedAt != null);
    solid = [];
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
          if (!plot.covered) continue;
          place(plot.site, yard);
          standing.set(plotKey(plot.site), plot);
        }
        world.shelters?.forEach((_, i, plots) => {
          const p = world.people[i];
          if (p.goal && !alive(p)) return;
          if (p.base || dependent(world, p)) return;
          const home = plots[p.claim?.plotId ?? i];
          if (camera.contains(home.site)) occupied.add(plotKey(home.site));
        });
        for (const camp of world.camps ?? []) {
          if (!camera.contains(camp.site)) continue;
          const id = plotKey(camp.site);
          if (!lots.has(id)) lots.set(id, "camp");
          const busy =
            camp.field ||
            camp.soil?.clover ||
            camp.herd ||
            camp.handMill ||
            camp.granary ||
            visitors?.has(id);
          if (busy) yards.set(id, camp.well ? wellSize : 8);
          else if (camp.well) {
            wells.add(id);
            yards.set(id, 6);
          }
          // The shared roof wins, then a home's roof, then the frame in use.
          const { shelter } = camp;
          if (
            shelter &&
            inUse(camp) &&
            (shelter.covered || (shelter.parts.length && !standing.has(id)))
          )
            standing.set(id, shelter);
        }
        // Only the animals on the map need room. Most mounts are out of sight.
        for (const id of visitors?.keys() ?? []) if (!yards.has(id)) yards.set(id, 8);
        for (const patch of world.patches) {
          if (!camera.contains(patch.site) || (stock && !stock.has(patch.id))) continue;
          const id = plotKey(patch.site);
          if (lots.has(id) || patch.orchard) branches.add(id);
        }
        drawPaths();
        drawRoads();
      } else {
        for (const plot of homes) bed(plot, true);
        drawPaths(false);
        if (lifted) {
          for (const camp of world.camps ?? [])
            if (camera.contains(camp.site) && !(camp.well && !camp.uses))
              drawCamp(camp, campStatus(camp, tick, false) === "ruins");
          drawCrowns();
          drawPaths(true);
        }
      }
      const grounds: Camp[] = [];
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
        if (!lifted) drawCamp(camp, ruined);
        if (camp.roadworks && !ruined) place(camp.site, road);
        if (camp.street?.pavedAt != null && !ruined) {
          const style = laneStyle(camp.site, camp.street);
          const key = `${style.turns}:${style.drain}:${style.muddy}:${style.gate}`;
          const image = lanes.get(key) ?? pixelTexture(pavedLane(style));
          lanes.set(key, image);
          place(camp.site, image);
        }
        if (plan) masonry(camp);
        else grounds.push(camp);
      }
      // Up close, finish every lane and yard before raising the buildings. A
      // paved approach reaches into the next plot.
      if (!plan) {
        for (const plot of homes) bed(plot, true);
        for (const camp of grounds) {
          const { shelter, hall } = camp;
          if (shelter && inUse(camp) && !(hall && shelter.covered)) bed(shelter, false);
          masonry(camp);
        }
      }
      // A lane on the next plot can overlap the roof. Keep the hall and its
      // approach legible when looking down on a crowded neighborhood.
      if (plan) drawRoads();
      const streetTop = count;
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
          building(face, camp.site, hall.width, hall.height, true, hall.height * 0.68);
          entrances.set(plotKey(camp.site), face);
        }
        if (camp.handMill) yardWork(camp, "mill", mill);
        if (camp.granary) yardWork(camp, "bin", bins[Number(camp.granary.stock.length > 0)]);
      }
      if (plan) solid = shapes.slice(streetTop, count);
      if (!lifted) drawCrowns();
      if (plan)
        for (const camp of world.camps ?? [])
          if (camp.well && camp.uses === 0 && camera.contains(camp.site)) {
            const pool = place(camp.site, water);
            pool.scale.set(wellSize / water.width);
            solid.push(pool);
          }
    }
    for (let i = count; i < shapes.length; i++) {
      shapes[i].visible = false;
      shapes[i].texture = Texture.EMPTY;
    }
    for (const [plot, image] of beds) if (!visible.has(plot)) image.destroy(true);
    beds = visible;
  }

  function covers(x: number, y: number) {
    return solid.some((mark) => {
      const left = mark.x - mark.anchor.x * mark.width;
      const top = mark.y - mark.anchor.y * mark.height;
      return x >= left && x < left + mark.width && y >= top && y < top + mark.height;
    });
  }

  return { draw, fruit, entrances, covers };
}
