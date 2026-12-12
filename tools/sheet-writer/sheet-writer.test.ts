import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

// The Apps Script web app of ADR-0033, run offline against small in-memory
// stand-ins for SpreadsheetApp, LockService and ContentService.

const PLACEHOLDER = '__FORZA_PADDOCK_TOKEN__';
const TOKEN = 'test-token-7f3a9c';
const SOURCE = readFileSync(
  join(dirname(fileURLToPath(import.meta.url)), 'sheet-writer.gs'),
  'utf8',
);

const HEADER = [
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
] as const;
type Header = (typeof HEADER)[number];
const col = (name: Header): number => HEADER.indexOf(name) + 1;

type Cell = string | Date;
interface Write {
  row: number;
  col: number;
  value: unknown;
}
interface Result {
  code: string;
  tab: string;
  ok: boolean;
  action?: 'added' | 'updated' | 'unchanged' | 'elsewhere';
  row?: number;
  where?: string;
  error?: string;
}
interface Reply {
  ok: boolean;
  error?: string;
  tabs?: number;
  results?: Result[];
}
interface Output {
  text: string;
  mime: string;
}
interface Script {
  doPost(e: unknown): Output;
  doGet(e?: unknown): Output;
}

const pad = (n: number): string => String(n).padStart(2, '0');

/** What the cell shows; the sheet's locale is pt-BR, so dates are day first. */
function display(cell: Cell): string {
  if (cell instanceof Date) {
    return `${pad(cell.getDate())}/${pad(cell.getMonth() + 1)}/${cell.getFullYear()}`;
  }
  return cell;
}

/** Like Sheets: a leading apostrophe keeps the text and is not shown. */
function stored(value: unknown): Cell {
  if (value instanceof Date) return value;
  if (typeof value !== 'string') throw new Error(`unexpected value ${String(value)}`);
  if (value.startsWith("'")) return value.slice(1);
  if (/^[=+\-@]/.test(value)) throw new Error(`would become a formula: ${value}`);
  return value;
}

class FakeSheet {
  readonly name: string;
  readonly width: number;
  readonly cells: Cell[][];
  readonly writes: Write[] = [];
  readonly inserts: [number, number][] = [];
  reads = 0;
  readOnly = false;
  /** Column whose next writes throw, as a timed-out call or a reject-input rule would. */
  failCol = 0;
  failTimes = 0;

  constructor(name: string, rows: string[][], maxRows = 53, width = 12) {
    this.name = name;
    this.width = width;
    this.cells = Array.from({ length: maxRows }, (_, r) =>
      Array.from({ length: width }, (_, c) => rows[r]?.[c] ?? ''),
    );
  }

  getName(): string {
    return this.name;
  }
  getMaxRows(): number {
    return this.cells.length;
  }
  getMaxColumns(): number {
    return this.width;
  }
  getRange(row: number, column: number, numRows = 1, numCols = 1) {
    return {
      getDisplayValues: (): string[][] => {
        this.reads++;
        return this.cells
          .slice(row - 1, row - 1 + numRows)
          .map((line) => line.slice(column - 1, column - 1 + numCols).map(display));
      },
      setValue: (value: unknown): void => {
        if (this.readOnly) throw new Error('protected');
        if (column === this.failCol && this.failTimes > 0) {
          this.failTimes--;
          throw new Error('Service Spreadsheets timed out');
        }
        if (numRows !== 1 || numCols !== 1) throw new Error('setValue on a multi-cell range');
        const line = this.cells[row - 1];
        if (!line || column < 1 || column > this.width) throw new Error('outside the grid');
        line[column - 1] = stored(value);
        this.writes.push({ row, col: column, value });
      },
    };
  }
  insertRowsAfter(afterRow: number, howMany: number): void {
    this.inserts.push([afterRow, howMany]);
    const fresh = Array.from({ length: howMany }, () => new Array<Cell>(this.width).fill(''));
    this.cells.splice(afterRow, 0, ...fresh);
  }

  /** Display text of a cell, 1-based like the sheet. */
  text(row: number, name: Header): string {
    return display(this.cells[row - 1]?.[col(name) - 1] ?? '');
  }
  displayRow(row: number): string[] {
    return (this.cells[row - 1] ?? []).map(display);
  }
}

class FakeLock {
  readonly waits: number[] = [];
  releases = 0;
  busy = false;
  waitLock(ms: number): void {
    this.waits.push(ms);
    if (this.busy) throw new Error('Lock timeout');
  }
  releaseLock(): void {
    this.releases++;
  }
}

const ContentService = {
  MimeType: { JSON: 'application/json' },
  createTextOutput(text: string) {
    const out = {
      text,
      mime: '',
      setMimeType(mime: string) {
        out.mime = mime;
        return out;
      },
    };
    return out;
  },
};

/** The owner's real tab layout: title, description, counters, header, then data. */
function paddockTab(name: string, data: string[][] = [], maxRows = 53): FakeSheet {
  return new FakeSheet(
    name,
    [
      ['Forza Paddock Tune Recommendations'],
      ['Tunes picked and reviewed by the Forza Paddock'],
      ['Tunes: 2', '', 'Easy: 1', '', 'Hard: 1'],
      [...HEADER],
      ...data,
    ],
    maxRows,
  );
}

const EXISTING = [
  'Cadillac',
  '2016 ATS-V',
  'K1Z Bard',
  'A Road - Allround Meta',
  'AWD',
  '1006 HP',
  '1896 kg',
  'Street',
  'Rally',
  '15/06/2026',
  '445 475 404',
  'Easy',
];

function tune(over: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    tab: 'A 700 - Road',
    manufacturer: 'Nissan',
    model: '2017 GT-R',
    tuner: 'GBR Ozzy',
    tuneName: 'A700 Grip',
    drivetrain: 'AWD',
    power: '612 HP',
    weight: '1752 kg',
    suspension: 'Race',
    tyres: 'Sport',
    date: '2026-06-15',
    code: '179646498',
    ...over,
  };
}

/** Apps Script's own Utilities and the spreadsheet's time zone (absent in the other tests). */
interface Zone {
  timeZone: string;
  Utilities: unknown;
}

function load(sheets: FakeSheet[], token: string | null = TOKEN, zone?: Zone) {
  // Same naive replace the app does when it copies the script for the owner.
  const code = token === null ? SOURCE : SOURCE.replaceAll(PLACEHOLDER, token);
  const lock = new FakeLock();
  const SpreadsheetApp = {
    getActive: () => ({
      getSheets: () => sheets,
      getSheetByName: (name: string) => sheets.find((s) => s.getName() === name) ?? null,
      ...(zone ? { getSpreadsheetTimeZone: () => zone.timeZone } : {}),
    }),
  };
  const LockService = { getDocumentLock: () => lock };
  const factory = new Function(
    'SpreadsheetApp',
    'LockService',
    'ContentService',
    'Utilities',
    `${code}\nreturn { doPost, doGet };`,
  ) as (s: unknown, l: unknown, c: unknown, u: unknown) => Script;
  const script = factory(SpreadsheetApp, LockService, ContentService, zone?.Utilities);
  const post = (body: unknown): Reply => {
    const contents = typeof body === 'string' ? body : JSON.stringify(body);
    const out = script.doPost({ postData: { contents, type: 'text/plain' } });
    expect(out.mime).toBe('application/json');
    return JSON.parse(out.text) as Reply;
  };
  return { script, post, lock };
}

const allWrites = (sheets: FakeSheet[]): Write[] => sheets.flatMap((s) => s.writes);

describe('sheet-writer.gs (ADR-0033)', () => {
  it('has the token placeholder once, on its first line', () => {
    expect(SOURCE.split(/\r?\n/)[0]).toBe(`const TOKEN = '${PLACEHOLDER}';`);
    expect(SOURCE.split(PLACEHOLDER)).toHaveLength(2);
  });

  it('refuses everything while the token is still the placeholder', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post, lock } = load([sheet], null);
    expect(post({ token: PLACEHOLDER, rows: [tune()] })).toEqual({
      ok: false,
      error: 'not-configured',
    });
    expect(post({ token: PLACEHOLDER, test: true })).toEqual({
      ok: false,
      error: 'not-configured',
    });
    // An empty secret pasted by mistake must not let an empty token in.
    for (const blank of ['', '   ']) {
      expect(load([sheet], blank).post({ token: blank, rows: [tune()] })).toEqual({
        ok: false,
        error: 'not-configured',
      });
    }
    expect(sheet.writes).toEqual([]);
    expect(sheet.reads).toBe(0);
    expect(lock.waits).toEqual([]);
  });

  it('refuses a missing or wrong token and changes nothing', () => {
    const sheet = paddockTab('A 700 - Road');
    const before = sheet.cells.map((line) => line.map(display));
    const { post, lock } = load([sheet]);
    for (const token of [undefined, '', 'nope', `${TOKEN} `, TOKEN.toUpperCase(), 42]) {
      expect(post({ token, rows: [tune()] })).toEqual({ ok: false, error: 'token' });
    }
    expect(post({ token: 'nope', test: true })).toEqual({ ok: false, error: 'token' });
    expect(sheet.reads).toBe(0);
    expect(sheet.writes).toEqual([]);
    expect(sheet.inserts).toEqual([]);
    expect(sheet.cells.map((line) => line.map(display))).toEqual(before);
    expect(lock.waits).toEqual([]);
  });

  it('answers bad-request for bad JSON, a non-object body or no rows', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post, script } = load([sheet]);
    for (const body of ['{not json', '', 'null', '42', '"text"', '[{"token":"x"}]']) {
      expect(post(body)).toEqual({ ok: false, error: 'bad-request' });
    }
    expect(JSON.parse(script.doPost({}).text)).toEqual({ ok: false, error: 'bad-request' });
    expect(JSON.parse(script.doPost(undefined).text)).toEqual({ ok: false, error: 'bad-request' });
    expect(post({ token: TOKEN })).toEqual({ ok: false, error: 'bad-request' });
    expect(post({ token: TOKEN, rows: 'x' })).toEqual({ ok: false, error: 'bad-request' });
    expect(sheet.writes).toEqual([]);
  });

  it('only says it is deployed on GET', () => {
    const { script } = load([paddockTab('A 700 - Road', [EXISTING])]);
    const out = script.doGet({ parameter: { token: TOKEN } });
    expect(out.mime).toBe('application/json');
    expect(JSON.parse(out.text)).toEqual({ ok: true });
  });

  it('counts the class tabs on test:true and writes nothing', () => {
    const sheets = [
      paddockTab('R 998 - Road'),
      paddockTab('A 700 - CC'),
      paddockTab('S1 800 - Dirt'),
      paddockTab('X 999 - Road'),
      new FakeSheet('Leia-me', [['About']]),
      new FakeSheet('A 700 - Asphalt', []),
      new FakeSheet('a 700 - road', []),
    ];
    const { post, lock } = load(sheets);
    expect(post({ token: TOKEN, test: true, rows: [tune({ tab: 'R 998 - Road' })] })).toEqual({
      ok: true,
      tabs: 4,
    });
    expect(allWrites(sheets)).toEqual([]);
    expect(lock.waits).toEqual([]);
  });

  it('adds a tune in row 5 when the tab has only the header, leaving rows 1-4 alone', () => {
    const sheet = paddockTab('A 700 - Road');
    const above = [1, 2, 3, 4].map((r) => sheet.displayRow(r));
    const { post, lock } = load([sheet]);
    expect(post({ token: TOKEN, rows: [tune()] })).toEqual({
      ok: true,
      results: [{ code: '179646498', tab: 'A 700 - Road', ok: true, action: 'added', row: 5 }],
    });
    expect(sheet.displayRow(5)).toEqual([
      'Nissan',
      '2017 GT-R',
      'GBR Ozzy',
      'A700 Grip',
      'AWD',
      '612 HP',
      '1752 kg',
      'Race',
      'Sport',
      '15/06/2026',
      '179 646 498',
      '',
    ]);
    expect([1, 2, 3, 4].map((r) => sheet.displayRow(r))).toEqual(above);
    expect(sheet.writes.every((w) => w.row === 5)).toBe(true);
    expect(sheet.writes.some((w) => w.col === col('Difficulty'))).toBe(false);
    expect(sheet.inserts).toEqual([]);
    expect(lock.waits).toEqual([20000]);
    expect(lock.releases).toBe(1);
  });

  it('adds below the existing rows, reusing the pre-formatted empty rows', () => {
    const second = [...EXISTING];
    second[10] = '111 222 333';
    const sheet = paddockTab('A 700 - Road', [EXISTING, second]);
    const { post } = load([sheet]);
    const reply = post({ token: TOKEN, rows: [tune()] });
    expect(reply.results).toEqual([
      { code: '179646498', tab: 'A 700 - Road', ok: true, action: 'added', row: 7 },
    ]);
    expect(sheet.getMaxRows()).toBe(53);
    expect(sheet.displayRow(5)).toEqual(EXISTING);
    expect(sheet.text(7, 'Sharecode')).toBe('179 646 498');
  });

  it('inserts a row only when every row of the grid is taken', () => {
    const second = [...EXISTING];
    second[10] = '111 222 333';
    const sheet = paddockTab('A 700 - Road', [EXISTING, second], 6);
    const { post } = load([sheet]);
    expect(post({ token: TOKEN, rows: [tune()] }).results).toEqual([
      { code: '179646498', tab: 'A 700 - Road', ok: true, action: 'added', row: 7 },
    ]);
    expect(sheet.inserts).toEqual([[6, 1]]);
    expect(sheet.getMaxRows()).toBe(7);
    expect(sheet.text(7, 'Tune Name')).toBe('A700 Grip');
  });

  it('finds the columns by their header names, in any order', () => {
    const header = [
      'Notes',
      'SHARECODE',
      ' Tune  Name ',
      'Difficulty',
      'Tuner',
      'Model/Car',
      'Manufacturer',
      'Date Created',
    ];
    const sheet = new FakeSheet('A 700 - Road', [['Title'], header], 10, header.length);
    const { post } = load([sheet]);
    expect(post({ token: TOKEN, rows: [tune()] }).results).toEqual([
      { code: '179646498', tab: 'A 700 - Road', ok: true, action: 'added', row: 3 },
    ]);
    expect(sheet.displayRow(3)).toEqual([
      '',
      '179 646 498',
      'A700 Grip',
      '',
      'GBR Ozzy',
      '2017 GT-R',
      'Nissan',
      '15/06/2026',
    ]);
    expect(sheet.writes.every((w) => w.row === 3)).toBe(true);
  });

  it('adds only into a row whose cells are all empty, Difficulty included', () => {
    // A leftover Difficulty would put a new tune on the site without review.
    const graded = ['', '', '', '', '', '', '', '', '', '', '', 'Hard'];
    const leftover = ['', '', '', '', 'RWD', '', '', '', '', '', '', ''];
    const sheet = paddockTab('A 700 - Road', [graded, leftover]);
    const { post } = load([sheet]);
    expect(post({ token: TOKEN, rows: [tune()] }).results).toEqual([
      { code: '179646498', tab: 'A 700 - Road', ok: true, action: 'added', row: 7 },
    ]);
    expect(sheet.text(7, 'Tune Name')).toBe('A700 Grip');
    expect(sheet.text(7, 'Difficulty')).toBe('');
    expect(sheet.displayRow(5)).toEqual(graded);
    expect(sheet.displayRow(6)).toEqual(leftover);
    expect(sheet.writes.every((w) => w.row === 7)).toBe(true);
  });

  it('writes the code first, so a retry after a failed cell completes the same row', () => {
    const sheet = paddockTab('A 700 - Road');
    sheet.failCol = col('Drivetrain');
    sheet.failTimes = 1;
    const { post } = load([sheet]);
    expect(post({ token: TOKEN, rows: [tune()] }).results).toEqual([
      { code: '179646498', tab: 'A 700 - Road', ok: false, error: 'write' },
    ]);
    expect(sheet.writes[0]).toMatchObject({ row: 5, col: col('Sharecode') });
    expect(sheet.text(5, 'Drivetrain')).toBe('');

    expect(post({ token: TOKEN, rows: [tune()] }).results).toEqual([
      { code: '179646498', tab: 'A 700 - Road', ok: true, action: 'updated', row: 5 },
    ]);
    expect(sheet.text(5, 'Drivetrain')).toBe('AWD');
    expect(sheet.text(5, 'Date Created')).toBe('15/06/2026');
    expect(sheet.text(6, 'Tune Name')).toBe('');
  });

  it('adds nothing when the code is already in another surface tab of the class', () => {
    // The owner moved a row the name put in Road to Dirt by hand.
    const moved = [...EXISTING];
    moved[10] = '179 646 498';
    const road = paddockTab('A 700 - Road');
    const dirt = paddockTab('A 700 - Dirt', [moved]);
    const otherClass = paddockTab('S1 800 - Road');
    const { post } = load([road, dirt, otherClass]);
    expect(post({ token: TOKEN, rows: [tune()] }).results).toEqual([
      {
        code: '179646498',
        tab: 'A 700 - Road',
        ok: true,
        action: 'elsewhere',
        row: 5,
        where: 'A 700 - Dirt',
      },
    ]);
    expect(allWrites([road, dirt, otherClass])).toEqual([]);
    expect(otherClass.reads).toBe(0);
    // Another class is another tune's place: the code there does not count.
    expect(
      post({ token: TOKEN, rows: [tune({ tab: 'S1 800 - Road' })] }).results?.[0],
    ).toMatchObject({
      ok: true,
      action: 'added',
      row: 5,
    });
  });

  it('adds both tabs of a Dirt + CC tune, and not again the one the owner deleted', () => {
    const dirt = paddockTab('A 700 - Dirt');
    const cc = paddockTab('A 700 - CC');
    const { post } = load([dirt, cc]);
    const pair = [tune({ tab: 'A 700 - Dirt' }), tune({ tab: 'A 700 - CC' })];
    expect(
      post({ token: TOKEN, rows: pair }).results?.map((r) => [r.tab, r.action, r.row]),
    ).toEqual([
      ['A 700 - Dirt', 'added', 5],
      ['A 700 - CC', 'added', 5],
    ]);
    // He keeps only the Dirt copy, then sees the tune again.
    cc.cells[4] = new Array<Cell>(cc.width).fill('');
    const writes = allWrites([dirt, cc]).length;
    expect(
      post({ token: TOKEN, rows: pair }).results?.map((r) => [r.tab, r.action, r.where]),
    ).toEqual([
      ['A 700 - Dirt', 'unchanged', undefined],
      ['A 700 - CC', 'elsewhere', 'A 700 - Dirt'],
    ]);
    expect(allWrites([dirt, cc])).toHaveLength(writes);
  });

  it('keeps the second tab of a pair when the first fails halfway in the same request', () => {
    const dirt = paddockTab('A 700 - Dirt');
    const cc = paddockTab('A 700 - CC');
    dirt.failCol = col('Tune Name');
    dirt.failTimes = 1;
    const { post } = load([dirt, cc]);
    const pair = [tune({ tab: 'A 700 - Dirt' }), tune({ tab: 'A 700 - CC' })];
    expect(post({ token: TOKEN, rows: pair }).results?.map((r) => r.error ?? r.action)).toEqual([
      'write',
      'added',
    ]);
    expect(cc.text(5, 'Tune Name')).toBe('A700 Grip');
    // The app retries the Dirt row alone: the same half-written row is completed.
    expect(post({ token: TOKEN, rows: [pair[0]] }).results?.[0]).toMatchObject({
      action: 'updated',
      row: 5,
    });
    expect(dirt.text(5, 'Tune Name')).toBe('A700 Grip');
  });

  it('updates a repeated code only in empty cells and never touches Difficulty', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post } = load([sheet]);
    const first = tune({ code: '179646498', drivetrain: undefined, date: undefined });
    expect(post({ token: TOKEN, rows: [first] }).results?.[0]).toMatchObject({
      ok: true,
      action: 'added',
      row: 5,
    });
    expect(sheet.text(5, 'Drivetrain')).toBe('');

    // The owner reviews the row by hand.
    sheet.cells[4]![col('Tune Name') - 1] = 'A700 Grip (fixed)';
    sheet.cells[4]![col('Difficulty') - 1] = 'Easy';
    const writesBefore = sheet.writes.length;

    const again = tune({ code: '179 646 498', tuneName: 'A70O Grlp', drivetrain: 'AWD' });
    expect(post({ token: TOKEN, rows: [again] }).results).toEqual([
      { code: '179 646 498', tab: 'A 700 - Road', ok: true, action: 'updated', row: 5 },
    ]);
    const newWrites = sheet.writes.slice(writesBefore);
    expect(newWrites.map((w) => w.col).sort((a, b) => a - b)).toEqual([
      col('Drivetrain'),
      col('Date Created'),
    ]);
    expect(sheet.text(5, 'Tune Name')).toBe('A700 Grip (fixed)');
    expect(sheet.text(5, 'Drivetrain')).toBe('AWD');
    expect(sheet.text(5, 'Date Created')).toBe('15/06/2026');
    expect(sheet.text(5, 'Difficulty')).toBe('Easy');
    expect(sheet.text(6, 'Sharecode')).toBe('');

    const count = sheet.writes.length;
    expect(post({ token: TOKEN, rows: [again] }).results).toEqual([
      { code: '179 646 498', tab: 'A 700 - Road', ok: true, action: 'unchanged', row: 5 },
    ]);
    expect(sheet.writes).toHaveLength(count);
  });

  it('matches an existing row by the digits of its share code', () => {
    const sheet = paddockTab('A 700 - Road', [EXISTING]);
    const { post } = load([sheet]);
    const reply = post({ token: TOKEN, rows: [tune({ code: '445-475-404' })] });
    expect(reply.results).toEqual([
      { code: '445-475-404', tab: 'A 700 - Road', ok: true, action: 'unchanged', row: 5 },
    ]);
    expect(sheet.writes).toEqual([]);
    expect(sheet.displayRow(5)).toEqual(EXISTING);
  });

  it('puts two rows with the same code in one request into the same sheet row', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post } = load([sheet]);
    const reply = post({
      token: TOKEN,
      rows: [tune({ code: '111222333', drivetrain: undefined }), tune({ code: '111 222 333' })],
    });
    expect(reply.results?.map((r) => [r.action, r.row])).toEqual([
      ['added', 5],
      ['updated', 5],
    ]);
    expect(sheet.text(5, 'Drivetrain')).toBe('AWD');
    expect(sheet.text(6, 'Sharecode')).toBe('');
    expect(sheet.reads).toBe(1);
  });

  it('writes text that Sheets could read as a formula, number or date with an apostrophe', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post } = load([sheet]);
    const names = ['=HYPERLINK("x")', '+1', '-1 Grip', '@everyone', "'quoted", '2026', 'Grip'];
    const rows = names.map((tuneName, i) => tune({ tuneName, code: `10000000${i}` }));
    const reply = post({ token: TOKEN, rows });
    expect(reply.results?.every((r) => r.ok)).toBe(true);
    const written = (row: number, name: Header) =>
      sheet.writes.find((w) => w.row === row && w.col === col(name))?.value;
    expect(names.map((_, i) => written(5 + i, 'Tune Name'))).toEqual([
      `'=HYPERLINK("x")`,
      "'+1",
      "'-1 Grip",
      "'@everyone",
      "''quoted",
      "'2026",
      'Grip',
    ]);
    expect(names.map((_, i) => sheet.text(5 + i, 'Tune Name'))).toEqual([
      '=HYPERLINK("x")',
      '+1',
      '-1 Grip',
      '@everyone',
      "'quoted",
      '2026',
      'Grip',
    ]);
    expect(written(5, 'Sharecode')).toBe("'100 000 000");
    expect(written(5, 'Manufacturer')).toBe('Nissan');
  });

  it('writes the creation date as a real Date and skips an unreadable one', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post } = load([sheet]);
    const dates = ['2026-12-01', '2026-02-30', '01/12/2026', '2026-1-5', 'yesterday', 20261201];
    const rows = dates.map((date, i) => tune({ date, code: `20000000${i}` }));
    const reply = post({ token: TOKEN, rows });
    expect(reply.results?.map((r) => [r.ok, r.action, r.row])).toEqual(
      dates.map((_, i) => [true, 'added', 5 + i]),
    );
    const value = sheet.writes.find((w) => w.row === 5 && w.col === col('Date Created'))?.value;
    expect(value).toBeInstanceOf(Date);
    const date = value as Date;
    expect([date.getFullYear(), date.getMonth(), date.getDate()]).toEqual([2026, 11, 1]);
    expect(sheet.text(5, 'Date Created')).toBe('01/12/2026');
    for (let r = 6; r <= 10; r++) {
      expect(sheet.text(r, 'Date Created')).toBe('');
      expect(sheet.text(r, 'Tune Name')).toBe('A700 Grip');
    }
  });

  it("makes the date at midnight in the spreadsheet's time zone inside Apps Script", () => {
    const sheet = paddockTab('A 700 - Road');
    const calls: unknown[] = [];
    const midnight = new Date(Date.UTC(2026, 5, 15, 3));
    const Utilities = {
      parseDate: (text: string, zone: string, format: string) => {
        calls.push([text, zone, format]);
        return midnight;
      },
    };
    const { post } = load([sheet], TOKEN, { timeZone: 'America/Sao_Paulo', Utilities });
    expect(post({ token: TOKEN, rows: [tune()] }).results?.[0]?.ok).toBe(true);
    expect(calls).toEqual([['2026-06-15', 'America/Sao_Paulo', 'yyyy-MM-dd']]);
    const value = sheet.writes.find((w) => w.row === 5 && w.col === col('Date Created'))?.value;
    expect(value).toBe(midnight);
  });

  it('trims, flattens and caps text, and skips empty optional fields', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post } = load([sheet]);
    const long = `Grip\n${'x'.repeat(300)}`;
    post({
      token: TOKEN,
      rows: [tune({ tuner: '  GBR   Ozzy ', tuneName: long, drivetrain: '   ', power: 612 })],
    });
    expect(sheet.text(5, 'Tuner')).toBe('GBR Ozzy');
    expect(sheet.text(5, 'Tune Name')).toBe(`Grip ${'x'.repeat(195)}`);
    expect(sheet.text(5, 'Drivetrain')).toBe('');
    expect(sheet.text(5, 'Power')).toBe('');
    const cols = sheet.writes.map((w) => w.col);
    expect(cols).not.toContain(col('Drivetrain'));
    expect(cols).not.toContain(col('Power'));
  });

  it('gives each bad row its own error and still writes the good ones', () => {
    const good = paddockTab('A 700 - Road');
    const noHeader = new FakeSheet('B 600 - Dirt', [
      ['Title'],
      ...Array.from({ length: 9 }, () => []),
      [...HEADER],
    ]);
    const sheets = [good, noHeader];
    const { post } = load(sheets);
    const rows = [
      tune({ tab: 'A 700 - Asphalt' }),
      tune({ tab: 'a 700 - road' }),
      tune({ tab: 'S2 900 - Road' }),
      tune({ tab: 'B 600 - Dirt' }),
      tune({ code: '12345' }),
      tune({ code: '1234567890' }),
      tune({ code: 179646498 }),
      tune({ tuner: '   ' }),
      tune({ manufacturer: undefined }),
      tune({ model: null }),
      'not a row',
      tune({ code: '300 000 000' }),
    ];
    const reply = post({ token: TOKEN, rows });
    expect(reply.ok).toBe(true);
    expect(reply.results?.map((r) => r.error ?? r.action)).toEqual([
      'tab',
      'tab',
      'no-tab',
      'header',
      'code',
      'code',
      'code',
      'missing',
      'missing',
      'missing',
      'tab',
      'added',
    ]);
    expect(reply.results?.[6]).toEqual({ code: '', tab: 'A 700 - Road', ok: false, error: 'code' });
    expect(reply.results?.[10]).toEqual({ code: '', tab: '', ok: false, error: 'tab' });
    expect(noHeader.writes).toEqual([]);
    expect(good.writes.every((w) => w.row === 5)).toBe(true);
    expect(good.text(5, 'Sharecode')).toBe('300 000 000');
  });

  it('writes at most 25 rows per request', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post } = load([sheet]);
    const rows = Array.from({ length: 26 }, (_, i) => tune({ code: String(400000000 + i) }));
    const results = post({ token: TOKEN, rows }).results ?? [];
    expect(results).toHaveLength(26);
    expect(results.slice(0, 25).map((r) => r.row)).toEqual(
      Array.from({ length: 25 }, (_, i) => 5 + i),
    );
    expect(results[25]).toEqual({
      code: '400000025',
      tab: 'A 700 - Road',
      ok: false,
      error: 'too-many',
    });
    expect(sheet.text(30, 'Sharecode')).toBe('');
    expect(Math.max(...sheet.writes.map((w) => w.row))).toBe(29);
  });

  it('answers busy when the document lock cannot be taken', () => {
    const sheet = paddockTab('A 700 - Road');
    const { post, lock } = load([sheet]);
    lock.busy = true;
    expect(post({ token: TOKEN, rows: [tune()] })).toEqual({ ok: false, error: 'busy' });
    expect(sheet.writes).toEqual([]);
    expect(lock.releases).toBe(0);
  });

  it('reports a failed write and releases the lock', () => {
    const sheet = paddockTab('A 700 - Road');
    sheet.readOnly = true;
    const { post, lock } = load([sheet]);
    expect(post({ token: TOKEN, rows: [tune()] }).results).toEqual([
      { code: '179646498', tab: 'A 700 - Road', ok: false, error: 'write' },
    ]);
    expect(lock.releases).toBe(1);
  });
});
