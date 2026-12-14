import ExcelJS from 'exceljs';
import { mirrorTable } from '../lib/mirror';
import { cleanText, slugify } from '../lib/text';
import { cell, findHeader, type Table } from '../lib/table';
import { parseTarget } from '../normalize/requirement';
import { keepLines, shownRows, toTitledWidth } from '../lib/xlsx';
import {
  emptyOutput,
  requireTab,
  type Adapter,
  type CarRef,
  type EventPickKind,
  type RawBackupEvent,
  type RawEventPick,
  type RawMirrorRow,
  type RawMirrorTab,
} from './types';

const COLUMNS = ['Event', 'Year', 'Make', 'Model', 'Tuner', 'Tune Name', 'Share Code'] as const;
type Column = (typeof COLUMNS)[number];

/**
 * "Series 7 Autumn/Fall", "Series 7 Winter WIP": one tab per playlist week. The .xlsx export
 * drops the "/" ("Series 7 AutumnFall"), so no word boundary after the season.
 */
const TAB = /^\s*Series\s+(\d+)\s+(Summer|Autumn|Fall|Winter|Spring)/i;
const SEASONS: Readonly<Record<string, RawEventPick['season']>> = {
  summer: 'summer',
  autumn: 'autumn',
  fall: 'autumn',
  winter: 'winter',
  spring: 'spring',
};

/** The start of the Event cell → kind of event ("Seasonal Championship (Dirt) - …"). */
const KINDS: readonly [RegExp, EventPickKind][] = [
  [/^seasonal championship|^championship/i, 'championship'],
  [/^the trial/i, 'trial'],
  [/^weekly challenge/i, 'weekly-challenge'],
  [/^time attack/i, 'time-attack'],
  [/^speed trap/i, 'speed-trap'],
  [/^speed zone/i, 'speed-zone'],
  [/^drift zone/i, 'drift-zone'],
  [/^danger sign/i, 'danger-sign'],
  [/^drag/i, 'drag'],
  [/^trailblazer/i, 'trailblazer'],
];

export interface EventCell {
  kind?: EventPickKind;
  name: string;
  /** Written after the kind: "Road Sprint", "Street", "Dirt", "CC"… */
  surfaceText?: string;
  /** A target written after the name ("Speed Trap - Akihabara - 140mph"). */
  target?: string;
  /** A rule written after the name ("Urban Legend - Rarity: Legendary"). */
  rule?: string;
}

/**
 * The first line of an Event cell: "Seasonal Championship (Street) - Ford Runner\nReward: …" →
 * kind, name and surface. Targets and rules after the name are split off.
 */
export function parseEventCell(text: string): EventCell {
  const first = text
    .split('\n')[0]!
    .trim()
    .replace(/\s[-–]\s*$/, '');
  const kind = KINDS.find(([re]) => re.test(first))?.[1];
  const cut = /\s[-–]\s/.exec(first) ?? /:\s*/.exec(first);
  const head = cut ? first.slice(0, cut.index) : first;
  const [name = '', ...more] = (cut ? first.slice(cut.index + cut[0].length) : '')
    .split(/\s[-–]\s/)
    .map((p) => p.trim());
  const out: EventCell = { kind, name };
  const extra: string[] = [];
  for (const part of more) {
    if (parseTarget(part)) out.target = part;
    else if (part.includes(':')) out.rule = part;
    else extra.push(part);
  }
  // "Alpine Heights (offroad)", "Konbini Dash (125mph)": LogikJ's notes, not part of the name.
  out.name = cleanText([name, ...extra].filter(Boolean).join(' - ')).replace(/\s*\([^()]*\)$/, '');
  if (!out.name) out.name = cleanText(cut ? head : first);
  const surface = /\(([^)]+)\)/.exec(head)?.[1]?.trim();
  if (surface) out.surfaceText = surface;
  return out;
}

/** "90's", "00's", "1970's", "80s" → "1990s", "2000s", "1970s", "1980s". */
const decades = (text: string) =>
  text
    .replace(/\b(19|20)(\d)0'?s\b/g, '$1$20s')
    .replace(
      /(^|[\s(])(\d)0'?s\b/g,
      (_, before: string, d: string) => `${before}${Number(d) >= 3 ? '19' : '20'}${d}0s`,
    );

/**
 * LogikJ's way of writing a restriction → forza.net's: "Class B", "B class" and "(B Class)" →
 * "B Class"; "90's" → "1990s"; "Country: UK" → "UK".
 */
export const officialClass = (text: string): string =>
  decades(cleanText(text))
    .replace(/^Country:\s*/i, '')
    .replace(/\bClass\s+(S1|S2|[DCBARX])\b/gi, (_, c: string) => `${c.toUpperCase()} Class`)
    .replace(/\b(S1|S2|[DCBARX])\s+class\b/gi, (_, c: string) => `${c.toUpperCase()} Class`)
    .replace(/\s*-?\s*\(\s*((?:S1|S2|[DCBARX]) Class)\s*\)/, ' - $1');

/** Kinds whose requirement ends with a target (speed, distance, time or score). */
const WITH_TARGET = new Set<EventPickKind>([
  'time-attack',
  'speed-trap',
  'speed-zone',
  'drift-zone',
  'danger-sign',
  'drag',
  'trailblazer',
]);

/**
 * The "Restrictions / Car Type" cell in forza.net's style ("Ford - Class B\n\nRiver Descent…" →
 * "Ford - B Class"), so the same requirement parser reads it (ADR-0027). The routes under it are
 * left out: LogikJ shortens their names.
 */
export function toOfficialRequirement(
  kind: EventPickKind,
  restriction: string,
  event: Pick<EventCell, 'target' | 'rule'> = {},
): string {
  const [first = '', ...lines] = restriction.split('\n').map((l) => l.trim());
  const subject = officialClass(first);
  if (!subject) return '';
  const rest = lines.filter(Boolean);
  if (kind === 'weekly-challenge') {
    const activities = rest.flatMap((l) => l.split(/;\s*/).map(cleanText)).filter(Boolean);
    return [subject, ...activities].join('; ');
  }
  let requirement =
    event.rule && !subject.includes(event.rule) ? `${event.rule} - ${subject}` : subject;
  const target = WITH_TARGET.has(kind)
    ? (event.target ?? rest.find((l) => parseTarget(l)))
    : undefined;
  if (target && !parseTarget(requirement.split(' - ').at(-1) ?? '')) requirement += ` - ${target}`;
  return requirement;
}

/** Cell text; links and rich text with empty parts make exceljs' `.text` throw. */
function cellText(c: ExcelJS.Cell): string {
  // Rich text (the merged Event cells): its parts joined, keeping the line breaks.
  const value = c.value as { richText?: { text?: string }[] } | null;
  if (value && typeof value === 'object' && Array.isArray(value.richText)) {
    return value.richText.map((p) => p.text ?? '').join('');
  }
  try {
    return c.text ?? '';
  } catch {
    const v = c.value as { richText?: { text?: string }[]; text?: unknown } | null;
    if (v?.richText) return v.richText.map((p) => p.text ?? '').join('');
    return typeof v?.text === 'string' ? v.text : '';
  }
}

/** A cell with its line breaks kept: the Event and Restrictions cells hold several lines. */
const lines = (row: readonly string[] | undefined, index: number): string =>
  (row?.[index] ?? '').replace(/\r/g, '').trim();

async function readTabs(bytes: Buffer) {
  const workbook = new ExcelJS.Workbook();
  await workbook.xlsx.load(bytes as unknown as ArrayBuffer);
  return workbook.worksheets
    .filter((sheet) => TAB.test(sheet.name))
    .map((sheet) => {
      const rows: Table = [];
      for (let r = 1; r <= sheet.rowCount; r++) {
        const row = sheet.getRow(r);
        rows.push(Array.from({ length: 20 }, (_, i) => cellText(row.getCell(i + 1))));
      }
      return { name: sheet.name, rows, sheet };
    });
}

/** The car of a row (Year, Make, Model), when it names one. */
function carOf(row: readonly string[], col: Record<Column, number>): CarRef | undefined {
  const make = cell(row, col.Make);
  // Chassis codes in brackets ("IMPREZA WRX STI (GR)") are not in the official names.
  const model = cell(row, col.Model)
    .replace(/\s*\((?:(?:Mk|Typ)\s*)?(?:[A-Za-z0-9.]{1,6}|'\d{2})\)\s*$/, '')
    .trim();
  const year = cell(row, col.Year);
  if (!make || !model) return undefined;
  return {
    text: `${year} ${make} ${model}`.trim(),
    year: /^\d{4}$/.test(year) ? Number(year) : undefined,
    make,
    model,
  };
}

/** A row whose only text is one cell merged across the next ones: a note over the table. */
function spansTable(sheet: ExcelJS.Worksheet, index: number, row: readonly string[]): boolean {
  const filled = row.flatMap((_, c) => (cell(row, c) ? [c] : []));
  if (filled.length !== 1) return false;
  const cells = sheet.getRow(index + 1);
  return cells.getCell(filled[0]! + 2).isMergedTo(cells.getCell(filled[0]! + 1));
}

/**
 * The mirror of a week tab (ADR-0037): the event table from its header row, every titled
 * column, rows in order. Event and restriction cells are merged down their block, so they show
 * on the block's first row only, as in the sheet. A note merged across the table, and the title
 * above it ("WORK IN PROGRESS - NOT FINAL"), are headings.
 */
function mirrorWeek(
  sheet: ExcelJS.Worksheet,
  id: string,
  headerIndex: number,
  cars: ReadonlyMap<number, CarRef>,
): RawMirrorTab {
  const shown = toTitledWidth(shownRows(sheet), headerIndex);
  const tab = mirrorTable({
    id,
    // The .xlsx export drops the "/" of "Autumn/Fall" from tab names.
    name: sheet.name.replace(/AutumnFall/i, 'Autumn/Fall'),
    rows: shown,
    headerIndex,
    tunerColumns: ['Tuner'],
    carColumn: 'Model',
    rowPerTune: true,
    // Event and restrictions are merged over the event's rows and shown on the first one only.
    blockColumns: ['Event', 'Restrictions / Car Type'],
    isHeading: (row, i) => spansTable(sheet, headerIndex + 1 + i, row),
    rowInfo: (row, i) => {
      // A note merged across the table fills Make and Model too, as the adapter reads it.
      const car = cars.get(headerIndex + 1 + i);
      return car && !spansTable(sheet, headerIndex + 1 + i, row) ? { car: { ...car } } : undefined;
    },
    mapCell: (_, c, row) => keepLines(row[c] ?? ''),
  });
  // A merge copied cell by cell (as in the test fixtures) repeats its text: once is enough.
  const titles: RawMirrorRow[] = shown.slice(0, headerIndex).flatMap((row, r) => {
    const text = [...new Set(row.map(keepLines).filter(Boolean))].join(' · ');
    if (!text) return [];
    return [{ row: r + 1, cells: tab.columns.map((_, c) => (c === 0 ? text : '')), heading: true }];
  });
  return { ...tab, rows: [...titles, ...tab.rows] };
}

/**
 * LogikJ's playlist tabs ("Series 7 Autumn/Fall"): each event starts a block (Event column), and
 * every row of the block with a car is a recommended car, usually with LogikJ's tune for it.
 */
export const logikjPlaylist: Adapter = {
  id: 'logikj-playlist',
  async parse(input) {
    const out = emptyOutput();
    // The week's events, for a week the official table does not have yet (ADR-0027). One tab
    // per week: a final tab wins over its "WIP" draft.
    const weeks = new Map<string, { wip: boolean; events: RawBackupEvent[] }>();
    // Every week tab read, in the workbook's order, for the mirror page (ADR-0037).
    const mirror: RawMirrorTab[] = [];
    for (const tab of input.source.tabs) {
      const { bytes } = requireTab(input, tab.id, 'workbook');
      for (const { name: sheet, rows, sheet: worksheet } of await readTabs(bytes)) {
        const [, series, seasonText] = TAB.exec(sheet)!;
        const season = SEASONS[seasonText!.toLowerCase()]!;
        // Old weeks used other layouts: skipped with a warning instead of failing the source.
        let header: { index: number; col: Record<Column, number> };
        try {
          header = findHeader(rows, COLUMNS, { sourceId: input.source.id, tab: sheet });
        } catch {
          out.warnings.push(`tab "${sheet}": other layout, skipped`);
          continue;
        }
        const { index, col } = header;
        const restrictionCol = (rows[index] ?? []).findIndex((h) =>
          /^restrictions/i.test(h.trim()),
        );
        const wip = /\bWIP\b/i.test(sheet);
        const week = `${series}-${season}`;
        const known = weeks.get(week);
        const keepEvents = !known || (known.wip && !wip);
        const events: RawBackupEvent[] = [];
        /** Row index → car, for every row that names one. */
        const cars = new Map<number, CarRef>();
        let event: EventCell | undefined;
        let eventText = '';
        rows.slice(index + 1).forEach((row, offset) => {
          const text = lines(row, col.Event);
          if (text && text !== eventText) {
            eventText = text;
            event = parseEventCell(text);
            if (event.kind) {
              events.push({
                tab: sheet,
                row: index + offset + 2,
                series: Number(series),
                season,
                kind: event.kind,
                name: event.name,
                surfaceText: event.surfaceText,
                requirement:
                  restrictionCol >= 0
                    ? toOfficialRequirement(event.kind, lines(row, restrictionCol), event)
                    : '',
              });
            }
          }
          const car = carOf(row, col);
          if (car) cars.set(index + 1 + offset, car);
          if (!event?.kind || !car) return;
          out.eventPicks.push({
            tab: sheet,
            row: index + offset + 2,
            series: Number(series),
            season,
            kind: event.kind,
            eventName: event.name,
            car,
            tuner: cell(row, col.Tuner) || undefined,
            tuneName: cell(row, col['Tune Name']) || undefined,
            shareCode: cell(row, col['Share Code']).replace(/\D/g, '') || undefined,
          });
        });
        if (keepEvents && events.length) weeks.set(week, { wip, events });

        // Only the tabs the original shows: a tab LogikJ hid (older weeks) stays out of the mirror,
        // though its events still feed the playlist backup above.
        if (worksheet.state !== 'visible') continue;
        try {
          let id = slugify(sheet);
          while (mirror.some((t) => t.id === id)) id += '-2';
          mirror.push(mirrorWeek(worksheet, id, index, cars));
        } catch (error) {
          out.warnings.push(`mirror: tab "${sheet}" skipped (${(error as Error).message})`);
        }
      }
    }
    out.backupEvents = [...weeks.values()].flatMap((w) => w.events);
    if (mirror.length) out.mirror = { tabs: mirror };
    return out;
  },
};
