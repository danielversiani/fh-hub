import { describe, expect, it } from 'vitest';
import { channel, layersAt, limitOf } from './channels';
import { toLap } from './lap';

const lap = toLap({
  Version: 1,
  RecordedAt: '2026-11-27T14:34:00Z',
  CarOrdinal: 3921,
  CarClass: 3,
  PerformanceIndex: 700,
  Drivetrain: 2,
  IsLap: true,
  LapNumber: 1,
  Time: 47.361,
  Distance: 5950,
  IsBest: true,
  Channels: ['d', 't', 'x', 'y', 'z', 'speed', 'throttle', 'brake'],
  Samples: [
    [0, 0, 0, 0, 0, 200, 1, 0],
    [2, 0.1, 1, 0, 0, 150, 0.4, 0.6],
  ],
});

describe('pedals', () => {
  it('draws throttle and brake as two curtains, so both at once show', () => {
    const scale = { maxSpeed: 200 };
    const [throttle, brake] = layersAt(channel('pedals'), lap, 1, scale);
    expect(throttle?.h).toBeCloseTo(0.4);
    expect(brake?.h).toBeCloseTo(0.6);
    expect(layersAt(channel('pedals'), lap, 0, scale).map((r) => r.h)).toEqual([1, 0]);
  });

  it('keeps one curtain for the other graphs', () => {
    expect(layersAt(channel('speed'), lap, 0, { maxSpeed: 200 })).toHaveLength(1);
  });
});

describe('readout', () => {
  it('tells each channel in its units', () => {
    expect(channel('pedals').text(lap, 1)).toBe('40% / 60%');
    expect(channel('speed').text(lap, 0)).toBe('200 km/h');
  });
});

describe('slip', () => {
  const sliding = toLap({
    Version: 2,
    RecordedAt: '2026-12-03T14:34:00Z',
    CarOrdinal: 3921,
    CarClass: 3,
    PerformanceIndex: 700,
    Drivetrain: 2,
    IsLap: true,
    LapNumber: 1,
    Time: 47.361,
    Distance: 5950,
    IsBest: true,
    Channels: ['d', 't', 'x', 'y', 'z', 'slipF', 'slipR'],
    Samples: [
      [0, 0, 0, 0, 0, 0.6, 0.7],
      [2, 0.1, 1, 0, 0, 0.9, 1.4],
      [4, 0.2, 2, 0, 0, 1.3, 1.1],
    ],
  });

  it('shows nothing below the chosen limit, so the small slips Forza always has stay out', () => {
    const [still] = layersAt(channel('slip'), sliding, 0, { maxSpeed: 200, limits: { slip: 1 } });
    expect(still?.h).toBe(0);
    const [rear] = layersAt(channel('slip'), sliding, 1, { maxSpeed: 200, limits: { slip: 1 } });
    expect(rear?.h).toBeGreaterThan(0.25);
  });

  it('follows the limit the player sets', () => {
    expect(
      layersAt(channel('slip'), sliding, 1, { maxSpeed: 200, limits: { slip: 1.5 } })[0]?.h,
    ).toBe(0);
    expect(
      layersAt(channel('slip'), sliding, 0, { maxSpeed: 200, limits: { slip: 0.5 } })[0]?.h,
    ).toBeGreaterThan(0);
  });

  it('tells the front from the rear by colour', () => {
    const [rear] = layersAt(channel('slip'), sliding, 1, { maxSpeed: 200 });
    const [front] = layersAt(channel('slip'), sliding, 2, { maxSpeed: 200 });
    expect(rear?.color).not.toEqual(front?.color);
  });
});

describe('limits on balance and tyres (owner, 2026-12-04)', () => {
  const lap2 = toLap({
    Version: 1,
    RecordedAt: '2026-12-04T14:34:00Z',
    CarOrdinal: 3921,
    CarClass: 3,
    PerformanceIndex: 700,
    Drivetrain: 2,
    IsLap: true,
    LapNumber: 1,
    Time: 47.361,
    Distance: 5950,
    IsBest: true,
    Channels: ['d', 't', 'x', 'y', 'z', 'slipF', 'slipR', 'balance'],
    Samples: [
      [0, 0, 0, 0, 0, 0.4, 0.5, 0.1],
      [2, 0.1, 1, 0, 0, 0.9, 1.2, -0.6],
    ],
  });
  const h = (id: Parameters<typeof channel>[0], i: number, limits = {}) =>
    layersAt(channel(id), lap2, i, { maxSpeed: 200, limits })[0]?.h ?? -1;

  it('shows everything until the player moves the limit', () => {
    expect(h('balance', 0)).toBeGreaterThan(0);
    expect(h('tyresF', 0)).toBeGreaterThan(0);
  });

  it('hides what is under the limit and keeps the height of the rest', () => {
    expect(h('balance', 0, { balance: 0.3 })).toBe(0);
    expect(h('balance', 1, { balance: 0.3 })).toBe(h('balance', 1));
    expect(h('tyresF', 0, { tyresF: 0.8 })).toBe(0);
    expect(h('tyresR', 1, { tyresR: 0.8 })).toBe(h('tyresR', 1));
  });

  it('keeps a limit inside its range', () => {
    expect(limitOf({ maxSpeed: 1, limits: { slip: 9 } }, 'slip')).toBe(2);
    expect(limitOf({ maxSpeed: 1 }, 'slip')).toBe(1);
    expect(limitOf({ maxSpeed: 1, limits: { speed: 3 } }, 'speed')).toBe(0);
  });
});
