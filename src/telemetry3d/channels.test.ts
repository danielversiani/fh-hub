import { describe, expect, it } from 'vitest';
import { channel, layersAt } from './channels';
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
