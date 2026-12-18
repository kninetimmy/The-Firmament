export type Cell = { x: number; y: number };
export type Corner = "NW" | "NE" | "SE" | "SW";
type CampPole = { supplierId: number; tree: Cell; storedAt: number };
export type ShelterPlot = {
  site: Cell;
  forks: Corner[];
  branches: number;
  gathered: boolean;
  covered: boolean;
  parts: {
    kind: "Post" | "Beam" | "Roof";
    from: Corner;
    to: Corner;
    builderId: number;
    tick: number;
    pole?: CampPole;
  }[];
};
type CampPortion = {
  gathererId: number;
  tradedAt?: number;
  food: { patchId: number; packedAt: number; spoilsAt: number };
};
export type Camp = {
  site: Cell;
  shelter?: ShelterPlot;
  builderId: number;
  store?: CampPortion;
  reserve?: CampPortion[];
  woodpile?: CampPole[];
  mandate?: { keeperId: number; since: number; forSharing: number; against: number; open: boolean };
  founded: number;
  lastUsed: number;
  uses: number;
  decayHours: number;
};
export type Person = {
  id: number;
  encounters?: { otherId: number; tick: number; action: string; refused: boolean }[];
  custom?: {
    teacherId: number;
    learnedAt: number;
    site: Cell;
    keeperId: number;
    voteAt: number;
    origin: Cell;
    shareLast: boolean;
  };
  bornAt?: number;
  claim?: { plotId: number; previousId: number; since: number };
  wedgeAt?: number;
  timberFrom?: Cell;
  expedition?: {
    since: number;
    from: Cell;
    resumeAt: Cell | null;
    food: { patchId: number; spoilsAt: number } | null;
  };
  ember?: { fireId: number; destination: Cell; takenAt: number; coldAt: number };
  provision?: { patchId: number; packedAt: number; storedAt: number | null; spoilsAt: number };
  trip?: {
    guided?: boolean;
    since: number;
    course: Cell[];
    food: { patchId: number; packedAt: number; storedAt: number };
    eatBy: number;
    ateAt: number | null;
    endedAt: number | null;
  };
  directions?: { teacherId: number; tick: number; since: number; patchId: number; course: Cell[] };
  name: string;
  home: Cell;
  at: Cell;
  hunger: number;
  thirst: number;
  fatigue: number;
  detour: number;
  goal: {
    action: string;
    reason: string;
    since: number;
    patchId: number | null;
    mealPartnerId?: number;
  };
  memory: { patchId: number; portions: number; tick: number }[];
  lead?: { personId: number; tick: number; from: Cell; to: Cell };
  parentId?: number;
  caregiver?: { personId: number; since: number };
  base?: { site: Cell; patchId: number; since: number };
  lesson?: { tick: number; teacherId: number | null; practiced?: boolean };
  sites?: { site: Cell; tick: number; ruins: boolean; roofed?: boolean }[];
};
export type Hearth = {
  plotId: number;
  campSite?: Cell;
  litAt: number;
  outAt: number;
  woodAtBurnout: number | null;
};
type MealChoice = {
  hunger: number;
  thirst: number;
  portions: number;
  waterSteps: number;
  returnSteps: number;
  thirstDirect: number;
  thirstAfterStop: number;
  hungerBlocksWalk: boolean;
  foodFirst: boolean;
};
export type Incident = {
  tick: number;
  personId: number;
  kind: string;
  detail: string;
  patchId: number | null;
  mealChoice?: MealChoice;
};
export type World = {
  rules: string;
  hoursPerYear?: number;
  reserveCapacity?: number;
  woodpileCapacity?: number;
  timberRegrowHours?: number;
  extinctAt?: number;
  newAges?: {
    extinctAt: number;
    requestedAt: number;
    foundedAt: number;
    bank: Cell;
    firstId: number;
  }[];
  careHours?: number;
  season?: "Spring" | "Summer" | "Autumn" | "Winter";
  seed: number;
  tick: number;
  terrain: string[];
  patches: { id: number; name: string; site: Cell; portions: number; regrowHours: number }[];
  people: Person[];
  camps?: Camp[];
  fellings?: { site: Cell; tick: number; personId: number }[];
  shelters?: ShelterPlot[];
  fire?: Hearth;
  kindled?: Hearth[];
  events: Incident[];
};
export type Frame = {
  world: World;
  paused: boolean;
  tickMs: number;
  secondsPerDay: number;
  saveName: string | null;
  failure: string | null;
};

export function hearths(world: World) {
  return world.fire ? [world.fire, ...(world.kindled ?? [])] : [];
}

export function isPlanet(world: World) {
  return [
    "frontier-6",
    "frontier-7",
    "frontier-8",
    "frontier-9",
    "frontier-10",
    "frontier-11",
    "frontier-12",
    "frontier-13",
    "frontier-14",
    "frontier-15",
    "frontier-16",
    "frontier-17",
    "frontier-18",
    "frontier-19",
    "frontier-20",
    "frontier-21",
    "frontier-22",
    "frontier-23",
    "frontier-24",
    "frontier-25",
    "frontier-26",
    "frontier-27",
    "frontier-28",
    "frontier-29",
    "frontier-30",
    "frontier-31",
    "frontier-32",
    "frontier-33",
    "frontier-34",
  ].includes(world.rules);
}

export function alive(person: Person) {
  return person.goal.action !== "Died";
}

export function dependent(world: World, person: Person) {
  if (!world.careHours || !person.bornAt || person.bornAt < 0) return false;
  const hour = alive(person) ? world.tick : person.goal.since;
  return hour - person.bornAt < world.careHours;
}

export function lifeLabel(world: World, person: Person) {
  if (person.bornAt === undefined || !world.hoursPerYear) return "Forager";
  const living = alive(person);
  const hour = living ? world.tick : person.goal.since;
  const age = Math.floor((hour - person.bornAt) / world.hoursPerYear);
  if (age === 0 && living) {
    const days = Math.floor((hour - person.bornAt) / 24);
    return days ? `${days} ${days === 1 ? "day" : "days"} old` : "Newborn";
  }
  return living ? `Age ${age}` : `Died at ${age} · H${hour}`;
}

export function residents(world: World, site: Cell) {
  return world.people.filter((p) => p.base?.site.x === site.x && p.base.site.y === site.y);
}

export function households(world: World, site: Cell) {
  const based = residents(world, site).filter(alive);
  const ids = new Set(based.map((p) => p.id));
  const children = world.people.filter((p) => {
    const carer = p.caregiver?.personId ?? p.parentId;
    return (
      alive(p) && dependent(world, p) && carer !== undefined && ids.has(carer) && !ids.has(p.id)
    );
  });
  return [...based, ...children];
}

export function element(id: string) {
  const item = document.getElementById(id);
  if (!item) throw new Error(`Missing element: ${id}`);
  return item;
}
