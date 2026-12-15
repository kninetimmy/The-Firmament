export type Cell = { x: number; y: number };
export type Camp = {
  site: Cell;
  builderId: number;
  founded: number;
  lastUsed: number;
  uses: number;
  decayHours: number;
};
export type Person = {
  id: number;
  name: string;
  home: Cell;
  at: Cell;
  hunger: number;
  thirst: number;
  fatigue: number;
  detour: number;
  goal: { action: string; reason: string; since: number; patchId: number | null };
  memory: { patchId: number; portions: number; tick: number }[];
  lead?: { personId: number; tick: number; from: Cell; to: Cell };
  parentId?: number;
  sites?: { site: Cell; tick: number; ruins: boolean }[];
};
export type World = {
  rules: string;
  season?: "Spring" | "Summer" | "Autumn" | "Winter";
  seed: number;
  tick: number;
  terrain: string[];
  patches: { id: number; name: string; site: Cell; portions: number; regrowHours: number }[];
  people: Person[];
  camps?: Camp[];
  events: { tick: number; personId: number; kind: string; detail: string }[];
};
export type Frame = {
  world: World;
  paused: boolean;
  tickMs: number;
  secondsPerDay: number;
  saveName: string | null;
  failure: string | null;
};

export function element(id: string) {
  const item = document.getElementById(id);
  if (!item) throw new Error(`Missing element: ${id}`);
  return item;
}
