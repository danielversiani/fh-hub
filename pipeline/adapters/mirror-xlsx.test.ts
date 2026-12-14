/**
 * Mirror tables (ADR-0037) of the adapters that read .xlsx workbooks: kleis, the Forza Paddock's
 * own sheet and LogikJ's playlist tabs. Fixtures first (the sampler copies merged cells into every
 * cell they cover), then small built workbooks for what the fixtures cannot show (merges, dates,
 * columns past the ones the adapter reads).
 */
import ExcelJS from 'exceljs';
import { describe, expect, it } from 'vitest';
import { fixtureOutput } from '../testing';
import { SourceDef } from '../schema/source';
import { formatSheetDate } from '../lib/xlsx';
import { kleis } from './kleis';
import { logikjPlaylist } from './logikj-playlist';
import type { RawMirrorTab } from './types';

const tabs = (out: { mirror?: { tabs: RawMirrorTab[] } }) => out.mirror?.tabs ?? [];

const out_kleis = await fixtureOutput('kleis');
describe('kleis mirror', () => {
  const [tab] = tabs(out_kleis);
  it('mirrors the FH6 tab with a link to it', () => {
    expect(tabs(out_kleis)).toHaveLength(1);
    expect(tab).toMatchObject({
      id: 'fh6',
      name: 'FH6',
      url: 'https://docs.google.com/spreadsheets/d/1Lv3OzABIpX8_vlXS5zuOXMmrBVhpuLsU/edit#gid=901186628',
    });
  });
  it('keeps the header columns and leaves the title rows above them out', () => {
    expect(tab!.columns).toEqual([
      'Car',
      'Tuner',
      'Tune',
      'Terrain',
      'Drivetrain',
      'Designer',
      'Design',
      'Comment',
    ]);
    expect(tab!.rows[0]!.row).toBe(9);
    expect(tab!.rows.some((r) => r.cells[0]!.startsWith('Last updated'))).toBe(false);
  });
  it('keeps a row as written, with its car and the class of its fill colour', () => {
    expect(tab!.rows[1]).toEqual({
      row: 10,
      cells: [
        '1972 Nissan Patrol',
        'LogikJ',
        'Dirt Circuit Rivals',
        'Dirt/CC',
        'AWD',
        'Hobbes6959',
        'TIGER (HOBBES) STRIPES',
        '',
      ],
      carClass: 'D',
      car: { text: '1972 Nissan Patrol' },
    });
    expect(new Set(tab!.rows.map((r) => r.carClass)).size).toBeGreaterThanOrEqual(4);
  });
  it('marks the tuner and car columns, one tune per row', () => {
    expect(tab).toMatchObject({ tunerColumns: [1], carColumn: 0, rowPerTune: true });
    expect(tab!.rows).toHaveLength(out_kleis.tunes.length);
  });
});

const out_forza_paddock = await fixtureOutput('forza-paddock');
describe('forza-paddock mirror', () => {
  const all = tabs(out_forza_paddock);
  it('mirrors every class × surface tab, in the workbook order', () => {
    expect(all.map((t) => t.name).slice(0, 4)).toEqual([
      'R 998 - Road',
      'S2 900 - Road',
      'S1 800 - Road',
      'S1 800 - Dirt',
    ]);
    expect(all).toHaveLength(17);
    expect(all.every((t) => /^(S1|S2|[DCBAR]) \d{3} - (Road|Dirt|CC)$/.test(t.name))).toBe(true);
    expect(all[0]).toMatchObject({ id: 'r-998-road' });
    expect(all[0]!.url).toBeUndefined();
  });
  it('keeps every titled column', () =>
    expect(all[0]!.columns).toEqual([
      'Manufacturer',
      'Model/Car',
      'Tuner',
      'Tune Name',
      'Drivetrain',
      'Power',
      'Weight',
      'Suspension',
      'Tyre Compound',
      'Date Created',
      'Sharecode',
      'Difficulty',
    ]));
  it('keeps a row as written, dates as the sheet shows them', () =>
    expect(all[0]!.rows[0]).toEqual({
      row: 5,
      cells: [
        'Aston Martin',
        '22 Valkyrie AMR Pro',
        'K1Z Jumpy',
        'R Road',
        'AWD',
        '1000 hp',
        '1124 kg',
        'Race',
        'Slick',
        '11/05/2026',
        '110 750 289',
        'Very Easy',
      ],
      car: {
        text: '2022 Aston Martin Valkyrie AMR Pro',
        year: 2022,
        make: 'Aston Martin',
        model: 'Valkyrie AMR Pro',
      },
    }));
  it('marks the tuner and car columns, one tune per row', () =>
    expect(all[0]).toMatchObject({ tunerColumns: [2], carColumn: 1, rowPerTune: true }));
  it('shows only the rows that went live (unfinished rows stay out, ADR-0033)', () => {
    for (const tab of all) {
      expect(tab.rows.length).toBe(out_forza_paddock.tunes.filter((t) => t.tab === tab.id).length);
    }
    expect(all.find((t) => t.name === 'S1 800 - Dirt')!.rows).toEqual([]);
  });
});

const out_logikj = await fixtureOutput('logikj-playlist');
describe('logikj-playlist mirror', () => {
  const all = tabs(out_logikj);
  const tab = (name: string) => all.find((t) => t.name === name)!;
  it('mirrors every week tab it reads, in the workbook order, with the "/" of Autumn/Fall', () => {
    const names = all.map((t) => t.name);
    expect(names.slice(0, 4)).toEqual([
      'Series 5 Summer',
      'Series 5 Spring',
      'Series 7 Autumn/Fall',
      'Series 7 Winter WIP',
    ]);
    // "Series 3 Summer" has another layout: the adapter skips it, and so does the mirror.
    expect(names).not.toContain('Series 3 Summer');
    expect(all.every((t) => t.url === undefined)).toBe(true);
    expect(tab('Series 7 Autumn/Fall').id).toBe('series-7-autumnfall');
  });
  it('keeps the titled columns', () =>
    expect(tab('Series 7 Autumn/Fall').columns).toEqual([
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
    ]));
  it('keeps a row as written, line breaks included, with the car the adapter reads', () => {
    const row = tab('Series 7 Autumn/Fall').rows[1]!;
    expect(row.cells[0]).toBe(
      'The Trial (Road) - Red vs Blue\nReward: 2554 AMG Transport Dynamics M12S Warthog CST',
    );
    expect(row.cells.slice(2, 5)).toEqual(['2004', 'Subaru', 'IMPREZA WRX STI (GD1)']);
    expect(row.cells.slice(13)).toEqual([
      'LogikJ',
      'B Road Allround (10 Speed)',
      '11 Nov 26',
      '165 643 704',
    ]);
    expect(row.car).toEqual({
      text: '2004 Subaru IMPREZA WRX STI',
      year: 2004,
      make: 'Subaru',
      model: 'IMPREZA WRX STI',
    });
  });
  it('marks the tuner and car columns, one tune per row', () =>
    expect(tab('Series 7 Autumn/Fall')).toMatchObject({
      tunerColumns: [13],
      carColumn: 4,
      rowPerTune: true,
    }));
  it('shows the title above a WIP table as a heading', () =>
    expect(tab('Series 7 Winter WIP').rows[0]).toMatchObject({
      row: 1,
      heading: true,
      cells: ['WORK IN PROGRESS - NOT FINAL', ...Array<string>(16).fill('')],
    }));
});

const source = (id: string, tabsDef: unknown[]) =>
  SourceDef.parse({
    id,
    name: id,
    kind: 'google-xlsx',
    url: 'https://docs.google.com/spreadsheets/d/test',
    docId: 'test',
    fetcher: 'google-xlsx',
    adapter: id,
    tabs: tabsDef,
    permission: 'granted',
    active: true,
    weight: 1,
  });

describe('mirror of a built kleis sheet', () => {
  it('reads titled columns past the ones the adapter needs, without changing the tunes', async () => {
    const workbook = new ExcelJS.Workbook();
    const sheet = workbook.addWorksheet('FH6');
    sheet.addRow(['Last updated today']);
    sheet.addRow([
      'Car',
      'Tuner',
      'Tune',
      'Terrain',
      'Drivetrain',
      'Designer',
      'Design',
      'Comment',
      '',
      'Video',
    ]);
    const row = sheet.addRow([
      '1970 Honda S800',
      'Tuner A',
      'Road Meta',
      'Road',
      'RWD',
      '',
      '',
      'Two\nlines',
      '',
      'youtu.be/x',
    ]);
    row.getCell(1).fill = { type: 'pattern', pattern: 'solid', fgColor: { argb: 'FFFF0000' } };
    const bytes = Buffer.from(await workbook.xlsx.writeBuffer());
    const out = await kleis.parse({
      source: source('kleis', [{ id: 'fh6', role: 'tunes', sheet: 'FH6', gid: '1' }]),
      tabs: { fh6: { kind: 'workbook', bytes } },
    });
    expect(Object.keys(out.tunes[0]!.raw)).not.toContain('Video');
    const [tab] = tabs(out);
    expect(tab!.columns).toEqual([
      'Car',
      'Tuner',
      'Tune',
      'Terrain',
      'Drivetrain',
      'Designer',
      'Design',
      'Comment',
      'Video',
    ]);
    expect(tab!.url).toBe('https://docs.google.com/spreadsheets/d/test/edit#gid=1');
    expect(tab!.rows).toEqual([
      {
        row: 3,
        cells: [
          '1970 Honda S800',
          'Tuner A',
          'Road Meta',
          'Road',
          'RWD',
          '',
          '',
          'Two\nlines',
          'youtu.be/x',
        ],
        carClass: 'A',
        car: { text: '1970 Honda S800' },
      },
    ]);
  });
});

describe('mirror of a built LogikJ week tab', () => {
  it('shows merged cells once, notes across the table as headings, dates in their format', async () => {
    const workbook = new ExcelJS.Workbook();
    const sheet = workbook.addWorksheet('Series 9 Winter (WIP)');
    const header = [
      'Event',
      'Restrictions / Car Type',
      'Year',
      'Make',
      'Model',
      'Tuner',
      'Tune Name',
      'Tune Date',
      'Share Code',
    ];
    sheet.addRow(['WORK IN PROGRESS - NOT FINAL']);
    sheet.mergeCells('A1:I1');
    sheet.addRow(header);
    sheet.addRow(['Drift Zone - Red Road\nReward: Wheelspin', 'Japan - B Class', '2013', 'Subaru']);
    sheet.getCell('E3').value = 'BRZ (ZC6)';
    sheet.getCell('F3').value = 'OxGRIDRUNR';
    sheet.getCell('H3').value = new Date(Date.UTC(2026, 11, 9));
    sheet.getCell('H3').numFmt = '" "d" "mmm" "yy';
    sheet.addRow(['', '', '1980', 'Subaru', 'BRAT GL', 'LogikJ', 'AWD Drift', '', '795 307 410']);
    sheet.mergeCells('A3:A4');
    sheet.mergeCells('B3:B4');
    sheet.addRow(['NOTE: the requirements changed last minute.']);
    sheet.mergeCells('A5:I5');
    sheet.getCell('K3').value = '#N/A'; // untitled column past the table: left out
    const bytes = Buffer.from(await workbook.xlsx.writeBuffer());
    const out = await logikjPlaylist.parse({
      source: source('logikj-playlist', [{ id: 'workbook', role: 'playlist', sheet: '*' }]),
      tabs: { workbook: { kind: 'workbook', bytes } },
    });
    const [tab] = tabs(out);
    expect(tab).toMatchObject({
      id: 'series-9-winter-wip',
      name: 'Series 9 Winter (WIP)',
      columns: header,
      tunerColumns: [5],
      carColumn: 4,
      rowPerTune: true,
    });
    const blank = (n: number) => Array<string>(n).fill('');
    expect(tab!.rows).toEqual([
      { row: 1, cells: ['WORK IN PROGRESS - NOT FINAL', ...blank(8)], heading: true },
      {
        row: 3,
        cells: [
          'Drift Zone - Red Road\nReward: Wheelspin',
          'Japan - B Class',
          '2013',
          'Subaru',
          'BRZ (ZC6)',
          'OxGRIDRUNR',
          '',
          '9 Dec 26',
          '',
        ],
        car: { text: '2013 Subaru BRZ', year: 2013, make: 'Subaru', model: 'BRZ' },
      },
      {
        row: 4,
        cells: ['', '', '1980', 'Subaru', 'BRAT GL', 'LogikJ', 'AWD Drift', '', '795 307 410'],
        car: { text: '1980 Subaru BRAT GL', year: 1980, make: 'Subaru', model: 'BRAT GL' },
      },
      {
        row: 5,
        cells: ['NOTE: the requirements changed last minute.', ...blank(8)],
        heading: true,
      },
    ]);
  });
});

describe('formatSheetDate', () => {
  const day = new Date(Date.UTC(2026, 4, 11));
  it('follows the cell format', () => {
    expect(formatSheetDate(day, 'dd/mm/yyyy')).toBe('11/05/2026');
    expect(formatSheetDate(day, 'd/m/yyyy')).toBe('11/5/2026');
    expect(formatSheetDate(day, 'd/m')).toBe('11/5');
    expect(formatSheetDate(day, 'mmm d yyyy')).toBe('May 11 2026');
    expect(formatSheetDate(day, '" "d" "mmm" "yy')).toBe('11 May 26');
  });
  it("shows Excel's locale short date as asked, ISO otherwise", () => {
    expect(formatSheetDate(day, 'mm-dd-yy', 'dd/mm/yyyy')).toBe('11/05/2026');
    expect(formatSheetDate(day, 'mm-dd-yy')).toBe('2026-05-11');
    expect(formatSheetDate(day, 'General')).toBe('2026-05-11');
    expect(formatSheetDate(day, 'dd/mm/yyyy hh:mm')).toBe('2026-05-11');
  });
  it('leaves an invalid date (a formula without result) empty', () =>
    expect(formatSheetDate(new Date(Number.NaN), 'dd/mm/yyyy')).toBe(''));
});
