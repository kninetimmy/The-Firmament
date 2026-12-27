import { block, oval, sapling, stoneRing, surface } from "./art";
import { corners, homeEdges } from "./home-art";
import {
  alive,
  type Corner,
  dependent,
  element,
  type HomePiece,
  type Person,
  shelterLesson,
  type ShelterPlot,
  type World,
} from "./model";
import { potteryShelf } from "./settlements";

export function treeCover(bed: ShelterPlot) {
  const g = surface(32, 36);
  const west = (bed.site.x + bed.site.y) % 2 === 0;
  oval(g, "#47603966", 17, 26, 13, 6);
  oval(g, "#c3a761", 15, 24, 11, 5);
  oval(g, "#dfc27b", 14, 24, 9, 4);
  g.imageSmoothingEnabled = false;
  g.drawImage(sapling(west ? 0 : 1), west ? 0 : 14, 1, 18, 22);
  return g.canvas;
}

// The ridge follows the high edge. Keep the cutaway on the south so faces
// are legible in the same opening whichever way the beam runs.
function roofedBed(bed: ShelterPlot) {
  const g = surface(32, 36);
  const ink = "#352e29";
  const edge = bed.parts.find((part) => part.kind === "Beam")?.from;
  if (!edge) throw new Error("Covered shelter has no beam.");
  oval(g, "#203b365e", 17, 26, 14, 7);
  oval(g, "#97613b", 16, 27, 13, 5);
  oval(g, "#d7a85e", 15, 28, 11, 4);
  block(g, ink, 3, 11, 26, 18);
  block(g, "#593929", 5, 17, 22, 11);
  block(g, "#251f24", 7, 15, 18, 12);
  block(g, "#694432", 8, 24, 16, 4);
  for (const x of [4, 25]) {
    block(g, "#95512b", x, 15, 3, 13);
    block(g, "#e3a654", x, 17, 1, 10);
    for (const y of [18, 25]) {
      block(g, ink, x - 1, y, 5, 2);
      block(g, "#f8cf78", x, y, 3);
    }
  }
  block(g, ink, 5, 28, 22, 2);
  block(g, "#b8763e", 6, 28, 19);
  block(g, "#efbf73", 7, 28, 9);
  block(g, "#8f6238", 11, 31, 8);
  thatch(g, bed, edge);
  return g.canvas;
}

function thatch(g: CanvasRenderingContext2D, bed: ShelterPlot, edge: Corner) {
  const ink = "#352e29";
  const lean = edge === "NW" || edge === "SW" ? -1 : 1;
  const [dark, mid, sun, tip] = [
    ["#384731", "#687933", "#a6ab46", "#e5d580"],
    ["#594126", "#9a632e", "#cd933d", "#f6d27b"],
    ["#314937", "#52754a", "#92aa59", "#e3d478"],
  ][Math.abs(bed.site.x + bed.site.y + corners.indexOf(edge)) % 3];
  // Cut back the eaves on a home plan to reveal all four edges.
  const last = bed.plan ? 1 : 2;
  const top = bed.plan ? 6 : 0;
  const span = bed.plan ? 14 : 22;
  const start = (g.canvas.width - span) / 2;
  for (let row = last; row >= 0; row--) {
    const y = bed.plan ? 8 + row * 3 : 3 + row * 4;
    const left = start - 2 * row + (last - row) * lean;
    const width = span + 4 * row;
    block(g, ink, left, y, width, 5);
    for (let j = 1; j < width - 1; j++) {
      const x = left + j;
      const end = (x * 7 + row * 3 + bed.site.x) & 3;
      block(g, ink, x, y + 3, 1, 2 + (end >> 1));
      block(g, dark, x, y, 1, 4 + (end >> 1));
      if (end !== 0) block(g, mid, x, y, 1, 2 + end);
      if (j < width - 5 && end !== 1) block(g, sun, x, y, 1, end === 2 ? 3 : 2);
      if (j < width / 2 && end === 2) block(g, tip, x, y + 1);
    }
  }
  const ridge = start - 1 + last * lean;
  block(g, ink, ridge, top + 1, span + 2, 3);
  block(g, "#cb8342", ridge + 1, top + 2, span);
  for (const x of [ridge + 3, ridge + span - 4]) {
    block(g, ink, x, top, 3, 5);
    block(g, "#f4cb78", x + 1, top + 1, 1, 3);
  }
}

export function drawBed(bed: ShelterPlot) {
  if (bed.covered && !bed.plan) return roofedBed(bed);
  const g = surface(28, 28);
  oval(g, "#24393866", 14, 17, 13, 9);
  oval(g, "#bb8954", 14, 16, 12, 8);
  oval(g, "#dfb568", 13, 15, 10, 6);
  if (bed.plan) homeEdges(g, bed.plan);
  for (const [i, corner] of corners.entries()) {
    const fork = bed.forks.includes(corner);
    if (!fork && !bed.parts.some((p) => p.kind === "Post" && p.from === corner)) continue;
    const x = i === 0 || i === 3 ? 5 : 22;
    const y = i < 2 ? 5 : 22;
    block(g, "#493629", x - 1, y, 3, 5);
    block(g, "#e1a14c", x, y, 1, 4);
    block(g, "#493629", x - 2, y - 1, 5, 2);
    if (fork) {
      oval(g, "#38543a", x, y - 1, 3, 2);
      block(g, "#a3ba5a", x - 2, y - 2, 3, 1);
    } else block(g, "#ffda85", x - 1, y - 1, 3, 1);
  }

  const beam = bed.parts.find((p) => p.kind === "Beam");
  if (bed.covered) {
    if (!beam) throw new Error("Covered shelter has no beam.");
    block(g, "#352e29", 6, 12, 16, 10);
    block(g, "#694432", 7, 20, 14);
    thatch(g, bed, beam.from);
  } else if (beam) {
    g.save();
    g.translate(14, 14);
    g.rotate((corners.indexOf(beam.from) * Math.PI) / 2);
    if (bed.plan) g.translate(0, 3);
    block(g, "#482f24", -11, -10, 22, 3);
    block(g, "#d38540", -10, -10, 19, 1);
    for (const x of [-9, 8]) block(g, "#f4d286", x, -11, 1, 5);
    g.restore();
  }
  if (bed.gathered) {
    block(g, "#573b29", 9, 18, 12, 3);
    block(g, "#f0b262", 10, 18, 10, 1);
    oval(g, "#557540", 8, 18, 4, 2);
    block(g, "#aec94f", 6, 17, 4, 1);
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
  const seats = new Map<number, { offset: number; scale: number }>();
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
    inside.forEach((p, i) => {
      const offset = inside.length === 1 ? 0 : (i / (inside.length - 1) - 0.5) * 9;
      const scale = dependent(world, p) ? 0.46 : inside.length === 1 ? 0.7 : 0.55;
      seats.set(p.id, { offset, scale });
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
