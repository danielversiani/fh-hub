import { valueAt, type Lap, type LapMeta, type RecordedLap } from './lap';

/**
 * LABS live (the owner, 2026-12-20: "Pra quem vai usar duas telas, seria interessante na parte \"Labs\" ser possível
 * ver a volta 3d com telemetria em tempo real. A setinha andando e o gráfico se montando ao vivo"): the lap being
 * driven, as a lap that grows. The app sends its rows a few times a second (the same columns and spacing as a
 * recorded lap: app/src/ForzaPaddock.Core/Telemetry/LapTracker.Live.cs), and the page draws it like a lap file.
 */

export interface LiveLap extends Lap {
  readonly live: true;
  /** The app's number for this lap: another number is another lap. */
  readonly id: number;
  readonly lapNumber: number;
  /** Adds rows (columns in the order of `raw.Channels`); a row of another width is left out. */
  push(rows: readonly (readonly number[])[]): void;
}

export interface LiveCar {
  ordinal: number;
  carClass: number;
  lapNumber: number;
}

export function makeLiveLap(id: number, channels: readonly string[], car: LiveCar): LiveLap {
  const width = channels.length;
  let capacity = 1024;
  let length = 0;
  let columns = channels.map(() => new Float32Array(capacity));
  const views = new Map<string, Float32Array>();
  let viewsAt = -1;
  const empty = new Float32Array(0);
  const raw: RecordedLap = {
    Version: 2,
    RecordedAt: `live-${id}`,
    CarOrdinal: car.ordinal,
    CarClass: car.carClass,
    PerformanceIndex: 0,
    Drivetrain: 0,
    IsLap: car.lapNumber > 0,
    LapNumber: car.lapNumber,
    Time: 0,
    Distance: 0,
    IsBest: false,
    Channels: [...channels],
    Samples: [],
  };
  const lap: LiveLap = {
    live: true,
    id,
    lapNumber: car.lapNumber,
    raw,
    get length() {
      return length;
    },
    col(name) {
      if (viewsAt !== length) {
        views.clear();
        viewsAt = length;
      }
      let view = views.get(name);
      if (!view) {
        const index = channels.indexOf(name);
        // A channel this lap does not have reads as zeros, as in a lap file.
        view = index >= 0 ? columns[index]!.subarray(0, length) : new Float32Array(length);
        views.set(name, view);
      }
      return length > 0 ? view : empty;
    },
    push(rows) {
      const fit = rows.filter((r) => r.length === width);
      if (fit.length === 0) return;
      if (length + fit.length > capacity) {
        while (length + fit.length > capacity) capacity *= 2;
        columns = columns.map((c) => {
          const bigger = new Float32Array(capacity);
          bigger.set(c.subarray(0, length));
          return bigger;
        });
      }
      for (const row of fit) {
        for (let c = 0; c < width; c++) columns[c]![length] = row[c] ?? 0;
        length++;
      }
      raw.Distance = columns[0]![length - 1] ?? 0;
      raw.Time = columns[1]![length - 1] ?? 0;
    },
  };
  return lap;
}

/** The ghost the app's overlays follow now: its car, class, kind and time (no file name: the page finds the file). */
export interface GhostWanted {
  car: number;
  cls: number;
  isLap: boolean;
  time: number;
}

/** A lap file of the list that is this ghost (the list keeps times to the millisecond). */
export function ghostFile(metas: readonly LapMeta[], wanted: GhostWanted | null): string {
  if (!wanted) return '';
  const found = metas.find(
    (m) =>
      m.carOrdinal === wanted.car &&
      m.carClass === wanted.cls &&
      m.isLap === wanted.isLap &&
      Math.abs(m.time - wanted.time) < 0.0025,
  );
  return found?.file ?? '';
}

/** How far (m) a lap file's start may be from where the live lap started, to be one of its track's. */
export const START_NEAR = 60;

/**
 * The recorded laps that may be of the live lap's track: their start near the live lap's (the first lap of a
 * circuit starts on the grid, the others at the line), and of the same kind once that is known (a lap number past
 * 0 is a circuit). Not those the page found on another path (`rejected`). Fastest first: this car and class, then
 * this class, then any.
 */
export function ghostCandidates(
  metas: readonly LapMeta[],
  start: { x: number; z: number },
  car: LiveCar,
  rejected: ReadonlySet<string> = new Set(),
): LapMeta[] {
  const near = metas.filter(
    (m) =>
      !rejected.has(m.file) &&
      Math.hypot(m.startX - start.x, m.startZ - start.z) <= START_NEAR &&
      (car.lapNumber === 0 || m.isLap),
  );
  const rank = (m: LapMeta) =>
    m.carOrdinal === car.ordinal && m.carClass === car.carClass
      ? 0
      : m.carClass === car.carClass
        ? 1
        : 2;
  return near.sort((x, y) => rank(x) - rank(y) || x.time - y.time);
}

/**
 * Whether lap `b` runs where the live lap ran so far: at a dozen distances along it, the two within 40 m. Undefined
 * while the live lap is too short to tell (under 300 units of the game's distance, about a twentieth of a lap).
 */
export function samePath(live: Lap, b: Lap): boolean | undefined {
  const n = live.length;
  if (n < 2) return undefined;
  const ds = live.col('d');
  const first = ds[0] ?? 0;
  const last = ds[n - 1] ?? 0;
  if (last - first < 300) return undefined;
  const checks = 12;
  let near = 0;
  for (let k = 0; k <= checks; k++) {
    const d = first + ((last - first) * k) / checks;
    const dx = valueAt(live, 'x', d) - valueAt(b, 'x', d);
    const dz = valueAt(live, 'z', d) - valueAt(b, 'z', d);
    if (Math.hypot(dx, dz) <= 40) near++;
  }
  return near >= checks * 0.9;
}
