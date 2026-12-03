import { describe, expect, it } from 'vitest';
import {
  gapAt,
  groupTracks,
  lapDuration,
  lapMetaSchema,
  nextAfter,
  sameRoute,
  sameTrack,
  spotAtTime,
  toLap,
  type LapMeta,
} from './lap';

function meta(
  file: string,
  at: string,
  start: [number, number],
  extra: Partial<LapMeta> = {},
): LapMeta {
  return lapMetaSchema.parse({
    file,
    recordedAt: at,
    carOrdinal: 1173,
    carClass: 3,
    isLap: true,
    time: 31.5,
    distance: 5950,
    startX: start[0],
    startZ: start[1],
    ...extra,
  });
}

describe('laps by track', () => {
  // Starts as in the owner's laps of 2026-11-27: every lap counts about 5,950 in the game.
  const short1 = meta('a', '2026-11-27T14:49:15Z', [-1844, 1572], { metres: 1082 });
  const short2 = meta('b', '2026-11-27T14:51:53Z', [-1845, 1572], { carOrdinal: 3978 });
  const long1 = meta('c', '2026-11-27T14:38:56Z', [2441, -3060], { time: 140.9, metres: 7166 });

  it('tells tracks apart by where they start, not by the game length', () => {
    expect(sameTrack(short1, short2)).toBe(true);
    expect(sameRoute(short1, short2)).toBe(false);
    expect(sameTrack(short1, long1)).toBe(false);
  });

  it('groups laps by track, the latest driven first, numbered in the order first driven', () => {
    const tracks = groupTracks([short1, long1, short2]);
    expect(tracks.map((t) => t.number)).toEqual([2, 1]);
    expect(tracks[0]!.laps.map((m) => m.file)).toEqual(['b', 'a']);
    expect(tracks[0]!.metres).toBe(1082);
    expect(tracks[1]!.metres).toBe(7166);
  });

  it('reads laps from before the length in metres', () => {
    expect(meta('d', '2026-11-27T14:00:00Z', [0, 0]).metres).toBe(0);
  });

  it('reads the marks of a lap, and lists without them (older apps)', () => {
    expect(short1).toMatchObject({ favorite: false, carName: '', sent: '' });
    const marked = meta('e', '2026-11-30T17:36:45Z', [0, 0], { favorite: true, sent: 'benchmark' });
    expect(marked).toMatchObject({ favorite: true, sent: 'benchmark' });
    expect(() => meta('f', '2026-11-30T17:36:45Z', [0, 0], { sent: 'x' as never })).toThrow();
  });

  it('after a lap is deleted, stays on its track when there are laps left there', () => {
    expect(nextAfter(short1, [long1, short2])).toBe('b');
    expect(nextAfter(short1, [long1])).toBe('c');
    expect(nextAfter(undefined, [long1, short2])).toBe('c');
    expect(nextAfter(short1, [])).toBe('');
  });
});

describe('cars at a time', () => {
  const lap = toLap({
    Version: 1,
    RecordedAt: '2026-11-28T10:00:00Z',
    CarOrdinal: 1,
    CarClass: 3,
    PerformanceIndex: 700,
    Drivetrain: 2,
    IsLap: true,
    LapNumber: 1,
    Time: 10,
    Distance: 100,
    IsBest: false,
    Channels: ['d', 't', 'x', 'y', 'z'],
    Samples: [
      [0, 0, 0, 0, 0],
      [50, 4, 50, 0, 0],
      [100, 10, 50, 0, 50],
    ],
  });

  it('finds where the car was at a moment, and which way it went', () => {
    const spot = spotAtTime(lap, 2);
    expect(spot.d).toBeCloseTo(25);
    expect(spot.x).toBeCloseTo(25);
    expect(spot.heading).toBeCloseTo(0);
    expect(spotAtTime(lap, 99).d).toBe(100);
  });

  it('gives the gap at a point of lap A against lap B', () => {
    const slower = toLap({
      ...lap.raw,
      Samples: lap.raw.Samples.map((r) => [r[0]!, r[1]! * 1.5, r[2]!, r[3]!, r[4]!]),
    });
    expect(gapAt(slower, lap, 50)).toBeCloseTo(2);
    expect(gapAt(lap, slower, 100)).toBeCloseTo(-5);
    expect(lapDuration(slower)).toBeCloseTo(15);
  });
});
