import { describe, expect, it } from 'vitest';
import { compareTunes, splitBuildTunes } from '../islands/CarCard';
import type { BrowseTune } from './browse';

const tune = (id: string, extra: Partial<BrowseTune>): BrowseTune => ({
  id,
  car: 'car',
  name: id,
  tuner: id,
  tunerName: id,
  cls: 'S1',
  surface: 'road',
  tags: [],
  cats: [],
  credited: false,
  fromMeta: false,
  sources: [],
  score: 0,
  ...extra,
});

describe('splitBuildTunes', () => {
  // The McLaren W1 case (owner, 2026-12-14): the meta table names four tuners; the one with a code
  // leads, and the three without one must stay in view instead of inside "+N more tunes".
  it('keeps every tune the meta table recommends in view, below the best one', () => {
    const tunes = [
      tune('coded-credited', { credited: true, code: '123456789', tier: 'meta' }),
      tune('credited-a', { credited: true, fromMeta: true, tier: 'meta', rank: 1 }),
      tune('other-coded', { code: '987654321', tier: 'meta' }),
      tune('credited-b', { credited: true, fromMeta: true, tier: 'meta', rank: 1 }),
    ].sort(compareTunes);
    const { top, recommended, others } = splitBuildTunes(tunes);
    expect(top?.id).toBe('coded-credited');
    expect(recommended.map((t) => t.id).sort()).toEqual(['credited-a', 'credited-b']);
    expect(others.map((t) => t.id)).toEqual(['other-coded']);
  });
});
