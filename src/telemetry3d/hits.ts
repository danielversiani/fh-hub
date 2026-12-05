import type { Lap } from './lap';

/**
 * Wall hits and crashes in a lap (the owner, 2026-12-04: "Quero que o mapa mostre também onde/quando
 * houve colisão com muro"). The Data Out has no collision field, so they are read from the speed: braking
 * in Forza stays under about 3 g, and a hit takes speed away much faster, brake or not.
 *
 * Measured on the owner's 444 laps of 2026-11-27 to 2026-12-03: braking reached 2.5 to 3 g; hits lost 14
 * to 58 km/h at 6 to 26 g. Laps recorded since 2026-12-03 also have the sideways and lengthways
 * acceleration, so a hard scrape that costs little speed shows too (not yet seen in a recorded lap).
 */
export interface Hit {
  /** The row where it happened. */
  i: number;
  /** Seconds into the lap. */
  t: number;
  /** Speed lost, km/h. */
  lost: number;
}

/** Speed lost between two rows faster than this (g) is a hit. */
export const HIT_STEP_G = 6;
/** The same over a tenth of a second, for a hit spread over a few packets. */
export const HIT_WINDOW_G = 5;
/** A hit costs at least this much speed (km/h); kerbs and bumps cost less. */
export const HIT_MIN_LOSS = 8;
/** Laps with accelerations: a jolt this big (g) sideways or lengthways is a hit… */
export const HIT_JOLT_G = 5;
/** …if it also costs this much speed (km/h). */
export const HIT_JOLT_LOSS = 3;
/** Rows closer than this (s) to the last one of a hit belong to the same hit. */
const SAME_HIT = 1;
const G = 9.81;

export function findHits(lap: Lap): Hit[] {
  const t = lap.col('t');
  const v = lap.col('speed');
  const jolts = lap.raw.Channels.includes('accLat');
  const lat = lap.col('accLat');
  const lon = lap.col('accLong');
  const hits: Hit[] = [];
  // The rows of one hit: where the speed went fastest (the hit's place), the speed before and the lowest.
  let open:
    { i: number; worst: number; from: number; low: number; last: number; jolt: number } | undefined;
  const close = () => {
    if (!open) return;
    const lost = open.from - open.low;
    if (lost >= HIT_MIN_LOSS || (open.jolt >= HIT_JOLT_G && lost >= HIT_JOLT_LOSS))
      hits.push({ i: open.i, t: t[open.i]!, lost: Math.round(lost) });
    open = undefined;
  };
  for (let i = 1; i < lap.length; i++) {
    const dt = t[i]! - t[i - 1]!;
    if (dt < 0.01) continue;
    const step = (v[i - 1]! - v[i]!) / 3.6 / dt / G;
    let j = i;
    while (j < lap.length - 1 && t[j]! - t[i - 1]! < 0.1) j++;
    const span = t[j]! - t[i - 1]!;
    const window = span >= 0.08 ? (v[i - 1]! - v[j]!) / 3.6 / span / G : 0;
    const jolt = jolts ? Math.hypot(lat[i]!, lon[i]!) : 0;
    if (step < HIT_STEP_G && window < HIT_WINDOW_G && jolt < HIT_JOLT_G) continue;
    const low = Math.min(v[i]!, v[j]!);
    // A jolt alone counts like a step of the same size, so a scrape has its place too.
    const worst = Math.max(step, jolt);
    if (open && t[i]! - open.last < SAME_HIT) {
      open.last = t[i]!;
      open.low = Math.min(open.low, low);
      open.jolt = Math.max(open.jolt, jolt);
      if (worst > open.worst) {
        open.worst = worst;
        open.i = i;
      }
      continue;
    }
    close();
    open = { i, worst, from: v[i - 1]!, low, last: t[i]!, jolt };
  }
  close();
  return hits;
}
