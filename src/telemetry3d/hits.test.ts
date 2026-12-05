import { describe, expect, it } from 'vitest';
import { findHits } from './hits';
import { toLap } from './lap';

/** A lap at 60 rows a second, its speed given row by row; accelerations when `acc` is given. */
function drive(speeds: number[], acc?: (i: number) => [number, number]) {
  const channels = ['d', 't', 'x', 'y', 'z', 'speed', ...(acc ? ['accLat', 'accLong'] : [])];
  return toLap({
    Version: acc ? 2 : 1,
    RecordedAt: '2026-12-04T10:00:00Z',
    CarOrdinal: 1,
    CarClass: 3,
    PerformanceIndex: 700,
    Drivetrain: 2,
    IsLap: true,
    LapNumber: 1,
    Time: speeds.length / 60,
    Distance: 5950,
    IsBest: false,
    Channels: channels,
    Samples: speeds.map((s, i) => [i * 2, i / 60, i, 0, 0, s, ...(acc ? acc(i) : [])]),
  });
}

/** Steady at `from`, then a ramp down of `g` for `rows` rows, then steady again. */
function ramp(from: number, g: number, rows: number): number[] {
  const step = (g * 9.81 * 3.6) / 60;
  const out: number[] = Array.from({ length: 60 }, () => from);
  let v = from;
  for (let k = 0; k < rows; k++) out.push((v = Math.max(0, v - step)));
  for (let k = 0; k < 60; k++) out.push(v);
  return out;
}

describe('wall hits', () => {
  it('leaves hard braking alone (Forza stays under about 3 g)', () => {
    expect(findHits(drive(ramp(250, 3, 120)))).toEqual([]);
  });

  it('finds a hit, when it was and the speed it cost', () => {
    // 245 → 206 km/h in one packet, as in one of the owner's laps of 2026-11-27.
    const speeds = [
      ...Array.from({ length: 60 }, () => 245),
      206,
      ...Array.from({ length: 60 }, () => 206),
    ];
    const [hit, more] = findHits(drive(speeds));
    expect(more).toBeUndefined();
    expect(hit?.i).toBe(60);
    expect(hit?.t).toBeCloseTo(1, 2);
    expect(hit?.lost).toBe(39);
  });

  it('counts a hit spread over a few packets once', () => {
    expect(findHits(drive(ramp(200, 9, 10)))).toHaveLength(1);
  });

  it('leaves out a jolt that costs almost no speed, like a kerb', () => {
    const speeds = [
      ...Array.from({ length: 60 }, () => 150),
      147,
      ...Array.from({ length: 60 }, () => 147),
    ];
    expect(findHits(drive(speeds))).toEqual([]);
  });

  it('finds a scrape by its sideways jolt in laps that have the accelerations', () => {
    const speeds = [
      ...Array.from({ length: 60 }, () => 150),
      146,
      ...Array.from({ length: 60 }, () => 146),
    ];
    const hits = findHits(drive(speeds, (i) => (i === 60 ? [6, 0.5] : [1, 0])));
    expect(hits).toHaveLength(1);
    expect(hits[0]?.lost).toBe(4);
  });
});
