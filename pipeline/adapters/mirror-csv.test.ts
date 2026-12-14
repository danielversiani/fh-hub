/**
 * Mirror tables (ADR-0037) of the Google-Sheets CSV sources, on the committed fixtures (no
 * network). Like adapters.test.ts, each adapter runs on its saved tabs; only the sources under
 * test run, so a change in another adapter cannot break these tests.
 */
import fs from 'node:fs';
import path from 'node:path';
import { describe, expect, it, vi } from 'vitest';
import { runAdapter } from '../commands/sync';
import { loadSources } from '../config';
import { readSavedSource } from '../fetchers';
import type * as MirrorModule from '../lib/mirror';
import { parseCsv, type Table } from '../lib/table';
import { paths } from '../paths';
import type { SourceDef } from '../schema/source';
import { logikj } from './logikj';
import type { AdapterOutput, RawMirrorTab } from './types';
import { whdUrl } from './whd-url';

/** Set to make `mirrorTable` throw, to check that the main data survives a mirror failure. */
const failMirror = vi.hoisted(() => ({ on: false }));
vi.mock('../lib/mirror', async (importOriginal) => {
  const real = await importOriginal<typeof MirrorModule>();
  return {
    ...real,
    mirrorTable: (options: MirrorModule.MirrorTableOptions) => {
      if (failMirror.on) throw new Error('unexpected layout');
      return real.mirrorTable(options);
    },
  };
});

const sourceOf = (id: string): SourceDef => {
  const source = loadSources().sources.find((s) => s.id === id);
  if (!source) throw new Error(`no source ${id}`);
  return source;
};
const fixtureOf = (id: string): Promise<AdapterOutput> => {
  const source = sourceOf(id);
  return runAdapter(source, readSavedSource(paths.fixtures, source));
};
const fixtureRows = (id: string, tab: string): Table =>
  parseCsv(fs.readFileSync(path.join(paths.fixtures, id, `${tab}.csv`), 'utf8'));
const tabOf = (out: AdapterOutput, id: string): RawMirrorTab => {
  const tab = out.mirror?.tabs.find((t) => t.id === id);
  if (!tab) throw new Error(`no mirror tab ${id}`);
  return tab;
};
const sheet = (docId: string, gid: string) =>
  `https://docs.google.com/spreadsheets/d/${docId}/edit#gid=${gid}`;

const IDS = [
  'logikj',
  'k1z-gray',
  'rivals-meta',
  'attax-johnson',
  'letzelu-shirakawa',
  'whd-url',
] as const;
const outputs = Object.fromEntries(
  await Promise.all(IDS.map(async (id) => [id, await fixtureOf(id)] as const)),
) as Record<(typeof IDS)[number], AdapterOutput>;

describe('mirror of every Google-Sheets CSV source', () => {
  it.each(IDS)('%s: one tab per source tab, in order, with links and no warnings', (id) => {
    const out = outputs[id];
    const source = sourceOf(id);
    expect(out.warnings).toEqual([]);
    expect(out.mirror?.tabs.map((t) => t.id)).toEqual(source.tabs.map((t) => t.id));
    for (const [i, tab] of out.mirror!.tabs.entries()) {
      expect(tab.url).toBe(`${source.url}/edit#gid=${source.tabs[i]!.gid}`);
      expect(tab.rows.length).toBeGreaterThan(0);
      for (const row of tab.rows) expect(row.cells).toHaveLength(tab.columns.length);
    }
  });

  it.each(IDS)('%s: keeps the main data and warns when the mirror fails', async (id) => {
    const before = outputs[id];
    failMirror.on = true;
    try {
      const out = await fixtureOf(id);
      expect(out.mirror).toBeUndefined();
      expect(out.warnings[0]).toMatch(
        new RegExp(`^\\[${id}/.+\\] mirror skipped: unexpected layout`),
      );
      expect({ ...out, warnings: [] }).toEqual({ ...before, mirror: undefined, warnings: [] });
    } finally {
      failMirror.on = false;
    }
  });
});

describe('logikj mirror (Online Racing Tune Picks)', () => {
  const tab = tabOf(outputs.logikj, 'online-picks');
  it('names and links the tab', () =>
    expect(tab).toMatchObject({
      name: 'Online Racing Tune Picks',
      url: sheet('1ZDLQ1Jg6E6VWfMZUZX-GWflVRl75xSYPj4NHUYwZnLo', '1457186910'),
      rowPerTune: true,
    }));
  it('keeps the titled columns, without the link column to the right', () => {
    expect(tab.columns).toEqual([
      'Event',
      'Restrictions / Car Type',
      'Year',
      'Make',
      'Model',
      'Car Type',
      'Class',
      'Drivetrain',
      'Engine',
      'Build',
      'Tires',
      'Road Surface',
      'Notes',
      'Tuner',
      'Tune Name',
      'Tune Date',
      'Share Code',
    ]);
    expect(tab.tunerColumns).toEqual([13]);
    expect(tab.carColumn).toBe(4);
  });
  it('keeps each row as written, with the car the adapter reads', () => {
    expect(tab.rows).toHaveLength(outputs.logikj.lists.length);
    expect(tab.rows[2]).toEqual({
      row: 5,
      cells: [
        '',
        '',
        '1973',
        'BMW',
        '2002 Turbo',
        'Classic Sports Cars',
        'C',
        'AWD',
        '2.0L I4 VVT',
        'AWD Stock Look',
        'Stock',
        'Road',
        'Online, Seasonal - Easy + Good Accel',
        'LogikJ',
        'C Road/Street AWD Stock Look',
        '11 Jun 26',
        '923 888 496',
      ],
      car: outputs.logikj.lists[2]!.car,
    });
    expect(tab.rows[2]!.car).toMatchObject({ text: '1973 BMW 2002 Turbo', year: 1973 });
  });
  it('leaves out the trailing template rows that only hold the pre-filled tuner', () => {
    const source = sourceOf('logikj');
    const rows = fixtureRows('logikj', 'online-picks');
    const template = Array.from({ length: 22 }, (_, c): string => (c === 13 ? 'LogikJ' : ''));
    template[18] = "🛠️LogikJ's Tunes";
    const out = logikj.parse({
      source,
      tabs: { 'online-picks': { kind: 'table', rows: [...rows, template, template] } },
    }) as AdapterOutput;
    expect(tabOf(out, 'online-picks').rows).toHaveLength(tab.rows.length);
  });
});

describe('k1z-gray mirror (FH6 Tunes)', () => {
  const tab = tabOf(outputs['k1z-gray'], 'fh6-tunes');
  it('names the tab, one tune per row, no tuner column (the owner tunes them all)', () => {
    expect(tab).toMatchObject({
      name: 'FH6 Tunes',
      url: sheet('1p3azjYqyL2OMD9Ksja_f4jTAhJD5tdRdF7nIT_umshQ', '1914811100'),
      rowPerTune: true,
      carColumn: 2,
    });
    expect(tab.tunerColumns).toBeUndefined();
  });
  it('keeps the columns and rows as written', () => {
    expect(tab.columns).toEqual([
      'Year',
      'Make',
      'Model',
      'Tune Name',
      'Class',
      'Drivetrain',
      'Engine',
      'Build',
      'Tires',
      'Road Surface',
      'Share Code',
    ]);
    expect(tab.rows).toHaveLength(outputs['k1z-gray'].tunes.length);
    expect(tab.rows[0]).toEqual({
      row: 2,
      cells: [
        '1990',
        'Alfa Romeo',
        'SE 048SP',
        'Shira',
        'S2',
        'AWD',
        '4.7L V8',
        '8c engine Race Intercooler',
        'Slicks',
        'Road',
        '823312187',
      ],
      car: { text: '1990 Alfa Romeo SE 048SP', year: 1990, make: 'Alfa Romeo', model: 'SE 048SP' },
    });
  });
});

describe('rivals-meta mirror (track × class grids)', () => {
  const out = outputs['rivals-meta'];
  const docId = '1mHbd09yLGEy3gAlplREnrIbk6xHcLieExw--CuYp0e8';
  it('names each tab after its grid', () =>
    expect(out.mirror?.tabs.map((t) => [t.id, t.name, t.url])).toEqual([
      ['road', 'Road Races', sheet(docId, '1193692103')],
      ['dirt', 'Dirt Races', sheet(docId, '403670286')],
      ['cross-country', 'Cross Country Races', sheet(docId, '1922376485')],
    ]));
  it('keeps the class columns, without the DLC list further right', () => {
    const road = tabOf(out, 'road');
    expect(road.columns).toEqual([
      'Road Races',
      'R-Class',
      'R-Class 2nd Choice',
      'S2-Class',
      'S2-Class 2nd Choice',
      'S1-Class',
      'S1-Class 2nd Choice',
      'A-Class',
      'A-Class 2nd Choice',
      'B-Class',
      'B-Class 2nd Choice',
      'C-Class',
      'C-Class 2nd Choice',
      'D-Class',
      'D-Class 2nd Choice',
    ]);
    expect(tabOf(out, 'dirt').columns).toEqual([
      'Dirt Races',
      'S1-Class',
      'S1-Class 2nd Choice',
      'A-Class',
      'A-Class 2nd Choice',
      'B-Class',
      'B-Class 2nd Choice',
    ]);
    // A grid has a car in every cell: no single car column, no tuners.
    expect(road.carColumn).toBeUndefined();
    expect(road.tunerColumns).toBeUndefined();
  });
  it('keeps one row per track, up to the end of the grid', () => {
    const road = tabOf(out, 'road');
    expect(road.rows[0]).toEqual({
      row: 7,
      cells: [
        'Highway Circuit',
        'Lotus Evija FE',
        'Sunshine FE',
        'MX-5 FE 1994',
        'McLaren F1 GT',
        'S-Cargo FE',
        'TVR Griffith',
        'Toyota AE86 FE',
        'Subaru BRZ',
        'Nissan Silvia 1989',
        'Autozam AZ-1 1993',
        'Reliant Supervan',
        'Peel P50',
        'Peel P50',
        'Honda S800',
      ],
    });
    expect(road.rows.at(-1)?.cells[0]).toBe('Goliath');
    const tracks = new Set(out.rivals.filter((p) => p.surface === 'road').map((p) => p.track));
    expect(road.rows.map((r) => r.cells[0])).toEqual([...tracks]);
    expect(out.mirror!.tabs.flatMap((t) => t.rows).some((r) => r.heading)).toBe(false);
  });
});

describe('attax-johnson mirror (Horizon 6)', () => {
  const out = outputs['attax-johnson'];
  const tab = tabOf(out, 'horizon-6');
  it('names the tab and marks the creator and car columns', () => {
    expect(tab).toMatchObject({
      name: 'Horizon 6',
      url: sheet('1F3xqy6yodUmnuua08YU-fet4KDDoIbaoNZRiZ9U8yxk', '1371665614'),
      columns: [
        'CLASS',
        'CAR',
        'MADE FOR',
        'CREATOR',
        'Share Code',
        'Additional Info',
        'Used for Video?',
        "Johnson's video feature",
      ],
      tunerColumns: [3],
      carColumn: 1,
    });
    expect(tab.rowPerTune).toBeUndefined();
  });
  it('keeps each row, with the car the adapter reads', () => {
    expect(tab.rows[0]).toEqual({
      row: 5,
      cells: ['D Class', 'Sierra 700R', 'Allround', 'JSR Chronic', '133 074 988', '', '', ''],
      car: { text: 'Sierra 700R' },
    });
    const city = tab.rows.find((r) => r.cells[1] === "Honda City E II '84");
    expect(city?.car).toEqual({ text: '1984 Honda City E II' });
    expect(tab.rows.every((r) => r.car)).toBe(true);
  });
  it('keeps the line breaks of cells holding several tunes', () =>
    expect(tab.rows.find((r) => r.row === 21)?.cells).toEqual([
      'B-Class',
      'Acura Integra',
      'Allround\nAllround',
      'K1Z Bard\nNoa Miyako',
      '914 446 014\n835 993 576',
      'Purist',
      'Best Purists\nBest B-Class Cars',
      'https://youtu.be/EZOAkxC7N54\nhttps://youtu.be/xRz_gBwap6s',
    ]));
  it('has no section titles: every row names its class', () =>
    expect(tab.rows.some((r) => r.heading)).toBe(false));
});

describe('letzelu-shirakawa mirror (A, S1, S2 hot laps)', () => {
  const out = outputs['letzelu-shirakawa'];
  const docId = '12aoTNk0ROKqX3EYMY8PAoa8ZUivMMtI4uI-ndEg9CtY';
  it('names each tab after its title', () =>
    expect(out.mirror?.tabs.map((t) => [t.id, t.name, t.url])).toEqual([
      ['a700', 'A700 Laps & Tunes', sheet(docId, '1109128970')],
      ['s1-800', 'S1 800 Laps & Tunes', sheet(docId, '1623307181')],
      ['s2-900', 'S2 900 Laps & Tunes', sheet(docId, '630549251')],
    ]));
  it('keeps the columns and marks driver and tuner', () => {
    const a = tabOf(out, 'a700');
    expect(a.columns).toEqual([
      'Tier',
      'Car',
      'Laptime',
      'Driver',
      'Tune',
      'Build',
      'Difficulty',
      'Tires',
      'Drivetrain',
      'Engine',
      'Aero',
      'Tune Name',
      'Notes',
    ]);
    expect(a).toMatchObject({ tunerColumns: [3, 4], carColumn: 1, rowPerTune: true });
  });
  it('keeps the rows as written: the merged tier only on its first row', () => {
    const a = tabOf(out, 'a700');
    expect(a.rows[0]).toEqual({
      row: 4,
      cells: [
        'Meta < 59.5',
        'Maserati MC12',
        '0:59.227',
        'LetzeLU',
        'LetzeLU',
        'Balanced',
        'Very Easy',
        'Rally',
        'AWD',
        '4.7L V8 + Centri',
        'FA',
        '59.2 Clean (avoid curbs)',
        'Insane Top Speed',
      ],
      car: { text: 'Maserati MC12' },
    });
    expect(a.rows[1]?.cells[0]).toBe('');
    // Tiers without cars keep their label row, without a car.
    const slow = a.rows.find((r) => r.cells[0] === 'Slow > 1:02.0');
    expect(slow).toBeDefined();
    expect(slow?.car).toBeUndefined();
    const laps = out.lapTimes.filter((l) => l.tab === 'a700');
    expect(a.rows.filter((r) => r.car)).toHaveLength(laps.length);
    expect(a.rows.some((r) => r.heading)).toBe(false);
  });
});

describe('whd-url mirror (Underground Racing League)', () => {
  const out = outputs['whd-url'];
  const tab = tabOf(out, 'cars-tracks');
  it('names the tab after the sheet title', () =>
    expect(tab).toMatchObject({
      name: 'Underground Racing League by Wrong Hand Drive',
      url: sheet('1J3rtv_BkLO8WDJqT0S6wJtXwmJANLuOTH1qpqn0MWJI', '0'),
      rowPerTune: true,
    }));
  it('takes the column titles from the merged title and the pack labels', () => {
    expect(tab.columns).toEqual([
      '',
      'Car',
      'Tune code',
      'Livery code',
      'PI',
      'Adj. Aero',
      'Drivetrain',
      'Tuned By',
      '',
    ]);
    expect(tab.tunerColumns).toEqual([7]);
    expect(tab.carColumn).toBe(1);
  });
  it('turns each pack title into a heading, without the labels it repeats', () => {
    expect(tab.rows[0]).toEqual({
      row: 6,
      cells: ['', 'Tier 1 car pack (NFS Legends)', '', '', '', '', '', '', ''],
      heading: true,
    });
    const headings = tab.rows.filter((r) => r.heading).map((r) => r.cells[1]);
    expect(headings).toEqual(out.customEvents[0]!.groups.map((g) => g.name));
  });
  it('keeps the car rows with their sheet row and car', () =>
    expect(tab.rows[1]).toEqual({
      row: 7,
      cells: [
        'Shift 2 Car',
        "BMW M3 '08",
        '141 037 581',
        '183 618 996',
        '758',
        'Yes',
        'RWD',
        'WHD',
        '',
      ],
      car: { text: "BMW M3 '08" },
    }));
  it('keeps the event routes without a car, and leaves out the links at the bottom', () => {
    const route = tab.rows.find((r) => r.cells[1] === 'Escape To Tokyo Tower!');
    expect(route).toEqual({
      row: route!.row,
      cells: [
        '',
        'Escape To Tokyo Tower!',
        '100 814 368',
        '',
        'OldManAndo',
        '',
        '',
        'Time Attack Evo',
        '171 064 065',
      ],
    });
    expect(tab.rows.at(-1)?.cells[1]).toBe('Marathon 3.0');
    expect(tab.rows.flatMap((r) => r.cells).some((c) => /discord|twitch/i.test(c))).toBe(false);
  });
  it('makes the title row of the routes a heading', () => {
    // The fixture sample dropped the routes' title row; put it back where the sheet has it.
    const rows = fixtureRows('whd-url', 'cars-tracks');
    const at = rows.findIndex((r) => r[2] === 'Escape To Tokyo Tower!');
    const title = [
      '',
      'Difficulty',
      'Track List/Share Codes',
      '',
      '',
      'Creator',
      '',
      '',
      'Cop Car/Tune Codes',
      '',
      '',
    ];
    const parsed = whdUrl.parse({
      source: sourceOf('whd-url'),
      tabs: {
        'cars-tracks': { kind: 'table', rows: [...rows.slice(0, at), title, ...rows.slice(at)] },
      },
    }) as AdapterOutput;
    const mirrored = tabOf(parsed, 'cars-tracks');
    const heading = mirrored.rows.find((r) => r.cells[1] === 'Track List/Share Codes');
    expect(heading).toMatchObject({
      row: at + 1,
      heading: true,
      cells: [
        'Difficulty',
        'Track List/Share Codes',
        '',
        '',
        'Creator',
        '',
        '',
        'Cop Car/Tune Codes',
        '',
      ],
    });
  });
});
