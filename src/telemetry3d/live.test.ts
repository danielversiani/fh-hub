import { describe, expect, it } from 'vitest';
import { gapAt, lapEnd, lapMetaSchema, toLap, type LapMeta } from './lap';
import { ghostCandidates, ghostFile, makeLiveLap, samePath } from './live';

const CHANNELS = ['d', 't', 'x', 'y', 'z', 'speed'];

/** A lap around a circle of 300 m, one row every 2 units (1 unit = 1 m here), at `pace` m/s. */
function rows(pace: number, count: number, radius = 300): number[][] {
  return Array.from({ length: count }, (_, i) => {
    const d = i * 2;
    const a = d / radius;
    return [d, d / pace, Math.cos(a) * radius, 5, Math.sin(a) * radius, pace * 3.6];
  });
}

function recorded(pace: number, count: number, radius = 300) {
  return toLap({
    Version: 2,
    RecordedAt: '2026-12-20T10:00:00Z',
    CarOrdinal: 247,
    CarClass: 4,
    PerformanceIndex: 800,
    Drivetrain: 1,
    IsLap: true,
    LapNumber: 1,
    Time: ((count - 1) * 2) / pace,
    Distance: (count - 1) * 2,
    IsBest: true,
    Channels: CHANNELS,
    Samples: rows(pace, count, radius),
  });
}

function meta(file: string, extra: Partial<LapMeta> = {}): LapMeta {
  return lapMetaSchema.parse({
    file,
    recordedAt: '2026-12-20T10:00:00Z',
    carOrdinal: 247,
    carClass: 4,
    isLap: true,
    time: 60,
    distance: 1880,
    startX: 300,
    startZ: 0,
    ...extra,
  });
}

describe('the live lap', () => {
  it('grows by the rows the app sends, past its first room', () => {
    const lap = makeLiveLap(7, CHANNELS, { ordinal: 247, carClass: 4, lapNumber: 1 });
    expect(lap.length).toBe(0);
    lap.push(rows(30, 600).slice(0, 10));
    expect(lap.length).toBe(10);
    lap.push(rows(30, 1500).slice(10));
    expect(lap.length).toBe(1500);
    expect(lap.col('d')[1499]).toBe(2998);
    expect(lap.col('speed')[3]).toBeCloseTo(108, 3);
    // A channel it does not have reads as zeros.
    expect(lap.col('rpm')).toHaveLength(1500);
    expect(lap.raw.Time).toBeCloseTo(2998 / 30, 3);
    expect(lap.raw.IsLap).toBe(true);
  });

  it('leaves out a row of another width', () => {
    const lap = makeLiveLap(1, CHANNELS, { ordinal: 1, carClass: 0, lapNumber: 0 });
    lap.push([
      [0, 0, 0, 0, 0, 0],
      [1, 2, 3],
    ]);
    expect(lap.length).toBe(1);
  });

  it('compares with its ghost at the same distance, not the same share of the lap', () => {
    const ghost = recorded(30, 941);
    const lap = makeLiveLap(1, CHANNELS, { ordinal: 247, carClass: 4, lapNumber: 1 });
    // A third of the lap, 10% slower.
    lap.push(rows(27, 300));
    lap.end = lapEnd(ghost);
    const d = lap.col('d')[299]!;
    expect(gapAt(lap, ghost, d)).toBeCloseTo(d / 27 - d / 30, 2);
  });
});

describe('the ghost of the live lap', () => {
  it('is the lap file of the overlays ghost when there is one', () => {
    const metas = [meta('a', { time: 61.234 }), meta('b', { time: 60.5 })];
    expect(ghostFile(metas, { car: 247, cls: 4, isLap: true, time: 61.2341 })).toBe('a');
    expect(ghostFile(metas, { car: 247, cls: 3, isLap: true, time: 61.234 })).toBe('');
    expect(ghostFile(metas, null)).toBe('');
  });

  it('else the fastest of this track: this car, then this class, then any', () => {
    const metas = [
      meta('other-class', { carClass: 5, time: 50 }),
      meta('same-class', { carOrdinal: 900, time: 55 }),
      meta('mine-slow', { time: 62 }),
      meta('mine', { time: 59 }),
      meta('far', { startX: 900, time: 40 }),
      meta('sprint', { isLap: false, time: 45 }),
    ];
    const car = { ordinal: 247, carClass: 4, lapNumber: 2 };
    expect(ghostCandidates(metas, { x: 310, z: 20 }, car).map((m) => m.file)).toEqual([
      'mine',
      'mine-slow',
      'same-class',
      'other-class',
    ]);
    // The first lap (0) may be a sprint's: the kind is not known yet (the path tells them apart later).
    expect(ghostCandidates(metas, { x: 310, z: 20 }, { ...car, lapNumber: 0 })[0]!.file).toBe(
      'sprint',
    );
    expect(
      ghostCandidates(metas, { x: 310, z: 20 }, car, new Set(['mine', 'mine-slow']))[0]!.file,
    ).toBe('same-class');
  });

  it('is checked against the path driven so far', () => {
    const lap = makeLiveLap(1, CHANNELS, { ordinal: 247, carClass: 4, lapNumber: 1 });
    lap.push(rows(30, 100));
    expect(samePath(lap, recorded(30, 941))).toBeUndefined();
    lap.push(rows(30, 400).slice(100));
    expect(samePath(lap, recorded(32, 941))).toBe(true);
    // Another circuit from the same start: a wider circle.
    expect(samePath(lap, recorded(30, 941, 500))).toBe(false);
  });
});
