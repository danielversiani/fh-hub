import { z } from 'zod';

/**
 * A lap recorded by the Windows app (ADR-0025, app/src/ForzaPaddock.Core/Telemetry/RecordedLap.cs).
 * `Channels` names the columns of `Samples`, one row every ~2 m of the lap.
 */
export const recordedLapSchema = z.object({
  Version: z.number().int(),
  RecordedAt: z.string(),
  CarOrdinal: z.number().int(),
  CarClass: z.number().int(),
  PerformanceIndex: z.number().int(),
  Drivetrain: z.number().int(),
  IsLap: z.boolean(),
  LapNumber: z.number().int(),
  Time: z.number(),
  Distance: z.number(),
  IsBest: z.boolean(),
  Channels: z.array(z.string()).min(5),
  Samples: z.array(z.array(z.number())).min(2),
});

export type RecordedLap = z.infer<typeof recordedLapSchema>;

/** What the app tells the viewer about each lap file, without loading it. */
export const lapMetaSchema = z.object({
  file: z.string(),
  recordedAt: z.string(),
  carOrdinal: z.number().int(),
  carClass: z.number().int(),
  isLap: z.boolean(),
  time: z.number(),
  distance: z.number(),
  startX: z.number(),
  startZ: z.number(),
});

export type LapMeta = z.infer<typeof lapMetaSchema>;

/** The channels every lap has (the first version of the file). */
const REQUIRED = ['d', 't', 'x', 'y', 'z'] as const;

export interface Lap {
  raw: RecordedLap;
  length: number;
  /** A column by channel name; zeros for a channel this lap does not have. */
  col(name: string): Float32Array;
}

export function toLap(input: unknown): Lap {
  const raw = recordedLapSchema.parse(input);
  for (const name of REQUIRED) {
    if (!raw.Channels.includes(name)) throw new Error(`lap without channel ${name}`);
  }
  const width = raw.Channels.length;
  const rows = raw.Samples.filter((r) => r.length === width);
  const cache = new Map<string, Float32Array>();
  return {
    raw,
    length: rows.length,
    col(name) {
      let c = cache.get(name);
      if (!c) {
        const index = raw.Channels.indexOf(name);
        c = new Float32Array(rows.length);
        if (index >= 0) rows.forEach((r, i) => (c![i] = r[index] ?? 0));
        cache.set(name, c);
      }
      return c;
    },
  };
}

/** Linear value of a column at a distance into the lap (clamped to the lap). */
export function valueAt(lap: Lap, name: string, d: number): number {
  const ds = lap.col('d');
  const v = lap.col(name);
  if (d <= ds[0]!) return v[0]!;
  const last = lap.length - 1;
  if (d >= ds[last]!) return v[last]!;
  let lo = 0;
  let hi = last;
  while (hi - lo > 1) {
    const mid = (lo + hi) >> 1;
    if (ds[mid]! <= d) lo = mid;
    else hi = mid;
  }
  const span = ds[hi]! - ds[lo]!;
  const f = span > 0 ? (d - ds[lo]!) / span : 0;
  return v[lo]! + (v[hi]! - v[lo]!) * f;
}

/** Same car, class, kind and start (within 50 m), and a length within 3%: the same route. */
export function sameRoute(a: LapMeta, b: LapMeta): boolean {
  return (
    a.carOrdinal === b.carOrdinal &&
    a.carClass === b.carClass &&
    a.isLap === b.isLap &&
    Math.hypot(a.startX - b.startX, a.startZ - b.startZ) <= 50 &&
    Math.abs(a.distance - b.distance) <= Math.max(a.distance, b.distance) * 0.03
  );
}

/** Class letter in the game's PI order (FH6: 0..6 = D C B A S1 S2 R). */
export function className(carClass: number): string {
  return ['D', 'C', 'B', 'A', 'S1', 'S2', 'R', 'X'][carClass] ?? '?';
}

export function formatTime(seconds: number): string {
  const s = Math.max(0, seconds);
  const m = Math.floor(s / 60);
  return `${m}:${(s - m * 60).toFixed(3).padStart(6, '0')}`;
}
