import { describe, expect, it } from 'vitest';
import type { RawBackupEvent, RawPlaylistSeries } from '../adapters/types';
import { slugify } from '../lib/text';
import { CarResolver } from '../normalize/car-resolver';
import { RequirementParser } from '../normalize/requirement';
import type { Car, PlaylistEvent, PlaylistSeason } from '../schema/entities';
import { buildBackupWeeks } from './playlist-backups';

const car = (year: number, make: string, model: string, carTypes: string[]): Car => ({
  id: slugify(`${year} ${make} ${model}`),
  year,
  make,
  model,
  displayName: `${year} ${make} ${model}`,
  carTypes,
  country: 'Japan',
  sourceIds: ['test'],
});
const CARS = [
  car(1991, 'Toyota', 'Sera', ['Eclectic Domestics']),
  car(2005, 'Subaru', 'Impreza WRX STI', ['Modern Rally']),
  car(2004, 'Mitsubishi', 'Lancer Evolution VIII MR', ['Modern Rally']),
];
const requirements = new RequirementParser(CARS, new CarResolver(CARS, {}));

// As on 2026-12-03: forza.net's table ends with City Life - Spring (until December 3).
const spring: PlaylistSeason = {
  id: 's07-spring',
  seriesId: 's07',
  series: 7,
  seriesName: 'City Life',
  season: 'spring',
  order: 27,
  startsOn: '2026-11-26',
  endsOn: '2026-12-03',
  datesDerived: false,
  current: true,
};
const official: PlaylistEvent = {
  id: 's07-spring--championship--rally-time',
  seasonId: 's07-spring',
  seriesId: 's07',
  type: 'Championship',
  category: 'championship',
  name: 'Rally Time',
  requirementRaw: 'Modern Rally - B Class',
  requirement: requirements.parse('Championship', 'Modern Rally - B Class'),
  routeRaw: '',
  routes: [],
  surface: 'dirt',
  row: 1,
};
const article: RawPlaylistSeries = {
  series: 8,
  seriesName: 'Horizon Holidays',
  seasons: [
    { season: 'summer', startsOn: '2026-12-03', endsOn: '2026-12-10' },
    { season: 'autumn', startsOn: '2026-12-10', endsOn: '2026-12-17' },
  ],
};
const backup = (over: Partial<RawBackupEvent>): RawBackupEvent => ({
  tab: 'Series 8 Summer',
  row: 2,
  series: 8,
  season: 'summer',
  kind: 'trial',
  name: 'Sleighing',
  surfaceText: 'Road',
  requirement: 'Modern Rally - B Class',
  ...over,
});
const week8 = [
  backup({}),
  backup({
    row: 6,
    kind: 'time-attack',
    name: 'Soni',
    surfaceText: undefined,
    requirement: '1991 Toyota Sera - B Class - 58.0',
  }),
];

const build = (input: Partial<Parameters<typeof buildBackupWeeks>[0]>) =>
  buildBackupWeeks({
    seasons: [spring],
    events: [official],
    series: [],
    backupEvents: [],
    requirements,
    ...input,
  });

describe('provisional playlist weeks (ADR-0027)', () => {
  it('adds the weeks after the official table: dates from the article, events from the sheet', () => {
    const out = build({
      series: [{ sourceId: 'forza-series', series: article }],
      backupEvents: week8.map((event) => ({ sourceId: 'logikj-playlist', event })),
    });
    expect(out.seasons).toEqual([
      expect.objectContaining({
        id: 's08-summer',
        seriesName: 'Horizon Holidays',
        startsOn: '2026-12-03',
        endsOn: '2026-12-10',
        order: 28,
        datesDerived: false,
        current: false,
        backup: { dates: 'forza-series', events: 'logikj-playlist' },
      }),
      expect.objectContaining({ id: 's08-autumn', backup: { dates: 'forza-series' } }),
    ]);
    expect(out.events.map((e) => [e.id, e.type, e.surface, e.requirement.status])).toEqual([
      [
        's08-summer--horizon-life-the-trial--sleighing',
        'Horizon Life - The Trial',
        'road',
        'parsed',
      ],
      [
        's08-summer--horizon-life-time-attack--soni-time-attack',
        'Horizon Life - Time Attack',
        'road',
        'parsed',
      ],
    ]);
    expect(out.events[0]!.requirement).toMatchObject({ class: 'B', scope: 'car-type' });
  });

  it('chains the dates from the week before when there is no article', () => {
    const out = build({
      backupEvents: week8.map((event) => ({ sourceId: 'logikj-playlist', event })),
    });
    expect(out.seasons[0]).toMatchObject({
      id: 's08-summer',
      startsOn: '2026-12-03',
      endsOn: '2026-12-10',
      datesDerived: true,
      backup: { events: 'logikj-playlist' },
    });
  });

  it('uses one source per week', () => {
    const out = build({
      backupEvents: [
        { sourceId: 'logikj-playlist', event: week8[0]! },
        { sourceId: 'other-sheet', event: backup({ name: 'Other' }) },
      ],
    });
    expect(out.events.map((e) => e.name)).toEqual(['Sleighing']);
  });

  it('never replaces a week the official table has, nor an older one', () => {
    const out = build({
      backupEvents: [
        { sourceId: 'logikj-playlist', event: backup({ series: 7, season: 'spring' }) },
        { sourceId: 'logikj-playlist', event: backup({ series: 7, season: 'winter' }) },
      ],
    });
    expect(out.seasons).toEqual([]);
    expect(out.events).toEqual([]);
  });

  it('records where a backup disagrees with the official table', () => {
    const out = build({
      series: [
        {
          sourceId: 'forza-series',
          series: {
            series: 7,
            seriesName: 'City Life',
            seasons: [{ season: 'spring', startsOn: '2026-11-26', endsOn: '2026-12-04' }],
          },
        },
      ],
      backupEvents: [
        {
          sourceId: 'logikj-playlist',
          event: backup({
            series: 7,
            season: 'spring',
            kind: 'championship',
            name: 'Rally Times',
            requirement: 'Modern Rally - A Class',
          }),
        },
        {
          sourceId: 'logikj-playlist',
          event: backup({ series: 7, season: 'spring', kind: 'drag', name: 'Ito Half Mile' }),
        },
      ],
    });
    expect(out.diffs.map((d) => d.raw)).toEqual([
      's07-spring: dates 2026-11-26–2026-12-04 ≠ 2026-11-26–2026-12-03',
      's07-spring · Championship: name "Rally Times" ≠ "Rally Time"',
      's07-spring · Championship "Rally Time": rule "Modern Rally - A Class" ≠ "Modern Rally - B Class"',
      's07-spring · Horizon Life - Drag Meet: extra "Ito Half Mile"',
    ]);
  });
});
