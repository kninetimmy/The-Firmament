import {
  alive,
  type Cell,
  dependent,
  dwellingName,
  orchardAt,
  type Person,
  type ShelterPlot,
  type World,
} from "./model";

export type PlotView = { memory?: Person["memory"] };

function sameSite(a: Cell | undefined, b: Cell) {
  return a?.x === b.x && a.y === b.y;
}

function text(tag: string, label: string) {
  const node = document.createElement(tag);
  node.textContent = label;
  return node;
}

export function plotLink(root: HTMLElement, label: string, choose: () => void, detail?: string) {
  const button = document.createElement("button");
  button.type = "button";
  button.append(text("strong", label));
  if (detail) button.append(text("span", detail));
  button.onclick = choose;
  root.append(button);
  return button;
}

export function plotOccupancy(site: Cell, residents: Person[]) {
  if (!residents.length) return "Vacant · No residents";
  const here = residents.filter((p) => sameSite(p.at, site)).length;
  return `Occupied · ${here} here · ${residents.length - here} away`;
}

export function shelterPieces(bed: ShelterPlot) {
  const pieces: string[] = [];
  const dwelling = dwellingName(bed);
  if (dwelling) pieces.push(dwelling);
  if (bed.dwelling?.mud) pieces.push(`mud walls H${bed.dwelling.mud.dugAt}`);
  if (bed.dwelling?.brace) pieces.push(`brace H${bed.dwelling.brace.tick}`);
  if (bed.dwelling?.door) pieces.push(`door H${bed.dwelling.door.tick}`);
  for (const kind of ["Post", "Beam", "Roof"]) {
    const count = bed.parts.filter((part) => part.kind === kind).length;
    if (count) pieces.push(`${count} ${kind.toLowerCase()}${count === 1 ? "" : "s"}`);
  }
  const { plan } = bed;
  if (plan?.foundation) pieces.push(`footing (${plan.foundation.material})`);
  if (plan?.wall)
    pieces.push(`${plan.neighborId === null ? "wall" : "shared wall"} (${plan.wall.material})`);
  if (plan?.opening) {
    const side = { NW: "north", NE: "east", SE: "south", SW: "west" };
    pieces.push(`opening to the ${side[plan.opening.from]}`);
  }
  if (bed.gathered) pieces.push("1 gathered bough");
  return pieces.length ? `Pieces: ${pieces.join(" · ")}` : "No built pieces";
}

function homeCondition(bed: ShelterPlot) {
  const { covered, plan, parts, gathered } = bed;
  const dwelling = dwellingName(bed);
  if (dwelling) return dwelling;
  if (plan) {
    if (!covered) return "Unfinished · No roof";
    return plan.foundation && plan.wall && plan.opening
      ? "Roofed and enclosed"
      : "Roofed · Unfinished enclosure";
  }
  if (covered) return "Roofed";
  return parts.length ? "Open frame" : gathered ? "Unroofed bed" : "Tree cover";
}

export function inspectHome(
  root: HTMLElement,
  world: World,
  site: Cell,
  person: (id: number) => void,
) {
  // Match the map: the last non-dependent bed is drawn when generations reuse a site.
  const bed = world.shelters?.findLast(
    (plot, i) => sameSite(plot.site, site) && !dependent(world, world.people[i]),
  );
  if (!bed) return;
  const living = world.people.filter((p) => alive(p) && !p.base);
  const adults = living.filter(
    (p) => !dependent(world, p) && sameSite(world.shelters?.[p.claim?.plotId ?? p.id]?.site, site),
  );
  const ids = new Set(adults.map((p) => p.id));
  const children = living.filter((p) => {
    const carer = p.caregiver?.personId ?? p.parentId;
    return carer !== undefined && ids.has(carer) && dependent(world, p);
  });
  const residents = [...adults, ...children];
  root.append(
    text("h3", "Home"),
    text("p", `${homeCondition(bed)} · ${plotOccupancy(site, residents)}`),
    text("p", shelterPieces(bed)),
  );
  for (const p of residents)
    plotLink(
      root,
      p.name,
      () => person(p.id),
      sameSite(p.at, site) ? "Resident · Here" : "Resident · Away",
    );
}

export function plotOrchard(
  root: HTMLElement,
  world: World,
  site: Cell,
  revisit: (hour: number, id: number) => void,
  memory?: PlotView["memory"],
) {
  const fruit = orchardAt(world, site);
  if (!fruit?.orchard) return;
  const portions = (n: number) => `${n} ${n === 1 ? "portion" : "portions"}`;
  if (memory) {
    const sight = memory.findLast((s) => s.patchId === fruit.id);
    if (sight)
      root.append(text("p", `Orchard · ${portions(sight.portions)} last seen H${sight.tick}`));
    return;
  }
  const { growerId, seedPatchId, sownAt, ripeAt } = fruit.orchard;
  const stage = world.tick < ripeAt ? `Due H${ripeAt}` : `${portions(fruit.portions)} ripe`;
  plotLink(
    root,
    `Orchard · ${stage}`,
    () => revisit(sownAt, growerId),
    `${world.people[growerId].name} planted seed from ${world.patches[seedPatchId].name} at H${sownAt}.`,
  );
  if (world.tick >= ripeAt)
    plotLink(root, `First fruit · H${ripeAt}`, () => revisit(ripeAt, growerId));
}
