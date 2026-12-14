import { describe, expect, it } from 'vitest';
import { emptyOutput, type RawMirrorTab } from '../adapters/types';
import type { SourceDef } from '../schema/source';
import { buildMirrors, mirrorTranslator, optOutMatcher, type MirrorContext } from './mirrors';

const memory = {
  加速很快: { 'pt-br': 'Acelera muito.', en: 'Very quick acceleration.' },
  'S{n}赛季加强 {text}': { 'pt-br': 'Reforçada na S{n}. {text}', en: 'Buffed in S{n}. {text}' },
  '车展购入 调校师: {tuner} 调校代码: {code}': {
    'pt-br': 'Comprado na concessionária · tunador: {tuner} · código: {code}',
    en: 'Bought at the Autoshow · tuner: {tuner} · code: {code}',
  },
};
const tracks = { 白川: 'Shirakawa' };

describe('mirrorTranslator', () => {
  const translate = mirrorTranslator(memory, tracks);

  it('keeps text without Chinese as written', () => {
    expect(translate('C Road Purist')).toBe('C Road Purist');
    expect(translate('')).toBe('');
  });

  it('uses the memory and writes quoted lap times out', () => {
    expect(translate('加速很快')).toEqual({
      'pt-br': 'Acelera muito.',
      en: 'Very quick acceleration.',
    });
    expect(translate('白川1:04.3')).toEqual({
      'pt-br': 'Shirakawa 1:04.3',
      en: 'Shirakawa 1:04.3',
    });
  });

  it('fills templates', () => {
    expect(translate('车展购入 调校师: Tuner A 调校代码: 123456789')).toEqual({
      'pt-br': 'Comprado na concessionária · tunador: Tuner A · código: 123456789',
      en: 'Bought at the Autoshow · tuner: Tuner A · code: 123456789',
    });
  });

  it('translates the text placeholder of a template in turn', () => {
    expect(translate('S8赛季加强 白川1:00.6 加速很快')).toEqual({
      'pt-br': 'Reforçada na S8. Shirakawa 1:00.6 · Acelera muito.',
      en: 'Buffed in S8. Shirakawa 1:00.6 · Very quick acceleration.',
    });
    expect(translate('S8赛季加强 弯速很快')).toBeUndefined();
  });

  it('fills a template after taking the lap time out', () => {
    expect(translate('白川1:04.3 S8赛季加强 加速很快')).toEqual({
      'pt-br': 'Shirakawa 1:04.3 · Reforçada na S8. Acelera muito.',
      en: 'Shirakawa 1:04.3 · Buffed in S8. Very quick acceleration.',
    });
  });

  it('returns undefined for Chinese the memory lacks', () => {
    expect(translate('弯速很快')).toBeUndefined();
  });
});

describe('optOutMatcher', () => {
  const matches = optOutMatcher({ 'Tuner Gone': '2026-12-01' }, { 'TG Variant': 'Tuner Gone' });

  it('matches whole names and known variants, not parts of other names', () => {
    expect(matches('Tuner Gone')).toBe(true);
    expect(matches('tune by tuner gone')).toBe(true);
    expect(matches('TG Variant')).toBe(true);
    expect(matches('Tuner Gonezo')).toBe(false);
    expect(matches('Tuner A')).toBe(false);
    expect(matches("Tuner Gone's tune list")).toBe(true);
  });

  it('matches names written in Chinese, and never matches everything', () => {
    const zh = optOutMatcher({ 眠眠的牛奶铺: 'x' }, {});
    expect(zh('哔哩哔哩 眠眠的牛奶铺')).toBe(true);
    expect(zh('稳定好开')).toBe(false);
    // A Chinese variant of an opted-out Latin name: the variant matches, other Chinese does not.
    const variant = optOutMatcher({ 'MSR Mian': 'x' }, { 眠眠的牛奶铺: 'MSR Mian' });
    expect(variant('眠眠的牛奶铺')).toBe(true);
    expect(variant('MSR_Mian')).toBe(true);
    expect(variant('加速很快！')).toBe(false);
  });

  it('pulls in the canonical name and the other variants of an opted-out variant', () => {
    const m = optOutMatcher(
      { 'TG Variant': 'x' },
      { 'TG Variant': 'Tuner Gone', 'T Gone': 'Tuner Gone' },
    );
    expect(m('Tuner Gone')).toBe(true);
    expect(m('T Gone')).toBe(true);
  });
});

const source = {
  id: 'sample',
  name: 'Sample sheet',
  url: 'https://docs.google.com/spreadsheets/d/x',
  ownerTuner: 'Owner',
} as unknown as SourceDef;

const tab: RawMirrorTab = {
  id: 'list',
  name: 'Tune List',
  url: 'https://docs.google.com/spreadsheets/d/x/edit#gid=1',
  columns: ['Car', 'Tuner', 'Notes'],
  tunerColumns: [1],
  carColumn: 0,
  rowPerTune: true,
  rows: [
    { cells: ['A class'], heading: true },
    { row: 3, cells: ['2020 Car One', 'Tuner A', '加速很快'], car: { text: '2020 Car One' } },
    { row: 4, cells: ['2021 Car Two', 'Tuner Gone', 'ok'], car: { text: '2021 Car Two' } },
    { row: 5, cells: ['2022 Car Three', 'Tuner B', '弯速很快 thanks Tuner Gone'] },
  ],
};

const context = (untranslated: string[] = []): MirrorContext => ({
  translations: memory,
  trackAliases: tracks,
  labels: {
    Car: { 'pt-br': 'Carro', en: 'Car' },
    'Tune List': { 'pt-br': 'Tunes', en: 'Tune List' },
  },
  optOut: { 'Tuner Gone': '2026-12-01' },
  tunerAliases: {},
  resolveCar: (car) => (car.text === '2020 Car One' ? 'car-one' : undefined),
  tunerId: (name) => (name === 'Tuner A' ? 'tuner-a' : undefined),
  untranslated: (_, text) => untranslated.push(text),
});

describe('buildMirrors', () => {
  it('translates, links, drops opted-out tuners and counts hidden cells', () => {
    const hidden: string[] = [];
    const [mirror] = buildMirrors(
      [{ source, output: { ...emptyOutput(), mirror: { language: 'zh', tabs: [tab] } } }],
      context(hidden),
    );
    expect(mirror).toMatchObject({ sourceId: 'sample', author: 'Owner', url: source.url });
    const [built] = mirror!.tabs;
    expect(built).toMatchObject({
      id: 'list',
      title: { 'pt-br': 'Tunes', en: 'Tune List' },
      kind: 'table',
      columns: [{ 'pt-br': 'Carro', en: 'Car' }, 'Tuner', 'Notes'],
      carColumn: 0,
      untranslated: 0,
    });
    // The row of the tuner who opted out is gone; a note naming them is blanked.
    expect(built!.rows.map((r) => r.cells[0])).toEqual([
      'A class',
      '2020 Car One',
      '2022 Car Three',
    ]);
    expect(built!.rows[0]).toMatchObject({ heading: true });
    expect(built!.rows[1]).toMatchObject({
      row: 3,
      carId: 'car-one',
      tunerIds: { '1': 'tuner-a' },
      cells: [
        '2020 Car One',
        'Tuner A',
        { 'pt-br': 'Acelera muito.', en: 'Very quick acceleration.' },
      ],
    });
    expect(built!.rows[2]!.cells[2]).toBe('');
    expect(hidden).toEqual([]);
  });

  it('removes the line of an opted-out tuner, code included, from a row with several tunes', () => {
    const several: RawMirrorTab = {
      id: 'list',
      name: 'List',
      columns: ['Car', 'Creator', 'Share Code', 'Info'],
      tunerColumns: [1],
      tuneColumns: [2],
      rows: [
        { cells: ['2020 Car One', 'Tuner A\nTuner Gone', '111 111 111\n222 222 222', 'a\nb'] },
        { cells: ['2021 Car Two', 'Tuner Gone', '333 333 333', 'note'] },
        { cells: ['2022 Car Three', 'Tuner B', '444 444 444', ''] },
      ],
    };
    const [m] = buildMirrors(
      [{ source, output: { ...emptyOutput(), mirror: { tabs: [several] } } }],
      context([]),
    );
    // Line 2 goes from the creator and the code, not from other columns; a row whose only tune
    // was the opted-out one goes.
    expect(m!.tabs[0]!.rows.map((r) => r.cells)).toEqual([
      ['2020 Car One', 'Tuner A', '111 111 111', 'a\nb'],
      ['2022 Car Three', 'Tuner B', '444 444 444', ''],
    ]);
  });

  it('moves a block label down when the first row of the block is dropped', () => {
    const blocks: RawMirrorTab = {
      id: 'week',
      name: 'Week',
      columns: ['Event', 'Car', 'Tuner'],
      tunerColumns: [2],
      blockColumns: [0],
      rowPerTune: true,
      rows: [
        { cells: ['Event A', 'Car 1', 'Tuner A'] },
        { cells: ['Event B', 'Car 2', 'Tuner Gone'] },
        { cells: ['', 'Car 3', 'Tuner B'] },
      ],
    };
    const [m] = buildMirrors(
      [{ source, output: { ...emptyOutput(), mirror: { tabs: [blocks] } } }],
      context([]),
    );
    expect(m!.tabs[0]!.rows.map((r) => r.cells[0])).toEqual(['Event A', 'Event B']);
  });

  it('drops every account of a team member who opted out, and hides tab names naming them', () => {
    const intro: RawMirrorTab = {
      id: 'by-tuner-gone',
      name: 'Picks by Tuner Gone',
      kind: 'text',
      columns: [],
      rows: [
        { cells: ['XBOX ID', 'Tuner Gone'], group: 'm1' },
        { cells: ['Bilibili', 'TG Channel', 'https://example.com/tg'], group: 'm1' },
        { cells: ['XBOX ID', 'Tuner A'], group: 'm2' },
      ],
    };
    const [m] = buildMirrors(
      [{ source, output: { ...emptyOutput(), mirror: { tabs: [intro] } } }],
      context([]),
    );
    expect(m!.tabs[0]).toMatchObject({
      id: 'tab-1',
      name: '',
      title: { 'pt-br': 'Aba 1', en: 'Tab 1' },
      rows: [{ cells: ['XBOX ID', 'Tuner A'] }],
    });
  });

  it('has no mirror for a table whose own author opted out', () => {
    const own = { ...source, ownerTuner: 'Tuner Gone' };
    const out = buildMirrors(
      [{ source: own, output: { ...emptyOutput(), mirror: { tabs: [tab] } } }],
      context([]),
    );
    expect(out).toEqual([]);
  });

  it('shows a source written in English as written, Japanese names included', () => {
    const named: RawMirrorTab = {
      id: 'fh6',
      name: 'FH6',
      columns: ['Design'],
      rows: [{ cells: ['大 神 OKAMI'] }],
    };
    const missing: string[] = [];
    const [m] = buildMirrors(
      [{ source, output: { ...emptyOutput(), mirror: { tabs: [named] } } }],
      context(missing),
    );
    expect(m!.tabs[0]!.rows[0]!.cells).toEqual(['大 神 OKAMI']);
    expect(missing).toEqual([]);
  });

  it('hides untranslated Chinese and lists it for review', () => {
    const hidden: string[] = [];
    const withChinese: RawMirrorTab = {
      ...tab,
      rows: [{ cells: ['2020 Car One', 'Tuner A', '弯速很快'] }],
    };
    const [mirror] = buildMirrors(
      [{ source, output: { ...emptyOutput(), mirror: { language: 'zh', tabs: [withChinese] } } }],
      context(hidden),
    );
    expect(mirror!.tabs[0]!.rows[0]!.cells[2]).toBe('');
    expect(mirror!.tabs[0]!.untranslated).toBe(1);
    expect(hidden).toEqual(['弯速很快']);
  });

  it('skips sources without tables', () => {
    expect(buildMirrors([{ source, output: emptyOutput() }], context())).toEqual([]);
  });
});
