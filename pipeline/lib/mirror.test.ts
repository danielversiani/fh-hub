import { describe, expect, it } from 'vitest';
import type { RawMirror, RawMirrorTab } from '../adapters/types';
import { withLastGoodTabs } from './mirror';

const tab = (id: string, cell = id): RawMirrorTab => ({
  id,
  name: id,
  columns: ['A'],
  rows: [{ cells: [cell] }],
});

describe('withLastGoodTabs', () => {
  const previous: RawMirror = { language: 'zh', tabs: [tab('intro'), tab('season'), tab('r998')] };

  it('keeps the last good read of a tab that failed, in its old place, marked stale', () => {
    const current: RawMirror = { language: 'zh', tabs: [tab('intro', 'new'), tab('r998', 'new')] };
    const out = withLastGoodTabs(current, previous, ['mirror: header row not found']);
    expect(out!.tabs.map((t) => [t.id, t.rows[0]!.cells[0], t.stale ?? false])).toEqual([
      ['intro', 'new', false],
      ['season', 'season', true],
      ['r998', 'new', false],
    ]);
  });

  it('lets a tab go when nothing failed (the author deleted or hid it)', () => {
    const current: RawMirror = { tabs: [tab('intro')] };
    expect(withLastGoodTabs(current, previous, ['42 cars marked 未知'])).toBe(current);
  });

  it('keeps every tab when the whole mirror failed', () => {
    const out = withLastGoodTabs(undefined, previous, ['[x/y] mirror skipped: boom']);
    expect(out).toMatchObject({ language: 'zh' });
    expect(out!.tabs.every((t) => t.stale)).toBe(true);
  });
});
