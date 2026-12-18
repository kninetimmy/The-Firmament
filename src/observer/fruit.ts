import type { Person, World } from "./model";

type Stock = { portions: number; tick?: number; isBlackberry?: boolean; regrowHours?: number };

// Checking an empty patch is a different decision from pursuing remembered fruit.
export function foodWalkTarget(goal: Person["goal"]) {
  return goal.code === "SeekFood" ? (goal.patchId ?? undefined) : undefined;
}

// A missing sighting hides the patch, even if someone else has discovered it.
export function fruitStock(world: World, observer?: Person) {
  const stock = new Map<number, Stock>();
  if (observer) {
    for (const sight of observer.memory) stock.set(sight.patchId, sight);
  } else {
    for (const patch of world.patches) stock.set(patch.id, patch);
  }
  return stock;
}

export function fruitLabel(name: string, stock: Stock, hour: number) {
  const count = stock.portions || "empty";
  const when = stock.tick === undefined ? `H${hour}` : `last seen H${stock.tick}`;
  const growth = stock.isBlackberry && stock.regrowHours ? " · Regrows in summer" : "";
  return `${name} · ${count} · ${when}${growth}`;
}
