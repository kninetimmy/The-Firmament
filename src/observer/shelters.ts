import { sapling, stoneRing } from "./art";
import {
  bedDensity,
  boughs,
  clearing,
  corners,
  coveredBed,
  homeEdges,
  lashedBeam,
  mudWalls,
  post,
  struts,
} from "./home-art";
import { illustration } from "./illustration";
import {
  alive,
  type Corner,
  dependent,
  dwellingName,
  element,
  type HomePiece,
  type Person,
  type ShelterPlot,
  shelterLesson,
  type World,
} from "./model";
import { dusk, ellipse, fade, openPen, type Point, scallop } from "./pen";
import { potteryShelf } from "./settlements";

// Post tops in plot order: northwest, northeast, southeast, southwest.
const posts: Point[] = [
  [5.6, 4.6],
  [22.4, 4.6],
  [22.4, 21.6],
  [5.6, 21.6],
];

// Someone sleeping rough keeps a straw bed at the foot of a young tree.
export function treeCover(bed: ShelterPlot) {
  const g = illustration(32, 36, bedDensity);
  const p = openPen(g, 3, 0.2);
  const west = (bed.site.x + bed.site.y) % 2 === 0;
  p.wash(ellipse(17, 26.4, 9.6, 4), fade(dusk, 0.26));
  p.shape(scallop(16, 24.6, 8, 3.4, 9, 0.7), "#eac271", 0.4);
  p.wash(ellipse(14.6, 23.8, 5, 1.9), "#fbe09a");
  for (let i = 0; i < 16; i++) {
    const x = p.between(9.5, 21);
    const y = p.between(22.6, 26.6);
    p.tick([x, y], [x + p.between(1, 2.4), y + p.between(-0.7, 0.7)], 0.24, fade("#96622f", 0.75));
  }
  g.drawImage(sapling(west ? 0 : 1), west ? 1 : 13, 2, 18, 22);
  return g.canvas;
}

export function drawBed(bed: ShelterPlot) {
  if (bed.covered && !bed.plan) {
    const g = illustration(32, 36, bedDensity);
    coveredBed(g, bed);
    return g.canvas;
  }
  const g = illustration(28, 28, bedDensity);
  const p = openPen(g, 7, 0.2);
  // A planned home keeps its walls on the edge of the plot instead.
  const standing = !bed.covered && !bed.plan ? bed.dwelling : undefined;
  clearing(p);
  if (standing?.mud) mudWalls(g, bed);
  if (bed.covered) coveredBed(g, bed);
  if (bed.plan) homeEdges(p, bed.plan);

  for (const [i, corner] of corners.entries()) {
    const fork = bed.forks.includes(corner);
    if (!fork && !bed.parts.some((p) => p.kind === "Post" && p.from === corner)) continue;
    // Keep the northern posts short of a passage in the side below them.
    const passage = bed.plan?.opening?.from === (i === 0 ? "SW" : "NE");
    const [x, y] = posts[i];
    post(p, x, y, i >= 2 ? 4 : passage ? 3.4 : 8, fork);
  }

  const beam = !bed.covered && bed.parts.find((p) => p.kind === "Beam");
  if (beam) {
    const edge = corners.indexOf(beam.from);
    // Set the beam inside a planned wall so both stay in view.
    const inward = bed.plan ? 3 : 0;
    const shift = (at: Point): Point => [
      at[0] + [0, -inward, 0, inward][edge],
      at[1] + [inward, 0, -inward, 0][edge],
    ];
    const ends = [shift(posts[edge]), shift(posts[(edge + 1) % 4])] as const;
    if (standing?.brace) struts(p, ...ends);
    lashedBeam(p, ...ends);
  }
  if (bed.gathered) boughs(p);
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
      // The door stops at the eaves, however many people share the house.
      seats.set(p.id, { scale: dependent(world, p) ? 0.46 : 0.55 });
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
      : (dwellingName(camp.shelter) ??
        (covered ? "Shared roof" : parts.length ? "Shared frame" : "Cleared bed"));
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
  const plan = showHomePlan(world, bed);
  const state = dwellingName(bed) ?? plan;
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
  const { mud, brace, door } = bed.dwelling ?? {};
  function addition(label: string, id: number, tick: number) {
    const row = document.createElement("li");
    const hour = document.createElement("button");
    hour.type = "button";
    hour.dataset.hour = String(tick);
    hour.dataset.relative = String(id);
    hour.textContent = `H${tick}`;
    row.append(label, world.people[id].name, hour);
    rows.push(row);
  }
  if (mud) addition("Mud walls", mud.diggerId, mud.dugAt);
  if (brace) addition("Timber brace", brace.personId, brace.tick);
  if (door) addition("Fitted door", door.personId, door.tick);
  element(`${prefix}-parts`).replaceChildren(...rows);
}
