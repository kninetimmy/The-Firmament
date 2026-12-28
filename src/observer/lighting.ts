import type { Frame } from "./model";

export function ambientBeat(now: number, paused: boolean, reduced: boolean) {
  return paused || reduced ? 0 : 1 + Math.floor(now / 125);
}

// The first hour of each simulation day is dawn. Keep fast playback in steady
// daylight: cycling between light and dark once a second makes the map flash.
export function skyAt(
  hour: number,
  clock: Pick<Frame, "paused" | "secondsPerDay">,
  reduced: boolean,
) {
  if (!clock.paused && (reduced || (clock.secondsPerDay ?? 0) <= 1)) {
    return { dusk: 0, night: 0 };
  }
  const sun = Math.sin((hour * Math.PI) / 12);
  return {
    dusk: Math.max(0, 1 - Math.abs(sun) * 1.8),
    night: Math.max(0, Math.min(1, 0.16 - sun)),
  };
}

export function fireStage(hoursLeft: number) {
  return hoursLeft <= 0 ? "ash" : hoursLeft <= 2 ? "embers" : "flame";
}
