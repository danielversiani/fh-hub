import ExcelJS from 'exceljs';
import { describe, expect, it } from 'vitest';
import { placeEventPicks } from '../build/event-picks';
import type { PlaylistEvent } from '../schema/entities';
import { SourceDef } from '../schema/source';
import { forzaPaddock, parseSheetDate, splitYear } from './forza-paddock';
import { officialClass, parseEventCell, toOfficialRequirement } from './logikj-playlist';
import { parseNoaSeasonTab, parseZhCar } from './noa-season';

describe('Forza Paddock sheet (ADR-0020)', () => {
  it('reads day-first dates, ISO dates and the "2-26" typo', () => {
    expect(parseSheetDate('25/10/2026')).toBe('2026-10-25');
    expect(parseSheetDate('21/5/2026')).toBe('2026-05-21');
    expect(parseSheetDate('30/09/2-26')).toBe('2026-09-30');
    expect(parseSheetDate('2026-05-11')).toBe('2026-05-11');
    expect(parseSheetDate('')).toBeUndefined();
  });
  it('turns two-digit years into full years', () => {
    expect(splitYear('22 Valkyrie AMR Pro')).toEqual({ year: 2022, model: 'Valkyrie AMR Pro' });
    expect(splitYear('87 #203 Porsche AG 961')).toEqual({
      year: 1987,
      model: '#203 Porsche AG 961',
    });
    expect(splitYear('GEN-F GTS')).toEqual({ model: 'GEN-F GTS' });
  });
  it('leaves out rows without a date or a difficulty (ADR-0033 item 6A)', async () => {
    const workbook = new ExcelJS.Workbook();
    const sheet = workbook.addWorksheet('A 700 - Road');
    sheet.addRow(['Forza Paddock Tune Recommendations']);
    sheet.addRow(['A 700 road tunes picked by the Forza Paddock']);
    sheet.addRow(['Tunes: 3']);
    sheet.addRow([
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
    ]);
    const row = (name: string, date: string, difficulty: string) =>
      sheet.addRow([
        'Toyota',
        '22 GR86',
        'Tuner A',
        name,
        'RWD',
        '300 hp',
        '1200 kg',
        'Race',
        'Sport',
        date,
        '123456789',
        difficulty,
      ]);
    row('Complete', '20/08/2026', 'Medium-Easy');
    row('No difficulty', '20/08/2026', '');
    row('No date', '', 'Easy');
    const source = SourceDef.parse({
      id: 'forza-paddock',
      name: 'Forza Paddock Tune Recommendations',
      kind: 'google-xlsx',
      url: 'https://docs.google.com/spreadsheets/d/test',
      docId: 'test',
      fetcher: 'google-xlsx',
      adapter: 'forza-paddock',
      tabs: [{ id: 'workbook', role: 'tunes', sheet: '*' }],
      permission: 'granted',
      active: true,
      weight: 1,
    });
    const bytes = Buffer.from(await workbook.xlsx.writeBuffer());

    const out = await forzaPaddock.parse({
      source,
      tabs: { workbook: { kind: 'workbook', bytes } },
    });

    expect(out.tunes).toHaveLength(1);
    expect(out.tunes[0]).toMatchObject({
      name: 'Complete',
      difficulty: 'Medium-Easy',
      createdAt: '2026-08-20',
    });
  });
});

describe('LogikJ playlist tabs', () => {
  it('reads the kind and name of an event', () => {
    expect(
      parseEventCell('Seasonal Championship (Street) - Ford Runner\nReward: 1994 Ford'),
    ).toEqual({ kind: 'championship', name: 'Ford Runner', surfaceText: 'Street' });
    expect(parseEventCell('Weekly Challenge: Thriller of Autumn')).toEqual({
      kind: 'weekly-challenge',
      name: 'Thriller of Autumn',
    });
  });
  it('splits targets, rules and notes off the name', () => {
    expect(parseEventCell('Speed Trap - Akihabara - 140mph\nTip: from the south')).toEqual({
      kind: 'speed-trap',
      name: 'Akihabara',
      target: '140mph',
    });
    expect(
      parseEventCell('Seasonal Championship (Road Sprint) - Urban Legend - Rarity: Legendary'),
    ).toEqual({
      kind: 'championship',
      name: 'Urban Legend',
      surfaceText: 'Road Sprint',
      rule: 'Rarity: Legendary',
    });
    expect(parseEventCell('Danger Sign - Alpine Heights (offroad)').name).toBe('Alpine Heights');
    // No name yet: the kind and surface stand in for it.
    expect(parseEventCell('Seasonal Championship (Street) - \nReward:  ').name).toBe(
      'Seasonal Championship (Street)',
    );
  });
  it('writes restrictions the way forza.net does (ADR-0027)', () => {
    expect(officialClass('Modern Rally - Class B')).toBe('Modern Rally - B Class');
    expect(officialClass('Super GT - S1 class')).toBe('Super GT - S1 Class');
    expect(officialClass("90's Retro Muscle - B Class")).toBe('1990s Retro Muscle - B Class');
    expect(officialClass('Country: UK (A Class)')).toBe('UK - A Class');
    expect(
      toOfficialRequirement('championship', 'Ford - Class B\n\nRiver Descent, Festival Chase'),
    ).toBe('Ford - B Class');
    expect(
      toOfficialRequirement('weekly-challenge', '1989 Nissan S-Cargo\n\nStreet Racing\nPhoto'),
    ).toBe('1989 Nissan S-Cargo; Street Racing; Photo');
    expect(
      toOfficialRequirement('drift-zone', '2013 Cadillac XTS Limousine - S1 Class\n110,000 points'),
    ).toBe('2013 Cadillac XTS Limousine - S1 Class - 110,000 points');
    expect(
      toOfficialRequirement('speed-trap', '1991 Toyota Sera - Class B', { target: '140mph' }),
    ).toBe('1991 Toyota Sera - B Class - 140mph');
    expect(
      toOfficialRequirement('championship', 'Class S2\n\nTokyo Railway Sprint', {
        rule: 'Rarity: Legendary',
      }),
    ).toBe('Rarity: Legendary - S2 Class');
    expect(toOfficialRequirement('championship', '')).toBe('');
  });
});

describe("Noa Miyako's weekly tab", () => {
  it('reads Chinese makes and odd orders', () => {
    expect(parseZhCar('2005 斯巴鲁 IMPREZA WRX STI')).toMatchObject({
      text: '2005 Subaru IMPREZA WRX STI',
      year: 2005,
      make: 'Subaru',
    });
    expect(parseZhCar('丰田 Sera 1991')?.text).toBe('1991 Toyota Sera');
    expect(parseZhCar('拥有并驾驶 2554 AMG Transport Dynamics M12S Warthog CST')?.year).toBe(2554);
  });
  it('keeps rows with a tuner and share code, under the right week', () => {
    const row = (cells: Record<number, string>) =>
      Array.from({ length: 16 }, (_, i) => cells[i] ?? '');
    const picks = parseNoaSeasonTab(
      [
        row({ 2: '系列赛7 城市生活 秋季', 10: '11月12日至11月19日' }),
        row({ 0: '活动类型', 2: '活动名称' }),
        row({
          0: '季节锦标赛',
          2: '福特飞驰',
          4: '1968 福特 Mustang GT 2+2 Fastback',
          8: '车展购入 调校师: Noa Miyako 调校代码: 447977636',
        }),
        row({ 0: '每日挑战', 2: '每日挑战一', 4: '达成 1次 桶滚技术' }),
      ],
      'weekly',
    );
    expect(picks).toHaveLength(1);
    expect(picks[0]).toMatchObject({
      series: 7,
      season: 'autumn',
      kind: 'championship',
      tuner: 'Noa Miyako',
      shareCode: '447977636',
    });
  });
});

describe('placing picks on events', () => {
  const event = (id: string, type: string, name: string, carIds?: string[]) =>
    ({
      id,
      seasonId: 's07-autumn',
      type,
      name,
      requirement: { carIds },
    }) as unknown as PlaylistEvent;
  const pick = (kind: 'championship' | 'trial', eventName: string, carId: string) => ({
    sourceId: 'noa-miyako',
    carId,
    pick: {
      tab: 't',
      row: 1,
      series: 7,
      season: 'autumn' as const,
      kind,
      eventName,
      car: { text: '' },
    },
  });
  const events = [
    event('a', 'Championship', 'Blood Gulch & Gears', ['warthog']),
    event('b', 'Championship', 'Ford Runner', ['mustang', 'escort']),
    event('c', 'Horizon Life - The Trial', 'Red vs. Blue', ['impreza']),
  ];

  it('uses the eligible cars to tell events of the same kind apart', () => {
    const { placed } = placeEventPicks(
      [pick('championship', '福特飞驰', 'mustang')],
      events,
      new Map(),
    );
    expect(placed.map((p) => p.eventId)).toEqual(['b']);
  });
  it('trusts the sheet when the week has a single event of that kind', () => {
    const { placed } = placeEventPicks([pick('trial', 'Red vs Blue', 'evo')], events, new Map());
    expect(placed.map((p) => p.eventId)).toEqual(['c']);
  });
  it('leaves a pick out when no event fits', () => {
    const { unplaced } = placeEventPicks([pick('championship', 'x', 'ferrari')], events, new Map());
    expect(unplaced).toHaveLength(1);
  });
});
