import { Application, Container, Graphics, Sprite, Texture } from "pixi.js";
import { firelight, food, fruitKind, landscape, margin, stoneRing, tile, timberTree } from "./art";
import { atSea, boat, crewAtSea, ship } from "./boat";
import { countryside } from "./countryside";
import { walker } from "./forager";
import { circumference, extent, longitude, openFrontier } from "./frontier";
import { foodWalkTarget, fruitLabel, fruitStock } from "./fruit";
import { mapGestures } from "./gestures";
import { openGroups } from "./groups";
import {
  alive,
  type Camp,
  campLabel,
  type Cell,
  dependent,
  element,
  type Frame,
  hearths,
  isPlanet,
  type Person,
  residents,
  type ShelterPlot,
  type World,
} from "./model";
import { doorways, drawBed, treeCover } from "./shelters";

function sprite(canvas: HTMLCanvasElement) {
  const texture = Texture.from(canvas);
  texture.source.scaleMode = "nearest";
  return new Sprite(texture);
}

const center = (coord: number) => (coord + 0.5) * tile;
const clamp = (n: number, low: number, high: number) => Math.max(low, Math.min(n, high));

export function coastalView({ coastalFounders, people }: World) {
  if (coastalFounders === undefined) return;
  const founders = people.slice(0, coastalFounders);
  const span = (axis: keyof Cell) => {
    const values = founders.map((p) => p.home[axis]);
    const low = Math.min(...values);
    const high = Math.max(...values);
    return { middle: center((low + high) / 2), size: (high - low + 1) * tile };
  };
  const x = span("x");
  const y = span("y");
  return {
    focus: { x: x.middle, y: y.middle },
    // Leave room for group badges and the map controls on each edge.
    scale: (width: number, height: number) => 0.7 * Math.min(width / x.size, height / y.size),
  };
}

export function travelCourse(person: Person) {
  const trip = person.trek?.caravan;
  if (trip?.trade && person.road?.stop) return person.road.course.slice(person.road.stop.index);
  return trip && !trip.trade && trip.course.length > 1 ? trip.course : person.road?.course;
}

// Wrap steps, not vertices. Project the whole line from its first cell when panning.
export function routePoints(course: Cell[], planet: boolean) {
  const points = [0, 0];
  let x = 0;
  for (let i = 1; i < course.length; i++) {
    const dx = (course[i].x - course[i - 1].x) * tile;
    x += planet ? longitude(dx) : dx;
    points.push(x, (course[i].y - course[0].y) * tile);
  }
  return points;
}

export async function openMap(
  initial: Frame,
  select: (id: number) => void,
  inspectCamp: (camp: Camp) => void,
) {
  const root = element("map");
  const labels = element("markers");
  const groups = element("groups");
  const scales = element("scales").querySelectorAll("button");
  labels.classList.toggle("crowded", initial.world.people.length > 4);
  const app = new Application();
  await app.init({ resizeTo: root, background: "#244c3d", preference: "webgl" });
  root.append(app.canvas);
  const scene = app.stage.addChild(new Container());
  const planet = isPlanet(initial.world);
  const frontier = initial.world.rules.startsWith("frontier-")
    ? openFrontier(scene, planet, !!initial.world.fellings, initial.world.seed)
    : null;
  frontier?.setSeason(initial.world.season);
  const land = scene.addChild(sprite(landscape(initial.world)));
  const seasons = new Map([[initial.world.season, land.texture]]);
  const width = land.width - 2 * margin;
  const height = land.height - 2 * margin;
  land.position.set(-margin, -margin);
  let frame = initial;
  let homes = doorways(initial.world);
  let selected = 0;
  let following = false;
  const coast = coastalView(initial.world);
  const home = coast?.focus ?? { x: width / 2, y: height / 2 };
  let focus = { ...home };
  const town = frontier ? 0.75 : 1;
  let movedAt = 0;
  const base = () =>
    Math.min(app.screen.width / (width - tile * 3), app.screen.height / (height - tile * 2));
  const homeZoom = () => (coast ? coast.scale(app.screen.width, app.screen.height) / base() : town);
  let fitting = !!coast;
  // Zero fits the entire frontier on resize while retaining the previous local focus.
  let zoom = homeZoom();
  new ResizeObserver(() => {
    app.resize();
    if (fitting) zoom = homeZoom();
  }).observe(root);
  const minimum = () => {
    if (planet)
      return (0.92 * Math.min(app.screen.width / 2, app.screen.height)) / (2 * extent * base());
    return frontier
      ? (0.8 * Math.min(app.screen.width, app.screen.height)) / (2 * extent * base())
      : 0.8;
  };
  const scale = () => Math.max(zoom, minimum()) * base();
  const level = () =>
    zoom < 0.1 ? "world" : zoom < 0.55 ? "region" : zoom < 1.4 ? "town" : "person";
  const drawGroups = openGroups((at) => {
    follow(false);
    focus = { x: center(at.x), y: center(at.y) };
    zoom = level() === "world" ? 0.2 : town;
  });
  const route = scene.addChild(new Graphics());
  let course: Cell[] | undefined;
  function showRoute(next: Cell[] | undefined) {
    if (next === course) return;
    if (
      next &&
      course?.length === next.length &&
      course.every((cell, i) => cell.x === next[i].x && cell.y === next[i].y)
    )
      return;
    course = next;
    route.clear();
    if (!course || course.length < 2) return;
    const points = routePoints(course, planet);
    route
      .poly(points, false)
      .stroke({ color: 0x65472d, alpha: 0.7, width: 4, join: "round" })
      .poly(points, false)
      .stroke({ color: 0xffdf91, alpha: 0.95, pixelLine: true });
  }

  const ring = scene
    .addChild(new Graphics())
    .ellipse(0, 0, 15, 7)
    .stroke({ color: 0x794c26, width: 3 })
    .ellipse(0, 0, 15, 7)
    .stroke({ color: 0xffeb87, width: 2 });

  const sites = scene.addChild(new Container());
  const stumps: Sprite[] = [];
  let cuts = initial.world.fellings ?? [];
  const stump = timberTree(true);
  const beds: Map<number, Sprite>[] = [];
  element("locate-bed").onclick = () => {
    const plot = frame.world.people[selected].claim?.plotId ?? selected;
    locate(frame.world.people[plot].home);
  };
  element("locate-base").onclick = () => {
    const base = frame.world.people[selected].base;
    if (base) locate(base.site);
  };
  function locate(site: Cell) {
    follow(false);
    focus = { x: center(site.x), y: center(site.y) };
    zoom = 2;
  }

  const records: ReturnType<typeof addCamp>[] = [];
  let rings: HTMLCanvasElement[] | undefined;
  function addCamp({ site }: Camp) {
    rings ??= [stoneRing(false), stoneRing(true)];
    const shapes = rings.map((ring) => {
      const stones = sites.addChild(sprite(ring));
      stones.anchor.set(0.5);
      stones.position.set(center(site.x), center(site.y));
      return stones;
    });
    const button = document.createElement("button");
    button.type = "button";
    button.onclick = () => locate(site);
    const heading = document.createElement("strong");
    const origin = document.createElement("span");
    const history = document.createElement("span");
    button.append(heading, origin, history);
    element("camp-list").append(button);
    return { shapes, heading, origin, history, button, stages: new Map<number, Sprite>() };
  }

  const groves = scene.addChild(new Container());
  const crops = new Map<string, HTMLCanvasElement[]>();
  function addPatch(patch: Frame["world"]["patches"][number]) {
    const kind = fruitKind(patch);
    let images = crops.get(kind);
    if (!images) {
      images = [food(patch, false), food(patch, true)];
      crops.set(kind, images);
    }
    return images.map((image) => {
      const bush = groves.addChild(sprite(image));
      bush.anchor.set(0.5, 0.8);
      bush.position.set(center(patch.site.x), center(patch.site.y));
      return bush;
    });
  }
  const patches = initial.world.patches.map(addPatch);
  const patchNote = element("patch-note");
  const highlight = groves
    .addChild(new Graphics())
    .circle(0, 0, 19)
    .stroke({ color: 0x533819, width: 4 })
    .circle(0, 0, 19)
    .stroke({ color: 0xffe093, width: 2 });
  let inspected: number | undefined;
  const actual = element("actual-fruit");
  const remembered = element("remembered-fruit");
  let useMemory = false;
  let stock = fruitStock(frame.world);

  function showFruit(memory: boolean) {
    useMemory = memory;
    const person = frame.world.people[selected];
    stock = fruitStock(frame.world, memory ? person : undefined);
    actual.setAttribute("aria-pressed", String(!memory));
    remembered.setAttribute("aria-pressed", String(memory));
    remembered.textContent = `${person.name}’s memory`;
    if (inspected !== undefined && !stock.has(inspected)) inspected = undefined;
    for (const patch of frame.world.patches) patches[patch.id] ??= addPatch(patch);
    patches.forEach(([bare, full], id) => {
      const sight = stock.get(id);
      bare.visible = sight?.portions === 0;
      full.visible = !!sight?.portions;
    });
  }

  function switchFruit(memory: boolean) {
    inspected ??= foodWalkTarget(frame.world.people[selected].goal);
    showFruit(memory);
  }
  actual.onclick = () => switchFruit(false);
  remembered.onclick = () => switchFruit(true);

  // The canopy is above its ground cell. Prefer the nearest one when touch targets overlap.
  function inspectFruit(e: PointerEvent) {
    inspected = undefined;
    if (level() === "world" || level() === "region") return;
    const box = root.getBoundingClientRect();
    const s = scene.scale.x;
    let nearest = Math.max(e.pointerType === "touch" ? 18 : 8, 20 * s);
    for (const id of stock.keys()) {
      const { x, y } = patches[id][0];
      const distance = Math.hypot(
        e.clientX - box.left - scene.x - x * s,
        e.clientY - box.top - scene.y - (y - 12) * s,
      );
      if (distance < nearest) {
        inspected = id;
        nearest = distance;
      }
    }
  }

  const outdoors = countryside(scene);
  const people = scene.addChild(new Container());
  function addWalker(p: Person) {
    const figure = walker(p.id);
    people.addChild(figure.body);
    const tag = document.createElement("button");
    tag.type = "button";
    tag.className = "tag";
    tag.append(document.createElement("span"));
    tag.onclick = (event) => {
      if (event.detail === 0 || p.id !== selected) return select(p.id);
      const here = occupants(selected);
      select((here.find((q) => q.id > selected) ?? here[0]).id);
    };
    labels.append(tag);
    return {
      ...figure,
      tag,
      from: p.at,
      ember: undefined as Sprite | undefined,
      boat: undefined as ReturnType<typeof boat> | undefined,
      ship: undefined as ReturnType<typeof ship> | undefined,
    };
  }
  const walkers = initial.world.people.map(addWalker);
  const hearthSprites: Sprite[] = [];
  const flames = (["flame", "embers", "ash"] as const).map((state) => {
    const image = Texture.from(firelight(state));
    image.source.scaleMode = "nearest";
    return image;
  });

  function occupants(id: number) {
    const { at } = frame.world.people[id];
    return frame.world.people.filter((p) => alive(p) && p.at.x === at.x && p.at.y === at.y);
  }

  // Journal jumps can revisit a frame before the beam or roof went up.
  function drawStage(bed: ShelterPlot, stages: Map<number, Sprite>, home = false) {
    const stage = bed.parts.length * 2 + Number(bed.gathered);
    for (const [key, shape] of stages) shape.visible = key === stage;
    if ((!home && !stage) || stages.has(stage)) return;
    const shape = sites.addChild(sprite(stage ? drawBed(bed) : treeCover(bed)));
    shape.anchor.set(0.5, bed.covered || !stage ? 2 / 3 : 0.5);
    shape.position.set(center(bed.site.x), center(bed.site.y));
    stages.set(stage, shape);
  }

  function update(next: Frame, id: number) {
    if (next.world.season !== frame.world.season) {
      frontier?.setSeason(next.world.season);
      let texture = seasons.get(next.world.season);
      if (!texture) {
        texture = Texture.from(landscape(next.world));
        texture.source.scaleMode = "nearest";
        seasons.set(next.world.season, texture);
      }
      land.texture = texture;
    }
    if (id !== selected || next.world.tick < frame.world.tick) inspected = undefined;
    selected = id;
    for (const p of next.world.people.slice(walkers.length)) walkers.push(addWalker(p));
    if (next.world.tick !== frame.world.tick) {
      movedAt = performance.now();
      for (const p of next.world.people) {
        const person = walkers[p.id];
        const prior = frame.world.people[p.id];
        person.from =
          next.world.tick === frame.world.tick + 1 &&
          !(prior?.crossing && atSea(prior) && !atSea(p)) &&
          !(prior?.voyage && !p.voyage) &&
          prior?.voyage?.ashore == null &&
          p.voyage?.ashore == null
            ? (prior?.at ?? p.at)
            : p.at;
        if (planet) {
          const dx = longitude(person.from.x - p.at.x, circumference / tile);
          person.from = { x: p.at.x + dx, y: person.from.y };
        }
        person.face(person.from, p.at);
      }
    }
    if (next.paused || next.tickMs !== frame.tickMs) movedAt = -Infinity;
    frame = next;
    showRoute(travelCourse(frame.world.people[selected]));
    outdoors.update(frame.world, selected);
    homes = doorways(frame.world);
    const fires = hearths(frame.world);
    for (const shape of hearthSprites.slice(fires.length)) shape.visible = false;
    fires.forEach((fire, i) => {
      const site = fire.campSite ?? frame.world.people[fire.plotId].home;
      hearthSprites[i] ??= people.addChild(new Sprite());
      const hearth = hearthSprites[i];
      hearth.visible = true;
      hearth.anchor.set(0.5, 0.8);
      hearth.position.set(center(site.x) + 14, center(site.y) + 6);
      const left = fire.outAt - frame.world.tick;
      hearth.texture = flames[left <= 0 ? 2 : left <= 2 ? 1 : 0];
    });
    // The terrain already shows each standing stem. Cover it only while the
    // stump is present at the selected hour, including on a visit to the past.
    const { fellings = [], tick, timberRegrowHours } = frame.world;
    cuts = timberRegrowHours
      ? fellings.filter((cut) => tick - cut.tick < timberRegrowHours)
      : fellings;
    for (const shape of stumps.slice(cuts.length)) shape.visible = false;
    cuts.forEach(({ site }, i) => {
      if (!stumps[i]) {
        const shape = sites.addChildAt(sprite(stump), 0);
        shape.width = shape.height = tile;
        stumps.push(shape);
      }
      stumps[i].position.set(site.x * tile, site.y * tile);
      stumps[i].visible = true;
    });
    for (const stages of beds.slice(frame.world.people.length))
      for (const shape of stages.values()) shape.visible = false;
    frame.world.shelters?.forEach((bed, i) => {
      beds[i] ??= new Map();
      if (dependent(frame.world, frame.world.people[i])) {
        for (const shape of beds[i].values()) shape.visible = false;
      } else drawStage(bed, beds[i], true);
    });
    // Camps and patches are appended in discovery order. A past frame may
    // predate some of the sprites already allocated for the live world.
    const campCount = frame.world.camps?.length ?? 0;
    element("camp-records").hidden = campCount === 0;
    for (const record of records.slice(campCount)) {
      record.button.hidden = true;
      for (const sprite of record.shapes) sprite.visible = false;
      for (const sprite of record.stages.values()) sprite.visible = false;
    }
    frame.world.camps?.forEach((camp, i) => {
      const { site, lastUsed, uses, decayHours, well, builderId, founded } = camp;
      records[i] ??= addCamp(camp);
      const { shapes, heading, origin, history, button, stages } = records[i];
      button.hidden = false;
      if (well && uses === 0) {
        for (const shape of shapes) shape.visible = false;
        for (const shape of stages.values()) shape.visible = false;
        button.classList.remove("ruin");
        heading.textContent = `${campLabel(camp, tick)} (${site.x}, ${site.y}) · Locate`;
        origin.textContent = `Dug by ${frame.world.people[well.diggerId].name} at H${well.dugAt}`;
        history.textContent = "Fresh water";
        return;
      }
      if (camp.shelter) drawStage(camp.shelter, stages);
      origin.textContent = `First cleared by ${frame.world.people[builderId].name} at H${founded}`;
      const ruins = frame.world.tick - lastUsed >= decayHours;
      shapes[0].visible = !ruins;
      shapes[1].visible = ruins;
      button.classList.toggle("ruin", ruins);
      const based = residents(frame.world, site);
      const kind = ruins
        ? "Stone ring"
        : camp.shelter?.covered
          ? "Roofed camp"
          : based.length
            ? "Base"
            : "Camp";
      heading.textContent = `${kind} (${site.x}, ${site.y}) · Locate`;
      const known = frame.world.people.filter((p) =>
        p.sites?.some((s) => s.site.x === site.x && s.site.y === site.y),
      );
      const names = known.map((p) => p.name).join(", ");
      history.textContent =
        `${uses} ${uses === 1 ? "use" : "uses"} · Last used H${lastUsed} · ` +
        (based.length
          ? `Base for ${based.map((p) => p.name).join(", ")}`
          : names
            ? `Remembered by ${names}`
            : "Nobody remembers");
    });
    showFruit(useMemory);
    walkers.forEach((walker, i) => {
      const { tag, body } = walker;
      const p = frame.world.people[i];
      const living = !!p && alive(p);
      const crew = living ? crewAtSea(p, frame.world.people) : undefined;
      const afloat = living && (!!crew || (!!p.voyage && p.voyage.ashore == null));
      body.visible = living && !afloat;
      if (crew?.captainId === i && !walker.ship) {
        walker.ship = ship(planet);
        people.addChild(walker.ship.body);
      }
      walker.ship?.update(p, crew, selected);
      if (living && p.voyage && walker.boat?.timber !== (p.boat?.timber ?? false)) {
        walker.boat?.body.destroy({ children: true });
        walker.boat = boat(p.boat?.timber ?? false);
        people.addChild(walker.boat.body);
      }
      if (walker.boat) {
        walker.boat.body.visible = living && !!p.voyage;
        walker.boat.paddler.visible = afloat;
        walker.boat.body.zIndex = i === selected ? 1 : 0;
      }
      if (body.visible && p.ember && !walker.ember) {
        walker.ember = people.addChild(new Sprite(flames[1]));
        walker.ember.anchor.set(0.5, 0.75);
        walker.ember.scale.set(0.7);
        walker.ember.zIndex = 2;
      }
      if (walker.ember) walker.ember.visible = body.visible && !!p.ember;
      tag.hidden = !living;
      if (!living) return;
      const others = occupants(i).length - 1;
      tag.children[0].textContent = p.name + (others ? ` +${others}` : "");
      tag.children[0].setAttribute("data-action", p.goal.action);
      tag.setAttribute(
        "aria-label",
        `${p.name} · ${crew ? "Aboard a ship · " : afloat ? "Aboard a boat · " : ""}${p.goal.action}`,
      );
      tag.setAttribute("aria-pressed", String(i === selected));
      body.zIndex = i === selected ? 1 : 0;
    });
  }

  function follow(value: boolean) {
    inspected = undefined;
    fitting = false;
    following = value;
    const button = element("follow");
    button.setAttribute("aria-pressed", String(value));
    button.children[1].textContent = value ? "Following" : "Follow";
    if (value) zoom = Math.max(1.5, zoom);
  }

  function magnify(factor: number, x = app.screen.width / 2, y = app.screen.height / 2) {
    inspected = undefined;
    fitting = false;
    if (zoom === 0 && factor <= 1) return;
    const before = scale();
    const min = minimum();
    if (zoom === 0) focus = { x: 0, y: 0 };
    zoom = clamp(Math.max(zoom, min) * factor, min, 3.5);
    if (frontier && zoom === min) zoom = 0;
    if (!following) {
      focus.x += (x - app.screen.width / 2) * (1 / before - 1 / scale());
      focus.y += (y - app.screen.height / 2) * (1 / before - 1 / scale());
    }
  }

  function pan(x: number, y: number) {
    if (zoom === 0) return;
    follow(false);
    focus.x += x / scale();
    focus.y += y / scale();
  }

  element("follow").onclick = () => follow(!following);
  element("plus").onclick = () => magnify(1.25);
  element("minus").onclick = () => magnify(0.8);
  element("world").hidden = !frontier;
  element("world").onclick = () => {
    follow(false);
    zoom = 0;
  };
  element("region").hidden = !frontier;
  element("region").onclick = () => {
    follow(false);
    zoom = 0.2;
  };
  element("town").onclick = () => {
    follow(false);
    zoom = town;
  };
  element("person").onclick = () => follow(true);
  const fit = element("fit");
  if (coast) {
    fit.setAttribute("aria-label", "Fit founding homes");
    fit.title = "Fit founding homes (Home)";
  }
  fit.onclick = () => {
    follow(false);
    focus = { ...home };
    fitting = !!coast;
    zoom = homeZoom();
  };
  const view = element("view");
  mapGestures(
    view,
    pan,
    (factor, x, y, dx, dy) => {
      magnify(factor, x, y);
      if (!following) pan(-dx, -dy);
    },
    (e) => {
      if (level() !== "town" && level() !== "person") return;
      const box = root.getBoundingClientRect();
      const x = (e.clientX - box.left - scene.x) / scene.scale.x;
      const y = (e.clientY - box.top - scene.y) / scene.scale.y;
      const camp = frame.world.camps?.find((_, i) => {
        const marker = records[i].shapes[0];
        return Math.abs(marker.x - x) < tile / 2 && Math.abs(marker.y - y) < tile / 2;
      });
      if (camp) inspectCamp(camp);
      else inspectFruit(e);
    },
  );
  root.onpointermove = (e) => {
    if (e.pointerType === "mouse" && !e.buttons) inspectFruit(e);
  };
  root.onpointerleave = (e) => {
    if (e.pointerType === "mouse") inspected = undefined;
  };
  root.ondblclick = (e) => {
    if (level() !== "world") return;
    const x = (e.offsetX - scene.x) / scale();
    const y = (e.offsetY - scene.y) / scale();
    const half = planet ? circumference / 2 : extent;
    if ((x < -half || x >= half) && !(planet && zoom > 0)) return;
    if (y < -extent || y >= extent) return;
    focus = { x, y };
    element("region").click();
  };
  view.onwheel = (e) => {
    e.preventDefault();
    const box = root.getBoundingClientRect();
    magnify(e.deltaY < 0 ? 1.15 : 1 / 1.15, e.clientX - box.left, e.clientY - box.top);
  };
  window.addEventListener("keydown", (e) => {
    if (e.target instanceof Element && e.target.closest("dialog, select")) return;
    if (e.altKey || e.ctrlKey || e.metaKey) return;
    switch (e.key) {
      case "+":
      case "=":
        magnify(1.25);
        break;
      case "-":
        magnify(0.8);
        break;
      case "Home":
        fit.click();
        break;
      case "w":
      case "r":
      case "t":
      case "p":
        for (const button of scales) {
          if (!button.hidden && button.id.startsWith(e.key)) button.click();
        }
        break;
      case "ArrowLeft":
        pan(-60, 0);
        break;
      case "ArrowRight":
        pan(60, 0);
        break;
      case "ArrowUp":
        pan(0, -60);
        break;
      case "ArrowDown":
        pan(0, 60);
        break;
      default:
        return;
    }
    e.preventDefault();
  });

  function position(id: number, progress: number): Cell {
    const { from } = walkers[id];
    const p = frame.world.people[id];
    const { at } = p;
    if (p.voyage || atSea(p)) {
      return {
        x: center(from.x + progress * (at.x - from.x)),
        y: center(from.y + progress * (at.y - from.y)),
      };
    }
    const seat = homes.seats.get(id);
    if (seat && (progress >= 1 || (from.x === at.x && from.y === at.y)))
      return { x: center(at.x) + seat.offset, y: center(at.y) + 4 - 5 * seat.scale };
    const adult = p.caregiver?.personId ?? p.parentId;
    const offset =
      dependent(frame.world, p) && adult !== undefined && alive(frame.world.people[adult]) ? 10 : 0;
    // Leave a gap between a passerby's feet and the ridge one cell south.
    const behind = (cell: Cell) =>
      homes.roofs.some((r) => r.x === cell.x && r.y === cell.y + 1) ? 6 : 0;
    return {
      x: center(from.x + progress * (at.x - from.x)) + offset,
      y:
        center(from.y + progress * (at.y - from.y)) -
        (1 - progress) * behind(from) -
        progress * behind(at),
    };
  }

  app.ticker.maxFPS = 30;
  app.ticker.add(() => {
    const progress = Math.min(1, (performance.now() - movedAt) / (frame.tickMs * 0.8));
    const s = scale();
    if (following) focus = position(selected, progress);
    const offset = (size: number, extent: number, coordinate: number) => {
      if (frontier) return zoom === 0 ? size / 2 : Math.round(size / 2 - coordinate * s);
      const range = Math.max(0, (extent / 2 + margin) * s - size / 2);
      return Math.round(
        (size - extent * s) / 2 + clamp((extent / 2 - coordinate) * s, -range, range),
      );
    };
    if (frontier && zoom > 0) {
      const maxX = Math.max(0, extent - app.screen.width / (2 * s));
      const maxY = Math.max(0, extent - app.screen.height / (2 * s));
      const x = planet
        ? app.screen.width < circumference * s
          ? longitude(focus.x)
          : 0
        : clamp(focus.x, -maxX, maxX);
      focus = { x, y: clamp(focus.y, -maxY, maxY) };
    }
    scene.scale.set(s);
    scene.position.set(
      offset(app.screen.width, width, focus.x),
      offset(app.screen.height, height, focus.y),
    );
    frontier?.(app.screen.width, app.screen.height, s, zoom === 0);
    const current = level();
    const wide = current === "world" || current === "region";
    if (root.dataset.level !== current) {
      root.dataset.level = current;
      app.renderer.background.color = current === "world" ? "#132e29" : "#244c3d";
      for (const button of scales)
        button.setAttribute("aria-pressed", String(button.id === current));
      if (wide) patchNote.hidden = true;
      labels.hidden = wide;
      groups.hidden = !wide;
      people.visible = groves.visible = !wide;
      sites.visible = !wide || (!!coast && current === "region");
      land.visible = current !== "world";
    }
    ring.visible = !wide && alive(frame.world.people[selected]);
    const near = (x: number) => (planet ? focus.x + longitude(x - focus.x) : x);
    route.visible = current !== "world" && !!course && course.length > 1;
    if (route.visible && course) route.position.set(near(center(course[0].x)), center(course[0].y));
    outdoors.position(wide, near);
    if (planet && sites.visible) {
      cuts.forEach(({ site }, i) => {
        stumps[i].x = near(center(site.x)) - tile / 2;
      });
      frame.world.camps?.forEach((camp, i) => {
        const x = near(center(camp.site.x));
        for (const shape of records[i].shapes) shape.x = x;
        for (const shape of records[i].stages.values()) shape.x = x;
      });
    }
    if (wide) {
      drawGroups(frame.world, selected, s, scene.position, app.screen, current === "world");
      return;
    }
    const positions = frame.world.people.map((p) => {
      const point = position(p.id, progress);
      return { x: near(point.x), y: point.y };
    });
    const place = (label: HTMLElement, x: number, y: number) => {
      label.style.transform = `translate(${Math.round(scene.x + x * s)}px, ${Math.round(scene.y + y * s)}px) translateX(-50%)`;
    };
    if (planet) {
      for (const patch of frame.world.patches) {
        const x = near(center(patch.site.x));
        for (const shape of patches[patch.id]) shape.x = x;
      }
    }
    const sight = inspected === undefined ? undefined : stock.get(inspected);
    highlight.visible = !!sight;
    if (patchNote.hidden === !!sight) patchNote.hidden = !sight;
    if (inspected !== undefined && sight) {
      const { x, y } = patches[inspected][0];
      highlight.position.set(x, y - 12);
      const text = fruitLabel(frame.world.patches[inspected].name, sight, frame.world.tick);
      if (patchNote.textContent !== text) patchNote.textContent = text;
    }
    for (const p of frame.world.people) {
      if (!alive(p)) continue;
      const { body, pose, tag, from, ember, boat, ship } = walkers[p.id];
      const { x, y } = positions[p.id];
      const moving = from.x !== p.at.x || from.y !== p.at.y;
      if (atSea(p)) {
        if (ship?.body.visible) {
          ship.body.position.set(x, y);
          ship.body.scale.set(Math.max(1.2, 22 / (30 * s)));
        }
        if (selected === p.id) ring.position.set(x, y + 1);
        tag.style.setProperty("--body", `${Math.max(22, 30 * s)}px`);
        place(tag, x, y - Math.max(11 / s, 15));
        continue;
      }
      if (p.voyage && boat) {
        const mooring = p.voyage.ashore != null ? p.voyage.course.at(-1) : undefined;
        if (mooring) boat.body.position.set(near(center(mooring.x)), center(mooring.y));
        else boat.body.position.set(x, y);
        // Keep the hull legible at Town scale without enlarging the world position.
        boat.body.scale.set(Math.max(1, 18 / (30 * s)));
        const { course, returnIndex } = p.voyage;
        const other =
          returnIndex != null
            ? (course?.[returnIndex - 1] ?? p.boat?.launch)
            : (course?.at(-2) ?? p.boat?.launch);
        // Derive a resting or replayed hull’s heading from the history it has sailed.
        const dx = other ? (returnIndex != null ? other.x - p.at.x : p.at.x - other.x) : 0;
        const dy = other ? (returnIndex != null ? other.y - p.at.y : p.at.y - other.y) : 0;
        boat.body.rotation = moving
          ? Math.atan2(p.at.y - from.y, p.at.x - from.x)
          : Math.atan2(dy, planet ? longitude(dx, circumference / tile) : dx);
        boat.wake.visible = p.goal.code === "Paddled" || p.goal.code === "LaunchedBoat";
        if (!mooring) {
          if (selected === p.id) ring.position.set(x, y + 1);
          tag.style.setProperty("--body", `${Math.max(20, 22 * s)}px`);
          place(tag, x, y - Math.max(10 / s, 11));
          continue;
        }
      }
      const small = dependent(frame.world, p);
      const baby =
        small &&
        p.bornAt !== undefined &&
        frame.world.tick - p.bornAt < (frame.world.hoursPerYear ?? 0);
      const seat = moving && progress < 1 ? undefined : homes.seats.get(p.id);
      pose(moving ? progress : 1, seat?.scale ?? (baby ? 0.52 : small ? 0.7 : 1), baby, !!seat);
      body.position.set(x, y);
      if (p.ember) ember?.position.set(x + 9, y - 5);
      if (selected === p.id) ring.position.set(x, y + 5);
      tag.style.setProperty("--body", `${32 * s}px`);
      place(tag, x, y - 21);
    }
  });
  return { update, follow, locate, stop: () => app.stop() };
}
