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

  // A missing bend must not turn into a shortcut through a roof or across a river.
  const dx = prior.at.x - next.at.x;
  if (
    !next.voyage &&
    !atSea(next) &&
    Math.abs(wraps ? longitude(dx, circumference / tile) : dx) + Math.abs(prior.at.y - next.at.y) >
      1
  )
    return next.at;

  // If the next sample arrives early, start at the current on-screen position.
  const x = from.x + (prior.at.x - from.x) * progress;
  const y = from.y + (prior.at.y - from.y) * progress;
  return { x: wraps ? next.at.x + longitude(x - next.at.x, circumference / tile) : x, y };
}

// A traveller using the margin of an occupied plot stays on the near edge.
// On a northbound leg, round the corner before climbing past the eaves.
export function outsideStep(
  from: Cell,
  to: Cell,
  progress: number,
  leaving: boolean,
  arriving: boolean,
) {
  const dx = to.x - from.x;
  const dy = to.y - from.y;
  const end = arriving ? { x: to.x + 0.36, y: to.y + 0.46 } : to;
  if ((!dx && !dy) || progress >= 1) return end;
  const start = leaving ? { x: from.x + 0.36, y: from.y + 0.46 } : from;
  const bend = !dx && ((dy > 0 && arriving) || (dy < 0 && leaving));
  const points = bend
    ? [start, { x: from.x + 0.49, y: start.y }, { x: to.x + 0.49, y: end.y }, end]
    : [start, { x: (start.x + end.x) / 2, y: Math.max(start.y, end.y) }, end];
  const scaled = progress * (points.length - 1);
  const i = Math.min(Math.floor(scaled), points.length - 2);
  const a = points[i];
  const b = points[i + 1];
  return { x: a.x + (b.x - a.x) * (scaled - i), y: a.y + (b.y - a.y) * (scaled - i) };
}
