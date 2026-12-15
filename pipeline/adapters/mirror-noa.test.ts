/**
 * Mirror of Noa Miyako's workbook (ADR-0037): the committed fixture for the class and news tabs,
 * hand-made rows for the intro and the weekly tab (the fixture does not have them), and a
 * hand-encoded QQ bundle for the cell links and the tabs the adapter cannot read. No network.
 */
import { deflateSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import type { Table } from '../lib/table';
import { fixtureOutput } from '../testing';
import { decodeCellLinks, makeOf, mirrorNoaIntro, mirrorNoaWorkbook } from './noa-miyako';
import { englishMakes, mirrorNoaSeason } from './noa-season';

const out = await fixtureOutput('noa-miyako');
const tabs = out.mirror?.tabs ?? [];
const tab = (name: string) => tabs.find((t) => t.name === name)!;

describe('noa-miyako mirror (fixture)', () => {
  it('lists the tabs in the workbook order, each with its QQ link', () => {
    expect(tabs.map((t) => [t.id, t.name])).toEqual([
      ['wo9pik', '新车调校速递'],
      ['9gvd1k', '老车调校更新'],
      ['hyckqg', 'R 998公路'],
      ['cub4i9', 'S1 800泥地'],
      ['jkbmtz', 'C 500公路'],
    ]);
    for (const t of tabs)
      expect(t.url).toMatch(new RegExp(`^https://docs\\.qq\\.com/sheet/\\w+\\?tab=${t.id}$`));
  });

  it('skips the tabs the sample lacks without warnings', () =>
    expect(out.warnings.filter((w) => w.startsWith('mirror:'))).toEqual([]));

  const r = tab('R 998公路');
  const tier = r.columns.indexOf('竞争力');

  it('keeps every row in order, the 未知 rows and the continuation rows included', () => {
    const rows = r.rows.map((row) => row.row!);
    expect(rows).toEqual([...rows].sort((a, b) => a - b));
    expect(r.rows.filter((row) => row.cells[tier] === '未知').length).toBeGreaterThan(0);
    const continuation = r.rows.filter((row) => !row.cells[tier] && !row.car);
    expect(continuation.length).toBeGreaterThan(0);
    expect(continuation.every((row) => r.tunerColumns!.some((c) => row.cells[c]))).toBe(true);
  });

  it('writes the make in English only', () => {
    const make = r.columns.indexOf('制造商 Manufacturer');
    expect(r.rows.some((row) => row.cells[make] === 'Lotus')).toBe(true);
    expect(r.rows.every((row) => !/\p{Script=Han}/u.test(row.cells[make] ?? ''))).toBe(true);
  });

  it('marks both tuner columns, the second one untitled', () => {
    expect(r.tunerColumns).toHaveLength(2);
    const [first, second] = r.tunerColumns!;
    expect(r.columns[first!]).toBe('调校师 Tuner');
    expect([second, r.columns[second!]]).toEqual([first! + 1, '']);
    const named = new Set(r.rows.flatMap((row) => r.tunerColumns!.map((c) => row.cells[c])));
    named.delete('');
    const tuners = new Set(out.meta.filter((m) => m.tab === 'r-road').flatMap((m) => m.tuners));
    expect(named).toEqual(tuners);
  });

  it('gives each car row the car the meta parser reads', () => {
    expect(r.columns[r.carColumn!]).toBe('车辆型号 Model');
    const cars = r.rows.filter((row) => row.car);
    expect(cars.length).toBeGreaterThan(10);
    for (const row of cars) {
      const meta = out.meta.find((m) => m.tab === 'r-road' && m.row === row.row);
      expect(row.car).toEqual(meta?.car);
      expect(row.cells[r.carColumn!]).toBe(row.car!.text);
    }
  });

  it('mirrors the news tabs with their title row, car and tuner columns', () => {
    const news = tab('新车调校速递');
    expect(news.rows[0]).toMatchObject({ row: 1, heading: true });
    expect(news.columns[news.carColumn!]).toBe('车辆型号 Model');
    expect(news.tunerColumns?.map((c) => news.columns[c])).toEqual(['调校师 Tuner', '']);
    expect(news.rows.find((row) => row.car)?.car).toEqual({
      text: '1996 Nissan NISMO 400R',
      make: 'Nissan',
    });
    const updates = tab('老车调校更新');
    expect(updates.columns).toContain('日期');
  });
});

describe('englishMakes', () => {
  it.each([
    ['2018 保时捷 Cayenne Turbo', '2018 Porsche Cayenne Turbo'],
    ['玛莎拉蒂 MC20', 'Maserati MC20'],
    ['拥有并驾驶 2024 日产 Z Nismo', '拥有并驾驶 2024 Nissan Z Nismo'],
    ['2017 福特 Ford Focus RS', '2017 Ford Focus RS'],
    ['2017 梅赛德斯-AMG GT R', '2017 Mercedes-AMG GT R'],
    ['2013 梅赛德斯-奔驰 A 45 AMG', '2013 Mercedes-Benz A 45 AMG'],
    ['2002日产 Silvia SPEC-R', '2002 Nissan Silvia SPEC-R'],
    ['1970 Datsun(达特桑) 510', '1970 Datsun 510'],
    ['1997 漂移方程式 #777 日产240SX', '1997 Formula Drift #777 Nissan 240SX'],
    [
      '在 地平线体育场 拍摄一张任意 斯巴鲁 车辆照片',
      '在 地平线体育场 拍摄一张任意 Subaru 车辆照片',
    ],
  ])('%s → %s', (text, english) => expect(englishMakes(text)).toBe(english));

  it('leaves event names that pun on a make alone', () => {
    expect(englishMakes('音速奔驰')).toBe('音速奔驰');
  });

  it('keeps only the English make when the Chinese one has a dash or a dot', () => {
    expect(makeOf('Mercedes-Benz 梅赛德斯-奔驰')).toBe('Mercedes-Benz');
    expect(makeOf('Mercedes-AMG 梅赛德斯-AMG')).toBe('Mercedes-AMG');
    expect(makeOf('Alfa Romeo 阿尔法·罗密欧')).toBe('Alfa Romeo');
    expect(makeOf('Austin-Healey 奥斯汀-希利')).toBe('Austin-Healey');
    expect(makeOf('Toyota 丰田')).toBe('Toyota');
    expect(makeOf('丰田 Toyota')).toBe('Toyota');
    expect(englishMakes('#斯巴鲁游乐')).toBe('#斯巴鲁游乐');
    expect(englishMakes('Holden Torana')).toBe('Holden Torana');
  });
});

/** A row of `width` cells with text at the given columns. */
const at = (width: number, cells: Record<number, string>): string[] =>
  Array.from({ length: width }, (_, c) => cells[c] ?? '');
const SEASON_HEADER = {
  0: '活动类型',
  2: '活动名称',
  4: '车辆/条件/要求',
  8: '补充/说明',
  14: '分数',
  15: '任务奖励',
};

describe('mirrorNoaSeason', () => {
  const row = (cells: Record<number, string>) => at(24, cells);
  const rows: Table = [
    row({
      2: '系列赛8 地平线节日 秋季',
      10: '12月10日至12月17日',
      17: '本调校表编辑与维护人员信息',
      18: 'XBOX ID',
      20: 'Member A',
    }),
    row({}),
    row({
      2: '系列赛进度奖励',
      5: '60分',
      6: '1991 马自达 TRMNL Racing RX-7',
      10: '120分',
      11: '1993 保时捷 911 Turbo S Leichtbau',
      18: '哔哩哔哩',
      20: 'Member A',
      22: '主页链接',
    }),
    row({ 6: '播放列表游玩清单' }),
    row({
      11: '如需反馈问题、提交建议，欢迎加入 QQ 调校交流群：123',
      18: '小黑盒',
      20: 'Member A',
    }),
    row(SEASON_HEADER),
    row({
      0: '终极考验',
      2: '多用技术',
      4: '2018 保时捷 Cayenne Turbo',
      8: '车展购入 调校师: Tuner A 调校代码: 123456789',
      15: '玛莎拉蒂 MC20',
    }),
    row({
      2: '挑战二',
      4: '完成任意 1场 街头竞速赛',
      8: '完成任意 1场 街头竞速赛',
      15: '5,000点数',
    }),
    // An older week: the team list starts at column 13, above the header row.
    row({
      0: '系列赛1 欢迎来到日本 秋季',
      8: '5月29 至 6月5日',
      13: '本调校表编辑与维护人员信息',
      14: 'XBOX ID',
      16: 'Member B',
    }),
    row({
      0: '季节进度奖励',
      3: '15分',
      4: '2011 福特 F-150 SVT Raptor',
      8: '30分',
      9: '2017 梅赛德斯-AMG GT R',
      14: '小黑盒',
      16: 'Member B',
    }),
    row({ 14: '哔哩哔哩', 16: 'Member B' }),
    row(SEASON_HEADER),
    row({
      0: '季节锦标赛',
      2: '运动日',
      4: '2020 丰田 GR Supra',
      8: '车展购入 调校师: Tuner B 调校代码: 987654321',
      15: '日产 Z Nismo',
    }),
  ];

  it('keeps the left table: weeks as headings, progress rewards as points → car rows', () => {
    const blank = ['', '', '', '', '', ''];
    const cells = (values: Record<number, string>) => blank.map((_, i) => values[i] ?? '');
    expect(mirrorNoaSeason(rows)).toEqual({
      columns: ['活动类型', '活动名称', '车辆/条件/要求', '补充/说明', '分数', '任务奖励'],
      carColumn: 2,
      rows: [
        { row: 1, cells: ['系列赛8 地平线节日 秋季', '12月10日至12月17日'], heading: true },
        {
          row: 3,
          cells: cells({ 0: '系列赛进度奖励', 4: '60分', 5: '1991 Mazda TRMNL Racing RX-7' }),
        },
        { row: 3, cells: cells({ 4: '120分', 5: '1993 Porsche 911 Turbo S Leichtbau' }) },
        { row: 4, cells: cells({ 2: '播放列表游玩清单' }) },
        { row: 5, cells: cells({ 3: '如需反馈问题、提交建议，欢迎加入 QQ 调校交流群：123' }) },
        {
          row: 7,
          cells: [
            '终极考验',
            '多用技术',
            '2018 Porsche Cayenne Turbo',
            '车展购入 调校师: Tuner A 调校代码: 123456789',
            '',
            'Maserati MC20',
          ],
          car: { text: '2018 Porsche Cayenne Turbo', year: 2018, make: 'Porsche' },
        },
        {
          row: 8,
          cells: cells({
            1: '挑战二',
            2: '完成任意 1场 街头竞速赛',
            3: '完成任意 1场 街头竞速赛',
            5: '5,000点数',
          }),
        },
        { row: 9, cells: ['系列赛1 欢迎来到日本 秋季', '5月29 至 6月5日'], heading: true },
        {
          row: 10,
          cells: cells({ 0: '季节进度奖励', 4: '15分', 5: '2011 Ford F-150 SVT Raptor' }),
        },
        { row: 10, cells: cells({ 4: '30分', 5: '2017 Mercedes-AMG GT R' }) },
        {
          row: 13,
          cells: [
            '季节锦标赛',
            '运动日',
            '2020 Toyota GR Supra',
            '车展购入 调校师: Tuner B 调校代码: 987654321',
            '',
            'Nissan Z Nismo',
          ],
          car: { text: '2020 Toyota GR Supra', year: 2020, make: 'Toyota' },
        },
      ],
    });
  });

  it('throws on a layout without its header row (the workbook mirror then skips the tab)', () =>
    expect(() => mirrorNoaSeason([['something else']])).toThrow(/活动类型/));
});

describe('mirrorNoaIntro', () => {
  const row = (cells: Record<number, string>) => at(18, cells);
  const rows: Table = [
    row({ 0: '地平线6线上车辆调校推荐', 8: '本调校表编辑与维护人员信息' }),
    row({ 0: '第一段', 8: 'XBOX ID', 10: 'Member A', 13: 'XBOX ID', 15: 'Member B' }),
    row({
      8: '哔哩哔哩',
      10: 'Channel A',
      12: '主页链接',
      13: '哔哩哔哩',
      15: 'Channel B',
      17: '主页链接',
    }),
    row({ 0: '第二段', 8: '小黑盒', 13: '小黑盒', 15: 'Box B', 17: '主页链接' }),
    row({ 2: '快速跳转入口点击对应颜色', 8: 'XBOX ID', 10: 'Member C' }),
    row({ 1: '公路', 3: '泥地' }),
    row({ 1: 'C 500', 3: '季节赛调校 每周更新' }),
    row({ 1: '优质调校推荐或投稿 请点击加群 123' }),
    row({ 0: '结束语' }),
  ];
  const links: Record<string, string> = {
    '2:12': 'https://example.com/a',
    '2:17': 'https://example.com/b',
    '6:1': 'tab001',
    '6:3': 'tab002',
    '7:1': 'https://example.com/group',
  };

  it('reads title, paragraphs, team (with profile links) and closing text; drops the buttons', () =>
    expect(mirrorNoaIntro(rows, (r, c) => links[`${r}:${c}`])).toEqual([
      { row: 1, cells: ['地平线6线上车辆调校推荐'], heading: true },
      { row: 2, cells: ['第一段'] },
      { row: 4, cells: ['第二段'] },
      { row: 1, cells: ['本调校表编辑与维护人员信息'], heading: true },
      { row: 2, cells: ['XBOX ID', 'Member A'], group: 'member-1' },
      { row: 3, cells: ['哔哩哔哩', 'Channel A', 'https://example.com/a'], group: 'member-1' },
      { row: 2, cells: ['XBOX ID', 'Member B'], group: 'member-2' },
      { row: 3, cells: ['哔哩哔哩', 'Channel B', 'https://example.com/b'], group: 'member-2' },
      { row: 4, cells: ['小黑盒', 'Box B'], group: 'member-2' },
      { row: 5, cells: ['XBOX ID', 'Member C'], group: 'member-3' },
      { row: 8, cells: ['优质调校推荐或投稿 请点击加群 123', 'https://example.com/group'] },
      { row: 9, cells: ['结束语'] },
    ]));
});

// --- A hand-encoded QQ bundle (format in lib/qq-sheet.ts) ---------------------------------------

const varint = (n: number): number[] => {
  const bytes: number[] = [];
  for (; n > 127; n = Math.floor(n / 128)) bytes.push((n % 128) | 128);
  return [...bytes, n];
};
const field = (no: number, value: number | string | Buffer): Buffer => {
  if (typeof value === 'number') return Buffer.from([...varint(no * 8), ...varint(value)]);
  const bytes = typeof value === 'string' ? Buffer.from(value, 'utf8') : value;
  return Buffer.concat([Buffer.from([...varint(no * 8 + 2), ...varint(bytes.length)]), bytes]);
};
const msg = (...fields: Buffer[]) => Buffer.concat(fields);

/** A related_sheet blob: plain strings, plus rich cells for the ones with a link. */
function blob(grid: Table, links: Record<string, string> = {}): string {
  const plain: Buffer[] = [];
  const rich: Buffer[] = [];
  const cells: Buffer[] = [];
  grid.forEach((row, r) =>
    row.forEach((text, c) => {
      if (!text) return;
      const link = links[`${r}:${c}`];
      const pool = link ? rich : plain;
      pool.push(
        link
          ? msg(
              field(
                3,
                msg(field(3, msg(field(1, text))), field(7, msg(field(11, msg(field(1, link)))))),
              ),
            )
          : msg(field(1, text)),
      );
      const value = msg(field(1, link ? 6 : 4), field(2, msg(field(1, pool.length - 1))));
      cells.push(msg(field(1, r), field(2, c), field(3, value)));
    }),
  );
  const pools = msg(...plain.map((p) => field(1, p)), ...rich.map((p) => field(2, p)));
  const body = msg(field(5, pools), ...cells.map((c) => field(6, c)));
  return deflateSync(msg(field(1, msg(field(5, msg(field(1, 18), field(19, body))))))).toString(
    'base64',
  );
}
const sheet = (id: string, name: string, grid: Table, links?: Record<string, string>) => ({
  id,
  name,
  rows: grid.length,
  cols: 20,
  relatedSheet: [blob(grid, links)],
});

describe('mirrorNoaWorkbook (hand-encoded bundle)', () => {
  const intro: Table = [
    ['地平线6线上车辆调校推荐', '', '本调校表编辑与维护人员信息'],
    ['', '', 'XBOX ID', 'Member A'],
    ['', '', '哔哩哔哩', 'Channel A', '主页链接'],
    ['C 500'],
  ];
  const introLinks = { '2:4': 'https://example.com/a', '3:0': 'bbb222' };
  const classTab: Table = [
    ['B 600 公路街头 Road Street'],
    [
      '竞争力',
      '制造商 Manufacturer',
      '车辆型号 Model',
      '驱动',
      '难度',
      '轮胎',
      '定位',
      '调校师 Tuner',
      '',
      '备注',
      '获取方式',
    ],
    [
      'T1',
      'Toyota 丰田',
      '2003 Toyota Celica',
      'AWD',
      '简单',
      '拉力胎',
      '全能',
      'Tuner A',
      'Tuner B',
      '白川 1:05.7',
      '车展',
    ],
    ['', '', '', '', '', '', '', 'Tuner C'],
    [
      '未知',
      'Mazda 马自达',
      '1994 Mazda MX-5 Miata',
      'RWD',
      '非常困难',
      '漂移胎',
      '动力',
      'Tuner D',
      '',
      '',
      '改装车辆',
    ],
  ];
  const bundle = {
    sheets: [
      sheet('aaa111', '引言', intro, introLinks),
      sheet('bbb222', 'B 600公路', classTab),
      sheet('ccc333', 'Notes', [['hello']]),
      sheet('ddd444', 'A 700公路', [['no header here']]),
    ],
  };
  const source = { id: 'noa-miyako', url: 'https://docs.qq.com/sheet/SAMPLE' };
  const mirror = mirrorNoaWorkbook(bundle, source);

  it('reads the link target of each linked cell (web address or tab id)', () =>
    expect(decodeCellLinks(bundle.sheets[0]!.relatedSheet)).toEqual(
      new Map(Object.entries(introLinks)),
    ));

  it('skips unknown or unreadable tabs with a warning instead of failing', () => {
    expect(mirror.tabs.map((t) => [t.id, t.url])).toEqual([
      ['aaa111', 'https://docs.qq.com/sheet/SAMPLE?tab=aaa111'],
      ['bbb222', 'https://docs.qq.com/sheet/SAMPLE?tab=bbb222'],
    ]);
    expect(mirror.warnings).toHaveLength(2);
    expect(mirror.warnings[0]).toMatch(/"Notes".*does not know/);
    expect(mirror.warnings[1]).toMatch(/"A 700公路" left out/);
  });

  it('mirrors the intro as text with the profile link', () =>
    expect(mirror.tabs[0]).toMatchObject({
      kind: 'text',
      rows: [
        { row: 1, cells: ['地平线6线上车辆调校推荐'], heading: true },
        { row: 1, cells: ['本调校表编辑与维护人员信息'], heading: true },
        { row: 2, cells: ['XBOX ID', 'Member A'] },
        { row: 3, cells: ['哔哩哔哩', 'Channel A', 'https://example.com/a'] },
      ],
    }));

  it('keeps a 未知 car with its car and the continuation row', () =>
    expect(mirror.tabs[1]).toMatchObject({
      tunerColumns: [7, 8],
      carColumn: 2,
      rows: [
        {
          row: 3,
          cells: [
            'T1',
            'Toyota',
            '2003 Toyota Celica',
            'AWD',
            '简单',
            '拉力胎',
            '全能',
            'Tuner A',
            'Tuner B',
            '白川 1:05.7',
            '车展',
          ],
          car: { text: '2003 Toyota Celica', make: 'Toyota' },
        },
        { row: 4, cells: ['', '', '', '', '', '', '', 'Tuner C', '', '', ''] },
        {
          row: 5,
          cells: [
            '未知',
            'Mazda',
            '1994 Mazda MX-5 Miata',
            'RWD',
            '非常困难',
            '漂移胎',
            '动力',
            'Tuner D',
            '',
            '',
            '改装车辆',
          ],
          car: { text: '1994 Mazda MX-5 Miata', make: 'Mazda' },
        },
      ],
    }));
});
