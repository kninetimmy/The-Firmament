import type { Canal, Diversion } from "./irrigation";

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
export type MasonryWork = { personId: number; tick: number };
export type KilnBatch = MasonryWork & { practiceAt: number; fuel: CampPole };
type Windbreak = {
  clay: { diggerId: number; bank: Cell; dugAt: number };
  water: Cell;
  bricks: KilnBatch | null;
  cement: MasonryWork | null;
  footing: MasonryWork | null;
  wall: MasonryWork | null;
  sand: MasonryWork | null;
  glass: KilnBatch | null;
  fitted: MasonryWork | null;
  lastBreak: MasonryWork | null;
};
type SeedLot = { growerId: number; seedPatchId: number; sownAt: number; keptAt: number };
type RockSight = { site: Cell; seenAt: number; spentAt: number | null };
type RockLoad = {
  diggerId: number;
  sight: RockSight;
  dugAt: number;
  camp: Cell;
  deliveredAt: number | null;
};
type SmeltingLesson = { teacherId: number; beadAt: number; tick: number };
type BladeWork = { personId: number; tick: number };
export type FieldBlade = {
  bead: BladeWork;
  made: BladeWork;
  capacity: number;
  uses: number;
  lastUse: BladeWork | null;
  repair: BladeWork | null;
};
type Smelt = {
  charcoalAt?: number;
  makerId: number;
  tick: number;
  load: RockLoad;
  fuel: CampPole;
  cut: { site: Cell; tick: number; personId: number } | null;
  practiceAt: number | null;
  lesson: SmeltingLesson | null;
  bead: boolean;
};
type DryingRack = { makerId: number; builtAt: number; pole: CampPole; batches: number };
export type HomePiece = {
  from: Corner;
  to: Corner;
  builderId: number;
  tick: number;
  material: string;
  hours: number;
};
export type HomePlan = {
  method: "Build" | "Repair" | "Salvage" | "Extend";
  builderId: number;
  tick: number;
  doorEdge: Corner;
  wallEdge: Corner;
  neighborId: number | null;
  estimatedHours: number;
  reason: string;
  foundation: HomePiece | null;
  wall: HomePiece | null;
  opening: HomePiece | null;
};
export type ShelterPlot = {
  dwelling?: {
    mud: { diggerId: number; bank: Cell; dugAt: number } | null;
    brace: MasonryWork | null;
    door: MasonryWork | null;
  };
  plan?: HomePlan;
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
export type CropSource = {
  site: Cell;
  growerId: number;
  sownAt: number;
  ripeAt: number;
  storedBy: number;
  storedAt: number;
  sawSpoilageAt: number;
};
type Provision = {
  crop?: CropSource;
  millerId?: number;
  farmCrop?: { site: Cell; growerId: number; sownAt: number; ripeAt: number };
  patchId: number;
  packedAt: number;
  storedAt: number | null;
  spoilsAt: number;
  driedAt?: number;
};
type CampPortion = {
  gathererId: number;
  goatPack?: { keeperId: number; fedAt: number; grewAt: number };
  tradedAt?: number;
  food: Provision;
};
type CampPot = {
  charcoalAt?: number;
  makerId: number;
  clay: Cell;
  shapedAt: number;
  firedAt: number | null;
  fuel: CampPole | null;
  sealedAt: number | null;
  portion: CampPortion | null;
  spoilsAt: number | null;
  job?: { builtAt: number; diggerId: number; dugAt: number; wage: CampPortion };
};
export type Mandate = {
  keeperId: number;
  since: number;
  forSharing: number;
  against: number;
  open: boolean;
};
type FallenTimber = { tick: number; pieces: number; frame: ShelterPlot["parts"][number] | null };
type SoilWork = { tick: number; personId: number };
type BranchOrigin = {
  from: Cell;
  departedAt: number;
  settledAt: number;
  leaderId: number;
  partnerId: number | null;
  founders?: number[];
  returnHeading?: number;
};
type LandReport = {
  scoutId: number;
  reportedAt: number;
  patchId: number;
  seenAt: number;
  course: Cell[];
};
export type WellStage = "hole" | "lined" | "maintained" | "silted";
export type Camp = {
  site: Cell;
  farmland?: {
    site: Cell;
    growerId: number;
    sownAt: number;
    ripeAt: number;
    ploughedAt: number | null;
    portions: number;
    yield: number;
  }[];
  plough?: { builderId: number; builtAt: number; uses: number };
  handMill?: { builderId: number; builtAt: number; uses: number };
  hall?: {
    builderId: number;
    helperId: number;
    builtAt: number;
    roadBackerId: number | null;
    roadBackedAt: number | null;
    roadApproverId: number | null;
    roadApprovedAt: number | null;
  };
  mainRoad?: {
    trips: number;
    course: Cell[];
    builderId: number | null;
    openedAt: number | null;
  };
  freighter?: {
    builderId: number;
    startedAt: number;
    hull: { fitterId: number; fittedAt: number } | null;
  };
  proposal?: LandReport;
  granary?: { builderId: number; builtAt: number; pole: CampPole; stock: CampPortion[] };
  freight?: {
    trips: number;
    wheelAt: number | null;
    builtAt: number | null;
    loads: number;
    repairedAt: number | null;
    tendedAt?: number;
  };
  roadworks?: {
    gradedAt: number;
    bridge: { deck: Cell; landing: Cell; builtAt: number; bracedAt?: number } | null;
    stationAt: number | null;
    wagonwayAt?: number;
  };
  street?: {
    approach: Cell;
    trips: number;
    lastTripAt: number;
    pavedAt: number | null;
    runoffAt: number | null;
    siltAt: number | null;
    drainedAt: number | null;
    clearedAt: number | null;
    detourAt: number | null;
    gateAt: number | null;
  };
  commons?: {
    organizerId: number;
    openedAt: number;
    foodTally?: { markerId: number; markedAt: number; portions: number; until: number };
    crowdedAt: number | null;
    sickAt: number | null;
    cleanedAt: number | null;
  };
  soil?: {
    fertility: number;
    bareSince: number | null;
    lastCrop: SoilWork;
    clover: SoilWork | null;
    recovery: {
      code: "SpreadManure" | "TurnedClover" | "FallowRecovery";
      work: SoilWork;
      source: SoilWork | null;
    } | null;
  };
  debris?: FallenTimber;
  lastClearance?: { personId: number; tick: number; ruin: FallenTimber; party?: BranchOrigin };
  well?: { diggerId: number; dugAt: number; stage?: WellStage };
  origin?: BranchOrigin | null;
  twinSeed?: SeedLot;
  lastSeedLoss?: Incident;
  field?: {
    growerId: number;
    seedPatchId: number;
    sownAt: number;
    tendedAt?: number;
    blade?: FieldBlade;
    canal?: Canal;
    diversion?: Diversion;
    twinSeed?: SeedLot;
    ripeAt: number;
    yield: number;
    portions: number;
  };
  lastDamage?: { tick: number; cause: RegionLife["weather"]; roofLost: boolean };
  herd?: {
    butcheredAt?: number;
    hasManure?: boolean;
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
  rack?: DryingRack;
  workshop?: {
    kiln?: {
      lining: { diggerId: number; bank: Cell; dugAt: number };
      flue: MasonryWork | null;
      fuel: { savedAt: number; pole: CampPole } | null;
    };
    builderId: number;
    builtAt: number;
    practiceAt: number;
    load: { diggerId: number; bank: Cell; dugAt: number } | null;
  };
  pot?: CampPot;
  ore?: RockLoad[];
  beads?: number;
  lastSmelt?: Smelt;
  blade?: FieldBlade;
  windbreak?: Windbreak;
  mandate?: Mandate;
  tally?: { markedAt: number; vote: Mandate };
  // Named by two residents at the meeting place. No claims remain once it lapses.
  territory?: {
    name: string;
    foundedAt: number;
    founderId: number;
    witnessId: number;
    claims: { site: Cell; markedAt: number; personId: number; secondId: number }[];
  };
  founded: number;
  lastUsed: number;
  uses: number;
  decayHours: number;
};
type SkillLesson = { teacherId: number; tick: number; practicedAt: number };
type Skill = {
  practice: number;
  practicedAt: number | null;
  lesson?: SkillLesson | null;
};
export type Person = {
  id: number;
  cloak?: {
    bank: Cell;
    cutAt: number;
    wovenAt: number | null;
    hoursLeft: number;
    lastWornAt: number | null;
    timberAt: number | null;
  };
  streak?: RockSight;
  rock?: RockLoad;
  smelting?: { firstBeadAt: number | null; lesson: SmeltingLesson | null };
  drying?: Skill;
  rackMaking?: {
    splitAt: number | null;
    builtAt: number | null;
    lesson: { teacherId: number; tick: number } | null;
    study?: { makerId: number; builtAt: number; tick: number };
  };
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
  illness?: { site: Cell; since: number; until: number };
  trail?: Cell[];
  trailLength?: number;
  knownWells?: Cell[];
  road?: {
    mapperId: number;
    mappedAt: number;
    course: Cell[];
    stop?: { index: number; seenAt: number };
    boughtAt?: number;
    teacherId: number | null;
    learnedAt: number | null;
  };
  trek?: {
    since: number;
    from: Cell;
    march?: { step: number; drinks: number; guide: LandReport | null; adults: number[] | null };
    fromCamp?: boolean;
    caravan?: {
      course: Cell[];
      stores: Provision[];
      drinks: number;
      seekingBed: boolean;
      orchard: number | null;
      coastAt: number | null;
      trade?: { index: number; returning: boolean; waitedAt?: number; missedAt?: number };
    };
    exploration?: { home: Cell; trailAtDeparture: number; turnedAt: number | null };
    waterFrom?: Cell;
    leaderId: number;
    partnerId: number | null;
    food: Provision | null;
    lastWater: number | null;
  };
  cargo?: { food: Provision; count: number };
  crossing?: {
    since: number;
    leaderId: number;
    mateId: number;
    launch: Cell;
    waterFrom: Cell;
    food: Provision;
    drinks: number;
    ate: boolean;
    returning: boolean;
    landedAt: number | null;
    damaged: boolean;
    oceanRig?: boolean;
    supplyShore?: Cell;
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
    cargo: Provision | null;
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
  outside?: boolean;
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
  allegiance?: { seat: Cell; since: number };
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
  crop?: CropSource;
  tick: number;
  personId: number;
  code: string;
  kind: string;
  detail: string;
  patchId: number | null;
  campSite?: Cell;
  twinSeed?: SeedLot;
  mealChoice?: MealChoice;
  pot?: CampPot;
  smelt?: Smelt;
  blade?: FieldBlade;
  dryingJob?: {
    workerId: number;
    wage: CampPortion;
    stock: CampPortion;
    batch?: { rack: DryingRack; extra: CampPortion };
    apprenticeId: number | null;
    lesson: SkillLesson | null;
  };
};
// An undirected step between neighboring plots, which may cross the date line.
// Until `sharedAt`, too few people have walked it to leave a visible path.
export type Footpath = {
  from: Cell;
  to: Cell;
  trips: number;
  lastWalkAt: number;
  firstWalkerId: number;
  sharedAt?: number | null;
  pavedAt?: number | null;
  builderId?: number | null;
  helperId?: number | null;
};
export type World = {
  rules: string;
  coastalFounders?: number;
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
    orchard?: { growerId: number; seedPatchId: number; sownAt: number; ripeAt: number };
  }[];
  people: Person[];
  rememberedSites?: Cell[][];
  camps?: Camp[];
  footpaths?: Footpath[];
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
  secondsPerDay: number | null;
  hoursPerSecond: number | null;
  saveName: string | null;
  failure: string | null;
  storageWarning?: string | null;
};

export function dwellingName(bed: ShelterPlot) {
  const work = bed.dwelling;
  if (!work) return;
  // A planned home reports its own missing roof. A brace alone is still a frame.
  if (!bed.covered) return work.mud && !bed.plan ? "Roofless walls" : undefined;
  if (work.door) return "Enclosed house";
  if (work.brace) return "Timber shack";
  if (work.mud) return "Mud hut";
}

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
  if (camp.well && camp.uses === 0) return "camps";
  if (tick - camp.lastUsed >= camp.decayHours) return "ruins";
  return inhabited ? "inhabited" : "camps";
}

// A water hole that caves in leaves a record of a place nobody settled.
export const vanished = (camp: Camp) => camp.uses === 0 && !camp.well;

const wells: Record<WellStage, { name: string; condition: string }> = {
  hole: { name: "Water hole", condition: "Shallow, muddy water" },
  lined: { name: "Stone well", condition: "Fresh water" },
  maintained: { name: "Maintained well", condition: "Fresh water · Kept in repair" },
  silted: { name: "Silted well", condition: "No water until someone clears the silt" },
};

// Older worlds don't record how a well is faring.
export const wellState = ({ stage }: NonNullable<Camp["well"]>) =>
  stage ? wells[stage] : undefined;

export function campLabel(camp: Camp, tick: number) {
  const state = camp.well && wellState(camp.well);
  if (camp.well && camp.uses === 0) return state?.name ?? "Standalone well";
  const well = state?.name.toLowerCase() ?? "well";
  if (camp.debris) return camp.well ? `Fallen frame with ${well}` : "Fallen frame";
  const bed =
    campStatus(camp, tick, false) === "ruins"
      ? "Stone ring"
      : camp.shelter?.covered
        ? "Shared roof"
        : "Uncovered camp";
  return camp.well ? `${bed} with ${well}` : bed;
}

export function orchardAt(world: World, site: Cell) {
  return world.patches.find((p) => p.orchard && p.site.x === site.x && p.site.y === site.y);
}

export function campConnections(world: World, camp: Camp) {
  const camps = world.camps ?? [];
  const from = camp.origin?.from;
  const source = from && camps.find((c) => c.site.x === from.x && c.site.y === from.y);
  const branches = camps.filter(
    (c) =>
      (c.origin?.from.x === camp.site.x && c.origin.from.y === camp.site.y) ||
      (c.lastClearance?.party?.from.x === camp.site.x &&
        c.lastClearance.party.from.y === camp.site.y),
  );
  return { source, branches };
}

// Build once for the directory. Residents precede the children in their care.
export function householdIndex(world: World) {
  const sites = new Map<string, Person[]>();
  const homes = new Map<number, Person[]>();
  for (const p of world.people) {
    if (!p.base || !alive(p)) continue;
    const { x, y } = p.base.site;
    const key = `${x},${y}`;
    const members = sites.get(key) ?? [];
    members.push(p);
    sites.set(key, members);
    homes.set(p.id, members);
  }
  for (const p of world.people) {
    const carer = p.caregiver?.personId ?? p.parentId;
    if (carer === undefined || !alive(p) || !dependent(world, p)) continue;
    const family = homes.get(carer);
    if (family && homes.get(p.id) !== family) family.push(p);
  }
  return ({ x, y }: Cell) => sites.get(`${x},${y}`) ?? [];
}

export function households(world: World, site: Cell) {
  return householdIndex(world)(site);
}

export function element(id: string) {
  const item = document.getElementById(id);
  if (!item) throw new Error(`Missing element: ${id}`);
  return item;
}
