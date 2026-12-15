import { describe, expect, it } from 'vitest';
import type { RawPlaylist } from '../adapters/types';
import {
  buildSeasons,
  eventCategory,
  eventId,
  liveSeason,
  withLiveSeason,
  parseSeasonLabel,
  playlistWatch,
} from './playlist';

const row = (seasonLabel: string) => ({
  row: 1,
  seasonLabel,
  reward: '',
  type: 'Championship',
  name: 'x',
  requirement: '',
  route: '',
});

describe('parseSeasonLabel', () => {
  it('season and series rows', () => {
    expect(parseSeasonLabel('S07 City Life - Summer')).toEqual({
      id: 's07-summer',
      seriesId: 's07',
      series: 7,
      seriesName: 'City Life',
      season: 'summer',
    });
    expect(parseSeasonLabel('S07 City Life')).toMatchObject({ id: 's07', season: undefined });
    expect(parseSeasonLabel('Playlist History')).toBeUndefined();
  });
});

describe('buildSeasons', () => {
  const playlist: RawPlaylist = {
    currentSeasonLabel: 'City Life - Summer',
    currentSeasonEnds: 'November 12',
    updatedAt: '2026-11-04T18:10:00Z',
    rows: [
      row('S06 Horizon Meets - Spring'),
      row('S07 City Life'),
      row('S07 City Life - Summer'),
      row('S07 City Life - Autumn'),
    ],
  };

  it('dates the live season from the page and derives the others weekly', () => {
    const seasons = buildSeasons(playlist);
    expect(seasons.map((s) => s.id)).toEqual(['s06-spring', 's07-summer', 's07-autumn']);
    expect(seasons[1]).toMatchObject({
      current: true,
      datesDerived: false,
      startsOn: '2026-11-05',
      endsOn: '2026-11-12',
    });
    expect(seasons[0]).toMatchObject({ endsOn: '2026-11-05', datesDerived: true });
    expect(seasons[2]).toMatchObject({ startsOn: '2026-11-12', endsOn: '2026-11-19' });
  });

  it('rolls the year over for January seasons published in December', () => {
    const [, live] = buildSeasons({
      ...playlist,
      currentSeasonEnds: 'January 7',
      updatedAt: '2026-12-30T00:00:00Z',
    });
    expect(live?.endsOn).toBe('2027-01-07');
  });
});

describe('live season and the turnover watch', () => {
  // As on 2026-12-03: after Thursday's change forza.net still named City Life - Spring (until
  // December 3) and had no row for the next series yet.
  const season = (id: string, startsOn: string, endsOn: string, current = false) => ({
    id,
    seriesId: id.slice(0, 3),
    series: Number(id.slice(1, 3)),
    seriesName: 'City Life',
    season: 'spring' as const,
    order: 0,
    startsOn,
    endsOn,
    datesDerived: !current,
    current,
  });
  const winter = season('s07-winter', '2026-11-19', '2026-11-26');
  const spring = season('s07-spring', '2026-11-26', '2026-12-03', true);
  const next = season('s08-summer', '2026-12-03', '2026-12-10');
  const at = (iso: string) => new Date(iso);

  it('keeps the named season until the reset on its last day', () => {
    expect(liveSeason([winter, spring, next], at('2026-12-03T14:00:00Z'))?.id).toBe('s07-spring');
  });

  it('moves to the week whose dates cover now once the named one is over', () => {
    const live = liveSeason([winter, spring, next], at('2026-12-03T15:00:00Z'));
    expect(live).toMatchObject({ id: 's08-summer', current: true });
  });

  it('writes the live week as current, so the data follows the game', () => {
    const moved = withLiveSeason([winter, spring, next], at('2026-12-03T15:00:00Z'));
    expect(moved.filter((s) => s.current).map((s) => s.id)).toEqual(['s08-summer']);
    const before = withLiveSeason([winter, spring, next], at('2026-12-03T14:00:00Z'));
    expect(before.filter((s) => s.current).map((s) => s.id)).toEqual(['s07-spring']);
    expect(before[1]).toBe(spring);
  });

  it('keeps the ended season while forza.net has no row for the next week', () => {
    expect(liveSeason([winter, spring], at('2026-12-03T15:00:00Z'))?.id).toBe('s07-spring');
  });

  it('watches from 48 h before the change until forza.net has the next week', () => {
    const state = (iso: string) => playlistWatch([winter, spring], at(iso)).state;
    expect(state('2026-12-01T14:00:00Z')).toBe('idle');
    expect(state('2026-12-01T14:30:00Z')).toBe('watch');
    // After the change: late, so the backups are read too (ADR-0027).
    expect(state('2026-12-03T17:00:00Z')).toBe('late');
    expect(state('2026-12-10T14:30:00Z')).toBe('late');
    // A week late: forza.net has probably changed; stop watching (RUNBOOK §1b).
    expect(state('2026-12-10T15:00:00Z')).toBe('idle');
  });

  it('stops once the next week is published', () => {
    const published = [winter, { ...spring, current: false }, { ...next, current: true }];
    expect(playlistWatch(published, at('2026-12-03T17:00:00Z')).state).toBe('idle');
  });

  it('keeps watching while the new week is only provisional (ADR-0027)', () => {
    const provisional = { ...next, backup: { dates: 'forza-series', events: 'logikj-playlist' } };
    const watch = playlistWatch([winter, spring, provisional], at('2026-12-03T17:00:00Z'));
    expect(watch).toMatchObject({ state: 'late' });
    expect(watch.reason).toContain('forza-series + logikj-playlist');
    expect(playlistWatch([winter, spring, provisional], at('2026-12-10T15:00:00Z')).state).toBe(
      'idle',
    );
  });

  it('does not watch when forza.net names no live season', () => {
    const unknown = [winter, { ...spring, current: false }];
    expect(playlistWatch(unknown, at('2026-12-03T17:00:00Z')).state).toBe('idle');
  });
});

describe('events', () => {
  it('categories and ids', () => {
    expect(eventCategory('PR Stunt - Speed Trap')).toBe('pr-stunt');
    expect(eventCategory('Horizon Life - The Trial')).toBe('trial');
    expect(eventId('s07-summer', 'Championship', 'Urban Legend')).toBe(
      's07-summer--championship--urban-legend',
    );
  });
});
