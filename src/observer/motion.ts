import { tile } from "./art";
import { atSea } from "./boat";
import { circumference, longitude } from "./frontier";
import type { Cell, Frame, Person } from "./model";

// A late live update can cover several hours. Blend only a short interval
// between observed positions; never carry a journey into another age or replay.
export function motionDuration(before: Frame, after: Frame, elapsed: number) {
  const hours = after.world.tick - before.world.tick;
  if (
    before.paused ||
    after.paused ||
    before.tickMs !== after.tickMs ||
    before.world.newAges?.length !== after.world.newAges?.length ||
    hours < 1 ||
    hours > 12 ||
    elapsed > 4000
  )
    return 0;
  if (hours === 1 && (after.secondsPerDay ?? 0) > 1) return after.tickMs * 0.8;
  return Math.max(80, Math.min(800, elapsed * 0.8));
}

export function motionOrigin(
  prior: Person | undefined,
  next: Person,
  from: Cell,
  progress: number,
  wraps: boolean,
): Cell {
  if (
    !prior ||
    (atSea(prior) && !atSea(next)) ||
    (prior.crossing && prior.crossing.since !== next.crossing?.since) ||
    (prior.voyage && prior.voyage.since !== next.voyage?.since) ||
    prior.voyage?.ashore != null ||
    next.voyage?.ashore != null
  )
    return next.at;

  // If the next sample arrives early, start at the current on-screen position.
  const x = from.x + (prior.at.x - from.x) * progress;
  const y = from.y + (prior.at.y - from.y) * progress;
  return { x: wraps ? next.at.x + longitude(x - next.at.x, circumference / tile) : x, y };
}
