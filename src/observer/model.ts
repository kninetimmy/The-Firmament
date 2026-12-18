export type Cell = { x: number; y: number };
export type RegionLife = {
  capacity: number;
  forage: number;
  goats: number;
  horses: number;
  weather: "Clear" | "Storm" | "Snow" | "Hurricane" | "Wildfire" | "Impact";
};
export type Ecology = { regionSize: number; columns: number; regions: RegionLife[] };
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
export type Mandate = {
  keeperId: number;
  since: number;
  forSharing: number;
  against: number;
  open: boolean;
};
export type Camp = {
  site: Cell;
  origin?: {
    from: Cell;
    departedAt: number;
    settledAt: number;
    leaderId: number;
    partnerId: number | null;
  } | null;
  field?: {
    growerId: number;
    seedPatchId: number;
    sownAt: number;
    tendedAt?: number;
    ripeAt: number;
    yield: number;
    portions: number;
  };
  lastDamage?: { tick: number; cause: RegionLife["weather"]; roofLost: boolean };
  herd?: {
    count: number;
    keeperId: number;
    fedAt: number;
    grewAt: number;
    milkedAt: number | null;
  };
  shelter?: ShelterPlot;
  builderId: number;
  store?: CampPortion;
  reserve?: CampPortion[];
  woodpile?: CampPole[];
  mandate?: Mandate;
  tally?: { markedAt: number; vote: Mandate };
  founded: number;
  lastUsed: number;
  uses: number;
  decayHours: number;
};
type Skill = {
  practice: number;
  practicedAt: number | null;
  lesson?: { teacherId: number; tick: number; practicedAt: number } | null;
};
export type Person = {
  id: number;
  pursuit?: {
    aim: "Explore" | "Build" | "Provide" | "Teach";
    since: number;
    curiosity?: { water: Cell; seenAt: number };
    navigation?: Skill | null;
    building?: Skill | null;
    provisioning?: Skill | null;
    teaching?: Skill | null;
  };
  pressure?: { since: number; site: Cell; witnesses: number; portions: number };
  trail?: Cell[];
  trek?: {
    since: number;
    from: Cell;
    fromCamp?: boolean;
    exploration?: { home: Cell; trailAtDeparture: number; turnedAt: number | null };
    waterFrom?: Cell;
    leaderId: number;
    partnerId: number | null;
    food: { patchId: number; packedAt: number; spoilsAt: number } | null;
    lastWater: number | null;
  };
  boat?: {
    launch: Cell;
    timber: boolean;
    workLeft: number;
    lastLaunch: number | null;
  };
  voyage?: {
    since: number;
    course: Cell[];
    waterFrom: Cell | null;
    returnIndex: number | null;
    fishFrom: Cell | null;
    damaged: boolean;
    ashore: number | null;
    cargo: { patchId: number; packedAt: number; spoilsAt: number } | null;
  };
  seamanship?: number;
  localWeather?: RegionLife["weather"];
  farming?: { harvests: number; avoidAutumn: boolean; pickFirst?: boolean };
  mount?: { tamedAt: number; practicedAt: number | null; learnedAt: number | null };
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
    code: string;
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
  code: string;
  kind: string;
  detail: string;
  patchId: number | null;
  mealChoice?: MealChoice;
};
export type World = {
  rules: string;
  ecology?: Ecology;
  wildlife?: { site: Cell; horse: boolean }[];
  wraps: boolean;
  hasCouncils: boolean;
  hasEmbers: boolean;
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
  patches: {
    id: number;
    name: string;
    site: Cell;
    portions: number;
    regrowHours: number;
    isBlackberry?: boolean;
  }[];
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
  return world.wraps;
}

export function alive(person: Person) {
  return person.goal.code !== "Died" && person.goal.code !== "Starved";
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

export function shelterLesson(world: World, person: Person) {
  const { lesson, id } = person;
  if (!lesson) return "Has yet to learn how to support a roof.";
  if (lesson.teacherId !== null) {
    const teacher = world.people[lesson.teacherId].name;
    return lesson.practiced
      ? `Practiced supporting a roof with ${teacher}.`
      : `Watched ${teacher} lay a roof.`;
  }
  // A recent frame may no longer include the hour of discovery.
  const study = world.events.find(
    (e) => e.personId === id && e.tick === lesson.tick && e.code === "Study",
  );
  return study?.detail ?? "Worked out how two supports can carry a roof.";
}

export function campStatus(
  camp: Camp,
  tick: number,
  inhabited: boolean,
): "ruins" | "inhabited" | "camps" {
  if (tick - camp.lastUsed >= camp.decayHours) return "ruins";
  return inhabited ? "inhabited" : "camps";
}

export function campConnections(world: World, camp: Camp) {
  const camps = world.camps ?? [];
  const from = camp.origin?.from;
  const source = from && camps.find((c) => c.site.x === from.x && c.site.y === from.y);
  const branches = camps.filter(
    (c) => c.origin?.from.x === camp.site.x && c.origin.from.y === camp.site.y,
  );
  return { source, branches };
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
