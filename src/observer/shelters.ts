import { block, oval, sapling, stoneRing, surface } from "./art";
import { corners, coveredBed, homeEdges } from "./home-art";
import {
  alive,
  type Corner,
  dependent,
  element,
  type HomePiece,
  type Person,
  type ShelterPlot,
  shelterLesson,
  type World,
} from "./model";
import { potteryShelf } from "./settlements";

export function treeCover(bed: ShelterPlot) {
  const g = surface(32, 36);
  const west = (bed.site.x + bed.site.y) % 2 === 0;
  oval(g, "#283d3655", 17, 26, 10, 5);
  oval(g, "#816641", 16, 25, 9, 4);
  oval(g, "#b69a65", 16, 24, 9, 4);
  block(g, "#dfbc7a", 13, 22, 6);
  block(g, "#d5b374", 17, 26, 4);
  g.imageSmoothingEnabled = false;
  g.drawImage(sapling(west ? 0 : 1), west ? 1 : 13, 2, 18, 22);
  return g.canvas;
}

export function drawBed(bed: ShelterPlot) {
  if (bed.covered && !bed.plan) {
    const g = surface(32, 36);
    coveredBed(g, bed);
    return g.canvas;
  }
  const g = surface(28, 28);
  // A low patch of trodden earth. Leave daylight through an open frame;
  // the deep shadow under the eaves only appears once a roof is present.
  oval(g, "#20373250", 15, 18, 11, 7);
  oval(g, "#856041", 14, 17, 10, 7);
  oval(g, "#bb9060", 14, 16, 10, 7);
  oval(g, "#d8b77b", 13, 15, 8, 5);
  block(g, "#ebcd93", 8, 13, 5);
  block(g, "#b78b58", 16, 17, 3);
  block(g, "#966944", 10, 21, 4);
  if (bed.covered) coveredBed(g, bed);
  if (bed.plan) homeEdges(g, bed.plan);

  for (const [i, corner] of corners.entries()) {
    const fork = bed.forks.includes(corner);
    if (!fork && !bed.parts.some((p) => p.kind === "Post" && p.from === corner)) continue;
    const x = i === 0 || i === 3 ? 5 : 22;
    const y = i < 2 ? 5 : 22;
    const passage = bed.plan?.opening?.from === (i === 0 ? "SW" : "NE");
    const length = i >= 2 ? 4 : passage ? 3 : 9;
    block(g, "#4b3029", x - 1, y, 3, length);
    block(g, "#cb783d", x, y, 1, length - 1);
    block(g, "#ffca70", x, y + 1, 1, Math.min(3, length - 2));
    if (fork) {
      oval(g, "#304b38", x, y - 1, 3, 2);
      block(g, "#7e993d", x - 2, y - 2, 4, 2);
      block(g, "#d7db74", x - 1, y - 3, 2);
    } else {
      block(g, "#35262a", x - 2, y - 2, 5, 3);
      block(g, "#f6b858", x - 1, y - 1, 3);
      block(g, "#ffefb5", x - 1, y - 2, 2);
    }
  }

  const beam = !bed.covered && bed.parts.find((p) => p.kind === "Beam");
  if (beam) {
    g.save();
    g.translate(14, 14);
    g.rotate((corners.indexOf(beam.from) * Math.PI) / 2);
    if (bed.plan) g.translate(0, 3);
    block(g, "#533d335d", -8, -4, 17, 2);
    block(g, "#40282b", -11, -10, 22, 4);
    block(g, "#a85a34", -10, -9, 20, 2);
    block(g, "#f3c078", -10, -9, 17);
    block(g, "#6e382d", -3, -8, 4);
    for (const x of [-9, 8]) {
      block(g, "#54332c", x - 1, -11, 3, 5);
      block(g, "#f4d286", x, -11, 1, 4);
    }
    g.restore();
  }
  if (bed.gathered) {
    block(g, "#492d27", 9, 17, 12, 4);
    block(g, "#be6e37", 10, 18, 10, 2);
    block(g, "#ffda86", 11, 18, 5);
    block(g, "#ffda86", 19, 18, 1, 2);
    oval(g, "#375238", 9, 17, 4, 2);
    block(g, "#829f43", 6, 16, 5, 2);
    block(g, "#d7d764", 7, 16, 3);
  }
  return g.canvas;
}

function inspectTimber(world: World, id: number) {
  const cuts = world.fellings;
  element("timber").hidden = !cuts;
  if (!cuts) return;
  const { wedgeAt, timberFrom, name } = world.people[id];
  const last = cuts.findLast((c) => c.personId === id);
  const load = timberFrom ? `Carrying a pole from (${timberFrom.x}, ${timberFrom.y}).` : "";
  const tool = wedgeAt === undefined ? `${name} has yet to discover the wedge.` : "";
  const status = element("wood-status");
  status.textContent = `${cuts.length} ${cuts.length === 1 ? "pole" : "poles"} cut across the valley and beyond. ${load || tool}`;
  const lesson = element("wood-lesson");
  lesson.hidden = wedgeAt === undefined;
  if (wedgeAt !== undefined) {
    lesson.textContent = `Wedge · H${wedgeAt}`;
    lesson.dataset.hour = String(wedgeAt);
  }
  const cut = element("wood-cut");
  cut.hidden = !last;
  if (last) {
    cut.dataset.hour = String(last.tick);
    cut.textContent = `Last cut · H${last.tick}`;
  }
  const previous = element("wood-previous");
  const regrew = element("wood-regrew");
  previous.hidden = regrew.hidden = true;
  const interval = world.timberRegrowHours;
  if (!last || !interval) return;

  const { x, y } = last.site;
  const here = cuts.filter((c) => c.site.x === x && c.site.y === y);
  const prior = here.findLast((c) => c.tick < last.tick);
  if (prior) {
    previous.hidden = false;
    previous.dataset.hour = String(prior.tick);
    previous.dataset.relative = String(prior.personId);
    previous.textContent = `Previous cut · ${world.people[prior.personId].name} · H${prior.tick}`;
  }
  const latest = here[here.length - 1];
  const ready = latest.tick + interval;
  status.append(` At (${x}, ${y}): `);
  if (latest !== last)
    status.append(`${world.people[latest.personId].name} cut again at H${latest.tick}. `);
  status.append(ready > world.tick ? `New stem due H${ready}.` : "A new stem stands here.");
  const grown = here.findLast((c) => c.tick + interval <= world.tick);
  if (grown) {
    const growth = grown.tick + interval;
    regrew.hidden = false;
    regrew.dataset.hour = String(growth);
    regrew.dataset.treeX = String(x);
    regrew.dataset.treeY = String(y);
    regrew.textContent = `Regrew · H${growth}`;
  }
}

export function representative(group: Person[], selected: number) {
  return group.find((p) => p.id === selected)?.id ?? group[0].id;
}

export function doorways(world: World) {
  const seats = new Map<number, { scale: number }>();
  const roofs = new Set<string>();
  const occupants = new Map<string, Person[]>();
  const key = ({ x, y }: Person["at"]) => `${x},${y}`;
  for (const p of world.people) {
    if (!alive(p)) continue;
    const id = key(p.at);
    const group = occupants.get(id);
    if (group) group.push(p);
    else occupants.set(id, [p]);
  }
  function seat(bed: ShelterPlot) {
    if (!bed.covered) return;
    const id = key(bed.site);
    roofs.add(id);
    const inside = occupants.get(id) ?? [];
    inside.forEach((p) => {
      const scale = dependent(world, p) ? 0.46 : inside.length === 1 ? 0.7 : 0.55;
      seats.set(p.id, { scale });
    });
  }
  world.shelters?.forEach(seat);
  for (const camp of world.camps ?? [])
    if (camp.shelter && world.tick - camp.lastUsed < camp.decayHours) seat(camp.shelter);
  return {
    seats,
    here: (person: Person) => occupants.get(key(person.at)) ?? [],
    behind: ({ x, y }: Person["at"]) => roofs.has(`${x},${y + 1}`),
  };
}

export function inspectBed(world: World, id: number) {
  const { provision: food, trip, expedition } = world.people[id];
  const traveling = trip && !trip.endedAt && alive(world.people[id]);
  element("provision").hidden = !food && !traveling && !expedition;
  if (expedition) {
    const { from, since, resumeAt, food } = expedition;
    element("food-heading").textContent = "Timber expedition";
    const mark = resumeAt ? ` · Trail marked at (${resumeAt.x}, ${resumeAt.y})` : "";
    const supply = food
      ? `${world.patches[food.patchId].name} · Eat before H${food.spoilsAt}`
      : "No packed food";
    element("food-stock").textContent = `${supply}${mark}`;
    const start = element("food-packed");
    start.dataset.hour = String(since);
    start.textContent = `Left (${from.x}, ${from.y}) · H${since}`;
    element("food-stored").hidden = true;
  } else if (traveling) {
    element("food-heading").textContent = trip.guided ? "Following directions" : "River journey";
    const source = world.patches[trip.food.patchId].name;
    const supply = trip.ateAt ? `Eaten at H${trip.ateAt}` : `Eat before H${trip.eatBy}`;
    element("food-stock").textContent = `${trip.course.length} bank cells · ${source} · ${supply}`;
    const start = element("food-packed");
    start.dataset.hour = String(trip.since);
    start.textContent = `Departed · H${trip.since}`;
    const stock = element("food-stored");
    stock.hidden = false;
    stock.dataset.hour = String(trip.food.storedAt);
    stock.textContent = `Stored · H${trip.food.storedAt}`;
  } else if (food) {
    const { packedAt, storedAt, patchId, spoilsAt } = food;
    element("food-heading").textContent = storedAt ? "Under the home roof" : "Carrying home";
    element("food-stock").textContent =
      `1 portion from ${world.patches[patchId].name} · Spoils at H${spoilsAt}`;
    const packed = element("food-packed");
    packed.dataset.hour = String(packedAt);
    packed.textContent = `Packed · H${packedAt}`;
    const stored = element("food-stored");
    stored.hidden = !storedAt;
    if (storedAt) {
      stored.dataset.hour = String(storedAt);
      stored.textContent = `Stored · H${storedAt}`;
    }
  }
  const young = dependent(world, world.people[id]);
  if (young) element("timber").hidden = true;
  else inspectTimber(world, id);
  element("locate-bed").hidden = young;
  const { claim } = world.people[id];
  const bed = world.shelters?.[claim?.plotId ?? id];
  element("shelter").hidden = !bed;
  if (!bed) return;
  const { lesson, base } = world.people[id];
  element("home-record").hidden = !claim;
  if (claim) {
    const previous = world.people[claim.previousId];
    const took = element("claim-hour");
    took.dataset.hour = String(claim.since);
    took.textContent = `Reclaimed · H${claim.since}`;
    const prior = element("prior-resident");
    prior.dataset.relative = String(previous.id);
    prior.dataset.hour = String(previous.goal.since);
    prior.textContent = `Previous resident: ${previous.name} · Died H${previous.goal.since}`;
  }
  const record = element("students");
  record.textContent = `Learned from ${world.people[id].name}: `;
  record.hidden = true;
  for (const p of world.people) {
    if (p.lesson?.teacherId !== id) continue;
    if (!record.hidden) record.append(", ");
    record.hidden = false;
    const link = document.createElement("button");
    link.type = "button";
    link.dataset.hour = String(p.lesson.tick);
    link.textContent = `${p.name} · H${p.lesson.tick}`;
    record.append(link);
    if (!alive(p)) record.append(` (died H${p.goal.since})`);
  }
  const camp = world.camps?.find((c) => c.site.x === base?.site.x && c.site.y === base.site.y);
  element("camp-work").hidden = !camp?.shelter;
  if (camp?.shelter) {
    const { covered, parts } = camp.shelter;
    const ruins = world.tick - camp.lastUsed >= camp.decayHours;
    element("camp-art").replaceChildren(ruins ? stoneRing(true) : drawBed(camp.shelter));
    element("camp-roof").textContent = ruins
      ? "Stone ring"
      : covered
        ? "Shared roof"
        : parts.length
          ? "Shared frame"
          : "Cleared bed";
    const mandate = element("mandate");
    mandate.hidden = !camp.mandate;
    if (camp.mandate) {
      const { keeperId, since, forSharing, against, open } = camp.mandate;
      const keeper = world.people[keeperId];
      const available =
        keeper.at.x === camp.site.x &&
        keeper.at.y === camp.site.y &&
        !["Sleep", "SleepUnderRoof", "Resting", "OutOfLeads"].includes(keeper.goal.code);
      const rule = open ? "Share the last portion" : "Contributor first";
      mandate.dataset.hour = String(since);
      mandate.dataset.relative = String(keeperId);
      mandate.textContent =
        `Keeper: ${keeper.name} · H${since} · ${forSharing} for sharing, ${against} against. ` +
        `${rule}.${available ? "" : " Keeper unavailable: contributor first."}`;
    }
    const store = element("camp-store");
    const stock = camp.reserve ?? (camp.store ? [camp.store] : []);
    store.hidden =
      !camp.workshop &&
      !camp.pot &&
      !camp.lastSmelt &&
      !stock.length &&
      !(world.reserveCapacity && covered);
    store.replaceChildren();
    if (world.reserveCapacity) {
      const count = document.createElement("strong");
      count.textContent = `Camp reserve · ${stock.length} / ${world.reserveCapacity}`;
      store.append(count);
    }
    for (const { gathererId, food, tradedAt, goatPack } of stock) {
      const link = document.createElement("button");
      link.type = "button";
      link.dataset.hour = String(tradedAt ?? food.packedAt);
      link.dataset.relative = String(gathererId);
      const source = goatPack
        ? `led a pack goat at H${food.packedAt}`
        : tradedAt
          ? `traded it at H${tradedAt}`
          : `stocked it at H${food.packedAt}`;
      link.textContent =
        `1 shared portion · ${world.people[gathererId].name} ${source} · ` +
        `Spoils at H${food.spoilsAt}`;
      store.append(link);
    }
    potteryShelf(world, camp, (label, hour, id, detail) => {
      const link = document.createElement("button");
      link.type = "button";
      link.dataset.hour = String(hour);
      link.dataset.relative = String(id);
      link.textContent = detail ? `${label} · ${detail}` : label;
      store.append(link);
    });
    const pile = element("camp-woodpile");
    const poles = camp.woodpile ?? [];
    pile.hidden = !world.woodpileCapacity || (!covered && !poles.length);
    pile.replaceChildren();
    if (!pile.hidden) {
      const count = document.createElement("strong");
      count.textContent = `Woodpile · ${poles.length} / ${world.woodpileCapacity}`;
      pile.append(count);
      for (const [i, pole] of poles.entries()) {
        const link = document.createElement("button");
        link.type = "button";
        link.dataset.hour = String(pole.storedAt);
        link.dataset.relative = String(pole.supplierId);
        const use = i === 0 ? "Roof reserve" : "Spare pole";
        link.textContent = `${use} · ${world.people[pole.supplierId].name} · H${pole.storedAt}`;
        pile.append(link);
      }
      if (camp.rack) {
        const { makerId, builtAt } = camp.rack;
        const link = document.createElement("button");
        link.type = "button";
        link.dataset.hour = String(builtAt);
        link.dataset.relative = String(makerId);
        link.textContent = `Drying rack · ${world.people[makerId].name} · H${builtAt}`;
        pile.append(link);
      }
    }
    showWork(world, camp.shelter, "camp");
  }
  const state = showHomePlan(world, bed);
  element("bed-art").replaceChildren(drawBed(bed));
  element("bed-name").textContent = `${state} · Locate (${bed.site.x}, ${bed.site.y})`;
  showWork(world, bed, "bed");
  const when = element("lesson-hour");
  element("bed-lesson").textContent = shelterLesson(world, world.people[id]);
  when.hidden = !lesson;
  if (lesson) {
    when.dataset.hour = String(lesson.tick);
    when.textContent = `H${lesson.tick}`;
  } else {
    delete when.dataset.hour;
  }
}

function showHomePlan(world: World, bed: ShelterPlot) {
  const { plan, covered } = bed;
  element("home-plan").hidden = !plan;
  if (!plan) return covered ? "Roofed" : bed.parts.length ? "Open frame" : "Tree cover";

  function visit(label: string, id: number, tick: number) {
    const link = document.createElement("button");
    link.type = "button";
    link.dataset.hour = String(tick);
    link.dataset.relative = String(id);
    link.textContent = `${label} · H${tick}`;
    return link;
  }

  const { method, estimatedHours, builderId, neighborId, tick, foundation, wall, opening } = plan;
  element("home-choice").textContent = `${method} · ${estimatedHours} h estimated`;
  const agreement = element("home-agreement");
  agreement.replaceChildren(visit(`Plan by ${world.people[builderId].name}`, builderId, tick));
  if (method === "Extend" && neighborId !== null)
    agreement.append(visit(`${world.people[neighborId].name} agreed`, neighborId, tick));
  element("home-reason").textContent = plan.reason;

  const sides = { NW: "north", NE: "east", SE: "south", SW: "west" };
  function row(kind: string, edge: Corner, piece: HomePiece | null) {
    const item = document.createElement("li");
    const label = document.createElement("b");
    const work = document.createElement("span");
    item.append(label, work);
    if (!piece) {
      label.textContent = `${kind} · ${sides[edge]}`;
      work.textContent = "Planned";
    } else {
      const { from, to, material, hours, builderId, tick } = piece;
      label.textContent = `${kind} · ${sides[from]} (${from}–${to})`;
      work.textContent = `${material} · ${hours} h`;
      const name = world.people[builderId].name;
      const link = visit(name, builderId, tick);
      link.setAttribute("aria-label", `${kind} by ${name} · H${tick}`);
      item.append(link);
    }
    return item;
  }
  element("home-pieces").replaceChildren(
    row("Footing", plan.wallEdge, foundation),
    row(neighborId === null ? "Wall" : "Shared wall", plan.wallEdge, wall),
    row("Opening", plan.doorEdge, opening),
  );
  if (!covered) return "Unfinished · No roof";
  return foundation && wall && opening ? "Roofed and enclosed" : "Roofed · Unfinished enclosure";
}

function showWork(world: World, bed: ShelterPlot, prefix: "camp" | "bed") {
  const forks = bed.forks.length ? `Tree forks: ${bed.forks.join(", ")}` : "No tree forks";
  const stock = `${bed.branches} ${bed.branches === 1 ? "bough" : "boughs"} left`;
  element(`${prefix}-stock`).textContent =
    `${forks} · ${stock}${bed.gathered ? " · 1 gathered" : ""}`;
  const rows = bed.parts.map(({ kind, from, to, builderId, tick, pole }) => {
    const row = document.createElement("li");
    const label = document.createElement("b");
    label.textContent = `${kind} · ${from === to ? from : `${from}–${to}`}`;
    const hour = document.createElement("button");
    hour.type = "button";
    hour.dataset.hour = String(tick);
    hour.dataset.relative = String(builderId);
    hour.textContent = `H${tick}`;
    hour.setAttribute("aria-label", `Revisit ${kind.toLowerCase()} at hour ${tick}`);
    row.append(label, world.people[builderId].name, hour);
    if (pole) {
      const supplier = document.createElement("button");
      supplier.type = "button";
      supplier.className = "pole-source";
      supplier.dataset.hour = String(pole.storedAt);
      supplier.dataset.relative = String(pole.supplierId);
      supplier.textContent = `Pole from ${world.people[pole.supplierId].name} · H${pole.storedAt}`;
      row.append(supplier);
    }
    return row;
  });
  element(`${prefix}-parts`).replaceChildren(...rows);
}
