import { z } from 'zod';

/**
 * A lap recorded by the Windows app (ADR-0025, app/src/ForzaPaddock.Core/Telemetry/RecordedLap.cs).
 * `Channels` names the columns of `Samples`, one row every 2 units of the game's DistanceTraveled
 * (`d`: about 5,950 per lap on any circuit, not metres; `Metres` is the length driven).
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
  /** Missing in laps recorded before 2026-11-27. */
  Metres: z.number().optional(),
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
  /** Length driven in metres; 0 for laps recorded before 2026-11-27. */
  metres: z.number().default(0),
  /** The player's star. */
  favorite: z.boolean().default(false),
  /** The car's name, when the app knows it. */
  carName: z.string().default(''),
  /** Collaborators' app: how the lap was sent, "sending" meanwhile, empty otherwise. */
  sent: z.enum(['', 'sending', 'lap', 'benchmark']).default(''),
  /** The game's route with this lap's shape (the app's RouteMatcher); empty when not known. */
  route: z.string().default(''),
  /** No route of the game has this shape: an EventLab route. */
  custom: z.boolean().default(false),
  /** The player's own name for the track. */
  trackName: z.string().default(''),
  /** Another player's lap, imported (2026-12-04): no star, "send" or "export". */
  imported: z.boolean().default(false),
  /** The name its driver put on an imported lap. */
  by: z.string().default(''),
  /** The track's condition (ADR-0042), empty when the lap does not say: "Summer", "Clear" and "Dry", "Wet" or "Snow". */
  season: z.string().default(''),
  weather: z.string().default(''),
  surface: z.string().default(''),
  /** The tune's name, and whether it is only the likeliest one. */
  tune: z.string().default(''),
  tuneGuess: z.boolean().default(false),
});

export type LapMeta = z.infer<typeof lapMetaSchema>;

/** The channels every lap has (the first version of the file). */
const REQUIRED = ['d', 't', 'x', 'y', 'z'] as const;

export interface Lap {
  raw: RecordedLap;
  readonly length: number;
  /** A column by channel name; zeros for a channel this lap does not have. */
  col(name: string): Float32Array;
  /**
   * Only for the lap being driven (LABS live, live.ts): rows are still being added, and `end` is the length the
   * whole lap will have (its ghost's), so a point of it is matched to another lap at the same distance.
   */
  live?: boolean;
  end?: number;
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
  return interpolate(lap, 'd', name, d);
}

/** Linear value of a column at a time into the lap, in seconds (clamped to the lap). */
export function valueAtTime(lap: Lap, name: string, t: number): number {
  return interpolate(lap, 't', name, t);
}

/** `name` where the column `key` (rising along the lap: `d` or `t`) is `at`. */
function interpolate(lap: Lap, key: 'd' | 't', name: string, at: number): number {
  const ks = lap.col(key);
  const v = lap.col(name);
  if (at <= ks[0]!) return v[0]!;
  const last = lap.length - 1;
  if (at >= ks[last]!) return v[last]!;
  let lo = 0;
  let hi = last;
  while (hi - lo > 1) {
    const mid = (lo + hi) >> 1;
    if (ks[mid]! <= at) lo = mid;
    else hi = mid;
  }
  const span = ks[hi]! - ks[lo]!;
  const f = span > 0 ? (at - ks[lo]!) / span : 0;
  return v[lo]! + (v[hi]! - v[lo]!) * f;
}

/**
 * Last distance of a lap (the game's count, `d`). A lap still being driven has no last distance
 * yet: it borrows its ghost's (`end`), so the share of the lap is the same distance in both.
 */
export function lapEnd(lap: Lap): number {
  const last = lap.col('d')[lap.length - 1] ?? 0;
  return Math.max(lap.end ?? 0, last) || 1;
}

/** Duration of a lap in seconds, from its own clock. */
export function lapDuration(lap: Lap): number {
  return Math.max(lap.col('t')[lap.length - 1] ?? 0, 0.001);
}

/** Where a car was at a time into its lap: the point (game coordinates), its distance and heading. */
export interface Spot {
  x: number;
  y: number;
  z: number;
  d: number;
  /** Direction of travel on the map, radians from game +x towards game +z. */
  heading: number;
}

export function spotAtTime(lap: Lap, t: number): Spot {
  const d = valueAtTime(lap, 'd', t);
  return spotAtDistance(lap, d);
}

export function spotAtDistance(lap: Lap, d: number): Spot {
  const ahead = Math.min(lapEnd(lap), d + 6);
  const behind = Math.max(0, ahead - 12);
  const dx = valueAt(lap, 'x', ahead) - valueAt(lap, 'x', behind);
  const dz = valueAt(lap, 'z', ahead) - valueAt(lap, 'z', behind);
  return {
    x: valueAt(lap, 'x', d),
    y: valueAt(lap, 'y', d),
    z: valueAt(lap, 'z', d),
    d,
    heading: Math.atan2(dz, dx),
  };
}

/**
 * Gap at a point of lap A: A's time there minus B's time at the same share of its lap (positive:
 * A slower). The share, because the game's distance count differs a little between two laps.
 */
export function gapAt(a: Lap, b: Lap, dA: number): number {
  return valueAt(a, 't', dA) - valueAt(b, 't', (dA / lapEnd(a)) * lapEnd(b));
}

/**
 * Same kind and start (within 50 m), and a length within 3%: the same track, with any car. The
 * length is the game's own count (about 5,950 for a lap of any circuit), so the start is what
 * tells tracks apart.
 */
export function sameTrack(a: LapMeta, b: LapMeta): boolean {
  return (
    a.isLap === b.isLap &&
    Math.hypot(a.startX - b.startX, a.startZ - b.startZ) <= 50 &&
    Math.abs(a.distance - b.distance) <= Math.max(a.distance, b.distance) * 0.03
  );
}

/** The same track with the same car and class. */
export function sameRoute(a: LapMeta, b: LapMeta): boolean {
  return a.carOrdinal === b.carOrdinal && a.carClass === b.carClass && sameTrack(a, b);
}

/**
 * The lap to show when `gone` left the list (deleted): the newest left on its track, or else the
 * newest of all.
 */
export function nextAfter(gone: LapMeta | undefined, left: readonly LapMeta[]): string {
  const next = (gone && left.find((m) => sameTrack(m, gone))) ?? left[0];
  return next?.file ?? '';
}

export interface Track {
  /** Circuits and point-to-point tracks are numbered apart, in the order first driven. */
  number: number;
  isLap: boolean;
  /** The longest length in metres among its laps; 0 when none has it. */
  metres: number;
  /** Newest first. */
  laps: LapMeta[];
}

/** The laps by track, the track driven most recently first. */
export function groupTracks(metas: readonly LapMeta[]): Track[] {
  const oldestFirst = [...metas].sort((x, y) => x.recordedAt.localeCompare(y.recordedAt));
  const tracks: Track[] = [];
  const counted = { lap: 0, run: 0 };
  for (const m of oldestFirst) {
    let track = tracks.find((t) => sameTrack(t.laps[0]!, m));
    if (!track) {
      track = { number: ++counted[m.isLap ? 'lap' : 'run'], isLap: m.isLap, metres: 0, laps: [] };
      tracks.push(track);
    }
    track.laps.push(m);
    track.metres = Math.max(track.metres, m.metres);
  }
  for (const t of tracks) t.laps.reverse();
  return tracks.sort((x, y) => y.laps[0]!.recordedAt.localeCompare(x.laps[0]!.recordedAt));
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
