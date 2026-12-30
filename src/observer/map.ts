import { Application, Container, Graphics, Sprite } from "pixi.js";
import { landscape, margin, plotSpacing, tile } from "./art";
import { atSea, boat, crewAtSea, ship } from "./boat";
import { openBreeze } from "./breeze";
import { openCampRecords } from "./camp-records";
import { countryside } from "./countryside";
import { openFirelight } from "./firelight";
import { footpathAt, footpathLabel, planStreetAt } from "./footpaths";
import { walker } from "./forager";
import { circumference, extent, longitude, openFrontier } from "./frontier";
import { foodWalkTarget, fruitLabel, fruitStock } from "./fruit";
import { mapGestures } from "./gestures";
import { openGroups } from "./groups";
import { ambientBeat } from "./lighting";
import type { Monitor } from "./metrics";
import {
  alive,
  type Camp,
  type Cell,
  dependent,
  element,
  type Footpath,
  type Frame,
  isPlanet,
  type Person,
  vanished,
  type World,
} from "./model";
import { motionDuration, motionOrigin, outsideStep } from "./motion";
import { openNameTags } from "./name-tags";
import { pixelTexture } from "./pixel-texture";
import { plotKey } from "./plot-art";
import { doorways, representative } from "./shelters";
import { openSites } from "./sites";
import { supportsTerritories } from "./territories";
import { openTerritories, type TerritoryActions } from "./territory-layer";

// Keep walkers the same size on screen as the distance between plots grows.
const closeUp = 0.375 / plotSpacing;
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
  if (person.trek?.march?.guide) return [person.trek.from, ...person.trek.march.guide.course];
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
  inspectCamp: (camp: Camp, memory: boolean) => void,
  inspectGroup: (group: Person[], memory: boolean) => void,
  meter?: Monitor,
  inspectPlot?: (site: Cell, memory: boolean) => void,
  territoryLinks?: Omit<TerritoryActions, "frame">,
) {
  const root = element("map");
  const labels = element("markers");
  const groups = element("groups");
  const scales = element("scales").querySelectorAll("button");
  labels.classList.toggle("crowded", initial.world.people.length > 4);
  const app = new Application();
  await app.init({
    resizeTo: root,
    background: "#efe3c4",
    preference: "webgl",
    autoDensity: true,
    resolution: Math.min(2, window.devicePixelRatio),
  });
  root.append(app.canvas);
  const scene = app.stage.addChild(new Container());
  const planet = isPlanet(initial.world);
  const frontier = initial.world.rules.startsWith("frontier-")
    ? openFrontier(
        scene,
        planet,
        !!initial.world.fellings,
        initial.world.seed,
        meter,
        app.renderer.resolution,
      )
    : null;
  frontier?.setSeason(initial.world.season);
  const land = scene.addChild(new Sprite(pixelTexture(landscape(initial.world))));
  const seasons = new Map([[initial.world.season, land.texture]]);
  const width = land.width - 2 * margin;
  const height = land.height - 2 * margin;
  land.position.set(-margin, -margin);
  const breeze = openBreeze(scene, frontier?.groundAt);
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)");
  let frame = initial;
  let homes = doorways(initial.world);
  let selected = 0;
  let following = false;
  const coast = coastalView(initial.world);
  const home = coast?.focus ?? { x: width / 2, y: height / 2 };
  let focus = { ...home };
  const town = (frontier ? 1.1 : 1) * plotSpacing;
  let movedAt = performance.now();
  let duration = 0;
  const progressAt = (now: number) =>
    duration && !reduced.matches ? Math.min(1, (now - movedAt) / duration) : 1;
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
    zoom < 0.1 ? "world" : zoom < 0.55 ? "region" : zoom < 1.4 * plotSpacing ? "town" : "person";
  const drawGroups = openGroups((at) => {
    follow(false);
    focus = { x: center(at.x), y: center(at.y) };
    zoom = level() === "world" ? 0.2 : town;
  });
  // Borders lie on the ground, under every path, roof and walker.
  const territory =
    territoryLinks && supportsTerritories(initial.world)
      ? openTerritories(scene, planet, {
          ...territoryLinks,
          frame(middle, width, height) {
            follow(false);
            focus = middle;
            const fitted = 0.5 * Math.min(app.screen.width / width, app.screen.height / height);
            zoom = clamp(fitted / base(), minimum(), town);
          },
        })
      : undefined;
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

  const sites = openSites(scene, planet, frontier?.ruins);
  const outdoors = countryside(scene);
  const ring = scene
    .addChild(new Graphics())
    .ellipse(0, 0, 15, 7)
    .stroke({ color: 0x794c26, width: 3 })
    .ellipse(0, 0, 15, 7)
    .stroke({ color: 0xffeb87, width: 2 })
    .poly([-3, 7, 0, 4, 3, 7, 0, 10])
    .fill(0xfff0a6)
    .stroke({ color: 0x794c26, width: 0.75 });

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
    zoom = 2 * plotSpacing;
  }

  const showCampRecords = openCampRecords(() => frame.world, locate);
  const patchNote = element("patch-note");
  function showNote(text: string) {
    if (patchNote.hidden === !!text) patchNote.hidden = !text;
    if (text && patchNote.textContent !== text) patchNote.textContent = text;
  }
  const highlight = scene
    .addChild(new Graphics())
    .circle(0, 0, 19)
    .stroke({ color: 0x533819, width: 4 })
    .circle(0, 0, 19)
    .stroke({ color: 0xffe093, width: 2 });
  let inspected: number | undefined;
  let trodden: Footpath | undefined;
  function dismiss() {
    inspected = undefined;
    trodden = undefined;
    territory?.hover();
  }
  const actual = element("actual-fruit");
  const remembered = element("remembered-fruit");
  let useMemory = false;
  let stock: ReturnType<typeof fruitStock> | undefined;

  function showFruit(memory: boolean) {
    useMemory = memory;
    const person = frame.world.people[selected];
    stock = memory ? fruitStock(frame.world, person) : undefined;
    actual.setAttribute("aria-pressed", String(!memory));
    remembered.setAttribute("aria-pressed", String(memory));
    remembered.textContent = `${person.name}’s memory`;
    if (inspected !== undefined && stock && !stock.has(inspected)) inspected = undefined;
    if (memory) trodden = undefined;
  }

  function switchFruit(memory: boolean) {
    inspected ??= foodWalkTarget(frame.world.people[selected].goal);
    showFruit(memory);
  }
  actual.onclick = () => switchFruit(false);
  remembered.onclick = () => switchFruit(true);

  function pointOnMap(e: PointerEvent) {
    const box = root.getBoundingClientRect();
    const s = scene.scale.x;
    return {
      x: (e.clientX - box.left - scene.x) / s,
      y: (e.clientY - box.top - scene.y) / s,
      slack: (e.pointerType === "touch" ? 14 : 5) / s,
    };
  }

  // On the plan, a street in plain view comes before the camps and trees it
  // passes. Stop well inside the plot so there is still room to pick those.
  function planStreet(e: PointerEvent) {
    if (!plan || stock || level() === "world" || level() === "region") return;
    const { x, y, slack } = pointOnMap(e);
    if (sites.covers(x, y)) return;
    return planStreetAt(frame.world, x, y, clamp(slack, 4, 6));
  }

  // The canopy is above its ground cell. Prefer the nearest one when touch targets overlap.
  function inspectGround(e: PointerEvent) {
    dismiss();
    if (level() === "world" || level() === "region") return;
    trodden = planStreet(e);
    if (trodden) return;
    const box = root.getBoundingClientRect();
    const s = scene.scale.x;
    let nearest = Infinity;
    for (const [id, { x, y, width, height }] of sites.fruit) {
      const distance = Math.hypot(
        e.clientX - box.left - scene.x - x * s,
        e.clientY - box.top - scene.y - (y - 12) * s,
      );
      const radius = Math.min(20, Math.max(width, height) / 2);
      if (
        distance < nearest &&
        distance < Math.max(e.pointerType === "touch" ? 18 : 8, radius * s)
      ) {
        inspected = id;
        nearest = distance;
      }
    }
    // Nobody's memory holds the whole record of a path, and a roof hides it.
    if (plan || inspected !== undefined || stock) return;
    const { x, y, slack } = pointOnMap(e);
    const column = Math.floor(x / tile);
    const cell = {
      x: planet ? longitude(column, circumference / tile) : column,
      y: Math.floor(y / tile),
    };
    if (sites.entrances.has(plotKey(cell))) return;
    trodden = footpathAt(frame.world, x, y, Math.max(4, slack));
  }

  const planButton = element("town-plan");
  let plan = false;
  function townPlan(on: boolean) {
    plan = on;
    dismiss();
    planButton.setAttribute("aria-pressed", String(on));
    outdoors.update(frame.world, selected, plan);
  }
  planButton.onclick = () => {
    if (!plan) follow(false);
    townPlan(!plan);
  };
  const people = scene.addChild(new Container());
  const tags = openNameTags(labels, (id) => {
    const here = homes.here(frame.world.people[id]);
    if (here.length > 1) inspectGroup(here, useMemory);
    else select(id);
  });
  function addWalker(p: Person) {
    const figure = walker(p.id);
    people.addChild(figure.body);
    return {
      ...figure,
      leader: true,
      from: p.at,
      fromOutside: false,
      ember: undefined as Sprite | undefined,
      boat: undefined as ReturnType<typeof boat> | undefined,
      ship: undefined as ReturnType<typeof ship> | undefined,
    };
  }
  const walkers = initial.world.people.map(addWalker);
  const firelight = openFirelight(scene, app.stage);

  function update(next: Frame, id: number) {
    if (next.world.season !== frame.world.season) {
      frontier?.setSeason(next.world.season);
      let texture = seasons.get(next.world.season);
      if (!texture) {
        texture = pixelTexture(landscape(next.world));
        seasons.set(next.world.season, texture);
      }
      land.texture = texture;
    }
    if (id !== selected || next.world.tick < frame.world.tick) dismiss();
    selected = id;
    for (const p of next.world.people.slice(walkers.length)) walkers.push(addWalker(p));
    if (next.world.tick !== frame.world.tick) {
      const now = performance.now();
      const progress = progressAt(now);
      duration = motionDuration(frame, next, now - movedAt);
      movedAt = now;
      for (const p of next.world.people) {
        const person = walkers[p.id];
        person.fromOutside = !!frame.world.people[p.id]?.outside;
        person.from = duration
          ? motionOrigin(frame.world.people[p.id], p, person.from, progress, planet)
          : p.at;
        person.face(person.from, p.at);
      }
    }
    if (next.paused || next.tickMs !== frame.tickMs) duration = 0;
    frame = next;
    // A path can fade or be paved while the pointer rests on it.
    if (trodden) {
      const { from, to } = trodden;
      trodden = next.world.footpaths?.find(
        (p) => plotKey(p.from) === plotKey(from) && plotKey(p.to) === plotKey(to),
      );
    }
    showRoute(travelCourse(frame.world.people[selected]));
    planButton.hidden =
      !plan &&
      !frame.world.camps?.some((c) => c.commons || c.farmland || c.handMill) &&
      !frame.world.footpaths?.some((p) => p.sharedAt != null);
    outdoors.update(frame.world, selected, plan);
    homes = doorways(frame.world);
    firelight.update(frame.world);
    showCampRecords();
    showFruit(useMemory);
    territory?.update(frame.world, selected);
    tags.invalidate();
    walkers.forEach((walker, i) => {
      const { body } = walker;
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
        walker.ember = people.addChild(new Sprite(firelight.ember));
        walker.ember.anchor.set(0.5, 2 / 3);
        walker.ember.scale.set(0.7 / plotSpacing);
        walker.ember.zIndex = 2;
      }
      if (walker.ember) walker.ember.visible = body.visible && !!p.ember;
      if (!living) return;
      const group = homes.here(p);
      const shared = group.length > 1;
      walker.leader = !shared || representative(group, selected) === i;
      body.zIndex = i === selected ? 1 : 0;
    });
  }

  function follow(value: boolean) {
    if (value && plan) townPlan(false);
    dismiss();
    fitting = false;
    following = value;
    const button = element("follow");
    button.setAttribute("aria-pressed", String(value));
    button.children[1].textContent = value ? "Following" : "Follow";
    if (value) zoom = Math.max(1.5 * plotSpacing, zoom);
  }

  function magnify(factor: number, x = app.screen.width / 2, y = app.screen.height / 2) {
    dismiss();
    fitting = false;
    if (zoom === 0 && factor <= 1) return;
    const before = scale();
    const min = minimum();
    if (zoom === 0) focus = { x: 0, y: 0 };
    zoom = clamp(Math.max(zoom, min) * factor, min, 3.5 * plotSpacing);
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
      const point = pointOnMap(e);
      const close = level() === "town" || level() === "person";
      const building = close && buildingAt(point);
      // Look the building up again when asked. The hour may have changed.
      if (territory?.tap(point, building ? () => buildingAt(point)?.() : undefined)) {
        dismiss();
        return;
      }
      if (!close) return;
      const street = planStreet(e);
      if (street) {
        inspected = undefined;
        trodden = street;
        return;
      }
      if (building) building();
      else inspectGround(e);
    },
  );
  function buildingAt({ x, y }: Cell) {
    const hit = (site: Cell) => {
      const dx = center(site.x) - x;
      return (
        Math.abs(planet ? longitude(dx) : dx) < tile / 2 && Math.abs(center(site.y) - y) < tile / 2
      );
    };
    const camps = frame.world.camps;
    const camp =
      camps?.find((c) => hit(c.site) && !vanished(c)) ??
      camps?.find((c) => c.farmland?.some((plot) => hit(plot.site))) ??
      camps?.find((c) => c.mainRoad?.openedAt != null && c.mainRoad.course.some(hit));
    if (camp) return () => inspectCamp(camp, useMemory);
    const plot =
      !plan &&
      frame.world.shelters?.findLast(
        (bed, i) => hit(bed.site) && !dependent(frame.world, frame.world.people[i]),
      );
    if (!plot || !inspectPlot) return;
    return () => {
      dismiss();
      inspectPlot(plot.site, useMemory);
    };
  }
  root.onpointermove = (e) => {
    if (e.pointerType !== "mouse" || e.buttons) return;
    inspectGround(e);
    territory?.hover(pointOnMap(e));
  };
  root.onpointerleave = (e) => {
    if (e.pointerType === "mouse") dismiss();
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
      case "b":
        if (territory) element("territories").click();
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
    if (p.outside || (walkers[id].fromOutside && progress < 1)) {
      const step = outsideStep(from, at, progress, walkers[id].fromOutside, !!p.outside);
      return { x: center(step.x), y: center(step.y) };
    }
    const seat = homes.seats.get(id);
    if (seat && (progress >= 1 || (from.x === at.x && from.y === at.y))) {
      // A yard or fruit branch can shift the doorway within the plot.
      const door = sites.entrances.get(plotKey(at));
      return {
        x: door?.x ?? center(at.x),
        // The sill is 5.2 units below the anchor. Seven pixels of the portrait sit below its anchor.
        y: (door?.y ?? center(at.y)) + (5.2 - 7 * seat.scale) * (door?.scale.x ?? 1),
      };
    }
    const adult = p.caregiver?.personId ?? p.parentId;
    const offset =
      dependent(frame.world, p) && adult !== undefined && alive(frame.world.people[adult])
        ? 10 / plotSpacing
        : 0;
    // Leave a gap between a passerby's feet and the ridge one cell south.
    const behind = (cell: Cell) => (homes.behind(cell) ? 6 : 0);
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
    const now = performance.now();
    meter?.frame(now);
    const progress = progressAt(now);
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
    const current = level();
    // A full badge needs about 32 pixels to clear the next person's face.
    const compact = tile * s >= 20 && tile * s < 32;
    labels.classList.toggle("distant", tile * s < 20);
    labels.classList.toggle("compact", compact);
    const wide = current === "world" || current === "region";
    if (root.dataset.level !== current) {
      root.dataset.level = current;
      app.renderer.background.color = current === "world" ? "#284459" : "#efe3c4";
      for (const button of scales)
        button.setAttribute("aria-pressed", String(button.id === current));
      groups.hidden = !wide;
      if (wide) highlight.visible = false;
      land.visible = current !== "world";
    }
    labels.hidden = wide || plan;
    people.visible = !wide && !plan;
    ring.visible = !wide && !plan && alive(frame.world.people[selected]);
    const near = (x: number) => (planet ? focus.x + longitude(x - focus.x) : x);
    route.visible = current !== "world" && (!plan || wide) && !!course && course.length > 1;
    if (route.visible && course) route.position.set(near(center(course[0].x)), center(course[0].y));
    const beat = wide ? 0 : ambientBeat(now, frame.paused, reduced.matches);
    outdoors.position(wide, near, beat);
    firelight.draw(frame, app.screen, near, wide || plan, beat, reduced.matches, progress);
    sites.draw(
      frame.world,
      app.screen.width,
      app.screen.height,
      wide,
      stock,
      plan,
      outdoors.visitors,
    );
    frontier?.(app.screen.width, app.screen.height, s, zoom === 0, sites.cleared, reduced.matches);
    breeze(frame.world, app.screen.width, app.screen.height, plan ? 0 : beat);
    const badges = wide
      ? drawGroups(frame.world, selected, s, scene.position, app.screen, current === "world")
      : [];
    territory?.draw(s, app.screen, badges);
    if (wide) {
      tags.finish();
      showNote(territory?.note ?? "");
      return;
    }
    const place = (label: HTMLElement, x: number, y: number) => {
      label.style.transform = `translate(${Math.round(scene.x + x * s)}px, ${Math.round(scene.y + y * s)}px) translateX(-50%)`;
    };
    // The count starts beside the widest hat unless a house needs more room.
    const measure = (label: HTMLElement, body: number, badge = 0.22 * body) => {
      label.style.setProperty("--body", `${body}px`);
      label.style.setProperty("--badge", `${badge}px`);
    };
    const marker = inspected === undefined ? undefined : sites.fruit.get(inspected);
    const sight =
      inspected === undefined
        ? undefined
        : stock
          ? stock.get(inspected)
          : frame.world.patches[inspected];
    highlight.visible = !!marker && !!sight;
    let text = trodden ? footpathLabel(frame.world, trodden) : "";
    if (marker && inspected !== undefined && sight) {
      highlight.position.set(marker.x, marker.y - 12);
      highlight.scale.set(
        Math.min(1, (marker.width + 4) / 38),
        Math.min(1, (marker.height + 4) / 38),
      );
      text = fruitLabel(frame.world.patches[inspected].name, sight, frame.world.tick);
    }
    showNote(text || (territory?.note ?? ""));
    if (plan) {
      tags.finish();
      return;
    }
    for (const p of frame.world.people) {
      if (!alive(p)) continue;
      const { body, pose, from, ember, boat, ship, leader } = walkers[p.id];
      const point = position(p.id, progress);
      const x = near(point.x);
      const y = point.y;
      const px = scene.x + x * s;
      const py = scene.y + y * s;
      const pad = Math.max(48, tile * 2 * s);
      const visible =
        px >= -pad && py >= -pad && px <= app.screen.width + pad && py <= app.screen.height + pad;
      const moving = from.x !== p.at.x || from.y !== p.at.y;
      const arriving = moving && progress < 1;
      const show = visible && (leader || arriving);
      if (selected === p.id) ring.scale.set(1 / plotSpacing);
      const tag = show ? tags.show(p, homes.here(p).length, leader, selected) : undefined;
      body.renderable = show;
      if (ember) ember.renderable = show;
      if (!visible && !p.voyage && !ship?.body.visible) continue;
      if (atSea(p)) {
        if (ship?.body.visible) {
          ship.body.position.set(x, y);
          ship.body.scale.set(Math.max(1.2 / plotSpacing, 22 / (30 * s)));
        }
        if (selected === p.id) ring.position.set(x, y + 1);
        if (tag) {
          measure(tag, Math.max(22, (30 * s) / plotSpacing));
          place(tag, x, y - Math.max(11 / s, 15 / plotSpacing));
        }
        continue;
      }
      if (p.voyage && boat) {
        const mooring = p.voyage.ashore != null ? p.voyage.course.at(-1) : undefined;
        if (mooring) boat.body.position.set(near(center(mooring.x)), center(mooring.y));
        else boat.body.position.set(x, y);
        // Keep the hull legible at Town scale without enlarging the world position.
        boat.body.scale.set(Math.max(0.72 / plotSpacing, 18 / (30 * s)));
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
          if (tag) {
            measure(tag, Math.max(20, (22 * s) / plotSpacing));
            place(tag, x, y - Math.max(10 / s, 11 / plotSpacing));
          }
          continue;
        }
      }
      if (!tag) continue;
      const small = dependent(frame.world, p);
      const baby =
        small &&
        p.bornAt !== undefined &&
        frame.world.tick - p.bornAt < (frame.world.hoursPerYear ?? 0);
      const seat = p.outside || (moving && progress < 1) ? undefined : homes.seats.get(p.id);
      // Preserve a legible silhouette at a distance and leave room for the
      // road behind each walker up close. The tag keeps its own tap target.
      const adultSize = clamp(14 / (tile * s), closeUp, 1);
      const outside = p.outside ? Math.max(0.74, closeUp / adultSize) : 1;
      const house = seat ? (sites.entrances.get(plotKey(p.at))?.scale.x ?? 1) : 0;
      const size = seat ? seat.scale * house : adultSize * (baby ? 0.52 : small ? 0.7 : outside);
      pose(moving ? progress : 1, size, baby, !!seat, beat);
      body.position.set(x, y);
      if (p.ember) ember?.position.set(x + 9 / plotSpacing, y - 5 / plotSpacing);
      if (selected === p.id) {
        ring.scale.set(size);
        ring.position.set(x, y + 5 * size);
      }
      // Leave the eaves and yard tappable beside a seated resident.
      // Hang a household's count on the corner of the roof, clear of the door.
      const overlap = compact ? 4 : 9;
      measure(tag, 32 * size * s, seat && Math.max(7 * size * s, 11 * house * s - overlap));
      place(tag, x, y - 21 * size);
    }
    tags.finish();
  });
  return { update, follow, locate, stop: () => app.stop() };
}
