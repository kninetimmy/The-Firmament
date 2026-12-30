import { tile } from "./art";
import { circumference, longitude } from "./frontier";
import { alive, type Camp, type Cell, type Person, type World } from "./model";
import { plotKey } from "./plot-art";

type Charter = NonNullable<Camp["territory"]>;
type Claim = Charter["claims"][number];
export type Territory = Charter & {
  key: string;
  seat: Cell;
  ink: string;
  // Offsets from the seat, so a border over the date line stays in one piece.
  plots: Cell[];
  contested: number;
  box: { left: number; top: number; right: number; bottom: number };
  // The middle of the northernmost and southernmost rows, where a name can sit.
  crown: number;
  foot: number;
};
type Claimant = { territory: Territory; claim: Claim };
export type TerritoryIndex = {
  // In founding order. A lapsed territory keeps its place without any plots.
  list: Territory[];
  seats: Map<string, Territory>;
  ground: Map<string, Claimant[]>;
};

export function supportsTerritories({ rules }: World) {
  const version = /^frontier-(\d+)$/.exec(rules)?.[1];
  return version !== undefined && Number(version) >= 126;
}

export const count = (n: number, one: string, many = `${one}s`) => `${n} ${n === 1 ? one : many}`;
export const address = ({ x, y }: Cell) => `(${x}, ${y})`;
const names = new Intl.ListFormat("en-GB");
export const together = (claimants: Claimant[]) =>
  names.format(claimants.map((c) => c.territory.name));

const period = circumference / tile;
const step = (from: number, to: number, wraps: boolean) =>
  wraps ? longitude(to - from, period) : to - from;

// Dark enough to read on pasture, sand and snow. Madder comes first.
const inks = [
  "#a62239",
  "#27509f",
  "#b84a0c",
  "#7b3190",
  "#0a6b70",
  "#846200",
  "#b3327a",
  "#5e3a26",
];

// Look only at older seats, which never move. A color then stays the same as
// borders shift, later towns appear or the viewer returns to an earlier hour.
function chooseInk(seat: Cell, older: Territory[], wraps: boolean) {
  const nearest = inks.map(() => Infinity);
  for (const { ink, seat: other } of older) {
    const i = inks.indexOf(ink);
    const dx = step(seat.x, other.x, wraps);
    const dy = other.y - seat.y;
    nearest[i] = Math.min(nearest[i], dx * dx + dy * dy);
  }
  return inks[nearest.indexOf(Math.max(...nearest))];
}

// The middle of the first unbroken run of plots along a row.
function middleOf(plots: Cell[], row: number) {
  const columns = plots
    .filter((p) => p.y === row)
    .map((p) => p.x)
    .sort((a, b) => a - b);
  const gap = columns.findIndex((x, i) => i > 0 && x !== columns[i - 1] + 1);
  const end = columns[(gap < 0 ? columns.length : gap) - 1];
  return (columns[0] + end + 1) / 2;
}

function build(camps: Camp[], wraps: boolean, previous: Territory[]): TerritoryIndex {
  const list: Territory[] = [];
  const ground: TerritoryIndex["ground"] = new Map();
  const charters = camps.flatMap(({ site, territory }) => (territory ? [{ site, territory }] : []));
  charters.sort(
    (a, b) =>
      a.territory.foundedAt - b.territory.foundedAt || a.site.y - b.site.y || a.site.x - b.site.x,
  );
  // A changed border does not change the choice of ink. Reuse the common
  // sequence of seats, including when going back to an earlier year.
  let sameOrder = true;
  for (const { site: seat, territory: charter } of charters) {
    const key = plotKey(seat);
    const prior = previous[list.length];
    sameOrder &&= prior?.key === key;
    const box = { left: 0, top: 0, right: 0, bottom: 0 };
    const plots = charter.claims.map(({ site }) => {
      const x = step(seat.x, site.x, wraps);
      const y = site.y - seat.y;
      box.left = Math.min(box.left, x);
      box.top = Math.min(box.top, y);
      box.right = Math.max(box.right, x + 1);
      box.bottom = Math.max(box.bottom, y + 1);
      return { x, y };
    });
    const territory: Territory = {
      ...charter,
      key,
      seat,
      ink: sameOrder ? prior.ink : chooseInk(seat, list, wraps),
      plots,
      contested: 0,
      box,
      crown: plots.length ? middleOf(plots, box.top) : 0,
      foot: plots.length ? middleOf(plots, box.bottom - 1) : 0,
    };
    list.push(territory);
    for (const claim of charter.claims) {
      const key = plotKey(claim.site);
      const claimants = ground.get(key) ?? [];
      claimants.push({ territory, claim });
      ground.set(key, claimants);
    }
  }
  for (const claimants of ground.values()) {
    if (claimants.length > 1) for (const { territory } of claimants) territory.contested++;
  }
  return { list, seats: new Map(list.map((t) => [t.key, t])), ground };
}

const none: TerritoryIndex = { list: [], seats: new Map(), ground: new Map() };
const indexes = new WeakMap<Camp[], TerritoryIndex>();
let latest = { named: [] as Camp[], wraps: false, index: none };

// Every update brings a new array of camps, but most rows are the same objects.
// Read the camps once per update and keep the last index until a claim changes.
export function territoryIndex({ camps, wraps }: World) {
  if (!camps) return none;
  const known = indexes.get(camps);
  if (known) return known;
  const named = camps.filter((camp) => camp.territory);
  const same =
    wraps === latest.wraps &&
    named.length === latest.named.length &&
    named.every((camp, i) => {
      const before = latest.named[i];
      return (
        camp === before ||
        (plotKey(camp.site) === plotKey(before.site) &&
          JSON.stringify(camp.territory) === JSON.stringify(before.territory))
      );
    });
  const previous = wraps === latest.wraps ? latest.index.list : [];
  latest = { named, wraps, index: same ? latest.index : build(named, wraps, previous) };
  indexes.set(camps, latest.index);
  return latest.index;
}

export function claimants(world: World, site: Cell) {
  return territoryIndex(world).ground.get(plotKey(site)) ?? [];
}

// Living people who have pledged to a seat, wherever they are now.
export function members(world: World) {
  const counts = new Map<string, number>();
  for (const person of world.people) {
    if (!person.allegiance || !alive(person)) continue;
    const key = plotKey(person.allegiance.seat);
    counts.set(key, 1 + (counts.get(key) ?? 0));
  }
  return counts;
}

// A pledge and a location are separate facts. Neither implies the other.
export function standing(world: World, person: Person) {
  const here = claimants(world, person.at);
  const { allegiance } = person;
  if (!allegiance) return { here };
  const key = plotKey(allegiance.seat);
  const territory = territoryIndex(world).seats.get(key);
  return {
    here,
    pledge: {
      seat: key,
      name: territory?.name ?? `Territory at ${address(allegiance.seat)}`,
      since: allegiance.since,
      former: !alive(person) || !territory?.plots.length,
      abroad: !here.some((c) => c.territory.key === key),
    },
  };
}

export function claimLabel(world: World, site: Cell) {
  const here = claimants(world, site);
  if (!here.length) return "";
  if (here.length > 1) return `Contested · ${together(here)}`;
  const [{ territory, claim }] = here;
  const voter = (id: number) => world.people[id].name;
  return (
    `${territory.name} · Claimed H${claim.markedAt} by ${voter(claim.personId)}, ` +
    `seconded by ${voter(claim.secondId)}`
  );
}

const steps = [
  [1, 0],
  [0, 1],
  [-1, 0],
  [0, -1],
];
const corners = [
  [0, 0],
  [1, 0],
  [1, 1],
  [0, 1],
];

// Trace the edge of a set of plots with the claimed ground always on the right.
// Outer loops therefore run clockwise and holes run the other way.
export function outline(plots: Cell[]) {
  const held = new Set(plots.map(plotKey));
  const edges = new Set<string>();
  for (const { x, y } of plots) {
    for (let side = 0; side < 4; side++) {
      const [dx, dy] = steps[(side + 3) % 4];
      if (held.has(plotKey({ x: x + dx, y: y + dy }))) continue;
      const [cx, cy] = corners[side];
      edges.add(`${x + cx},${y + cy},${side}`);
    }
  }
  const loops: Cell[][] = [];
  for (const first of edges) {
    const loop: Cell[] = [];
    let edge = first;
    do {
      edges.delete(edge);
      const [x, y, side] = edge.split(",").map(Number);
      const at = { x: x + steps[side][0], y: y + steps[side][1] };
      // Turn right first. Plots that only touch at a corner then keep separate borders.
      const next = [1, 0, 3]
        .map((turn) => ({ turn, key: `${at.x},${at.y},${(side + turn) % 4}` }))
        .find(({ key }) => key === first || edges.has(key));
      if (!next) throw new Error("A territory border does not close.");
      if (next.turn) loop.push(at);
      edge = next.key;
    } while (edge !== first);
    loops.push(loop);
  }
  return loops;
}

export function isHole(loop: Cell[]) {
  let area = 0;
  loop.forEach(({ x, y }, i) => {
    const next = loop[(i + 1) % loop.length];
    area += x * next.y - next.x * y;
  });
  return area < 0;
}
