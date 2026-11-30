import path from 'node:path';
import { describe, expect, it } from 'vitest';
import { drivenPoints, inboxPath, lapTime, type InboxLap } from './inbox';

const item: InboxLap = {
  id: 'lap:20261130T120000Z-0a0b0c0d',
  from: { id: '1a2b3c4d', name: 'João da Silva' },
  kind: 'benchmark',
  note: '',
  receivedAt: '2026-11-30T12:00:05.000Z',
  lap: {
    CarOrdinal: 1173,
    CarClass: 3,
    PerformanceIndex: 800,
    IsLap: true,
    Time: 92.48,
    Channels: ['d', 't', 'x', 'y', 'z'],
    Samples: [
      [0, 0, 10, 1, -20],
      [2, 0.1, 11, 1, -21],
    ],
  },
};

describe('collaborators inbox', () => {
  it('names each lap by date, sender, kind, car and time, in its route folder', () => {
    expect(inboxPath(item, 'irokawa-circuit-road-race')).toBe(
      path.join(
        'irokawa-circuit-road-race',
        '20261130-120005_joao-da-silva_benchmark_1173-3_1-32.48.json',
      ),
    );
    expect(path.dirname(inboxPath(item, undefined))).toBe('unknown');
  });

  it('reads the driven line from the channel names', () => {
    expect(drivenPoints(item.lap)).toEqual([
      { x: 10, z: -20 },
      { x: 11, z: -21 },
    ]);
    expect(drivenPoints({ ...item.lap, Channels: ['d', 't'] })).toEqual([]);
  });

  it('writes lap times like the game', () => {
    expect(lapTime(92.48)).toBe('1:32.48');
    expect(lapTime(65.2)).toBe('1:05.20');
  });
});
