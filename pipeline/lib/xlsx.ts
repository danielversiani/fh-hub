/**
 * What a cell of an .xlsx tab shows, for the mirror pages (ADR-0037): rich text, links, formula
 * results, errors such as #N/A and dates in the cell's own format. Never throws.
 */
import ExcelJS from 'exceljs';
import { cell as tableCell, type Table } from './table';

const MONTHS = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
];
const WEEKDAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

/** exceljs' name for Excel's built-in short date (format 14), which follows the reader's locale. */
const LOCALE_SHORT_DATE = 'mm-dd-yy';

export interface ShownTextOptions {
  /** How to show a date in Excel's locale short date (format 14); ISO "yyyy-mm-dd" by default. */
  shortDate?: string;
}

/**
 * A date cell in its own number format ("dd/mm/yyyy", "mmm d yyyy", `" "d" "mmm" "yy`…). Dates
 * come as midnight UTC, so the UTC fields are the sheet's day. Formats with a time, or none,
 * give the ISO date. A formula with a date format and no result comes as an invalid date: ''.
 */
export function formatSheetDate(date: Date, numFmt?: string, shortDate = 'yyyy-mm-dd'): string {
  if (Number.isNaN(date.getTime())) return '';
  const iso = date.toISOString().slice(0, 10);
  let format = (numFmt ?? '').split(';')[0]!.replace(/\[[^\]]*\]/g, '');
  if (format === LOCALE_SHORT_DATE) format = shortDate;
  if (!format.trim() || /^general$/i.test(format.trim())) return iso;
  const tokens = format.match(/"[^"]*"|\\.|y{4}|y{2}|m{3,4}|m{1,2}|d{3,4}|d{1,2}|[hs]+|AM\/PM|./gi);
  if (!tokens || tokens.some((t) => /^([hs]+|AM\/PM)$/i.test(t))) return iso;
  const day = date.getUTCDate();
  const month = date.getUTCMonth();
  const year = date.getUTCFullYear();
  const pad = (n: number) => String(n).padStart(2, '0');
  const parts: Record<string, string> = {
    yyyy: String(year),
    yy: pad(year % 100),
    mmmm: MONTHS[month]!,
    mmm: MONTHS[month]!.slice(0, 3),
    mm: pad(month + 1),
    m: String(month + 1),
    dddd: WEEKDAYS[date.getUTCDay()]!,
    ddd: WEEKDAYS[date.getUTCDay()]!.slice(0, 3),
    dd: pad(day),
    d: String(day),
  };
  return tokens
    .map((t) => {
      const part = parts[t.toLowerCase()];
      if (part !== undefined) return part;
      if (t.startsWith('"')) return t.slice(1, -1);
      if (t.startsWith('\\')) return t.slice(1);
      return t;
    })
    .join('')
    .trim();
}

function valueText(value: unknown, numFmt: string | undefined, options: ShownTextOptions): string {
  if (value === null || value === undefined) return '';
  if (value instanceof Date) return formatSheetDate(value, numFmt, options.shortDate);
  if (typeof value === 'string') return value;
  if (typeof value === 'number') return String(value);
  if (typeof value === 'boolean') return value ? 'TRUE' : 'FALSE';
  if (typeof value !== 'object') return '';
  const v = value as { richText?: { text?: string }[]; error?: unknown; result?: unknown };
  if (Array.isArray(v.richText)) return v.richText.map((p) => p.text ?? '').join('');
  if (typeof v.error === 'string') return v.error;
  // A formula shows its result; a link its text.
  if ('formula' in v || 'sharedFormula' in v || 'result' in v) {
    return valueText(v.result, numFmt, options);
  }
  if ('text' in v) return valueText((v as { text?: unknown }).text, numFmt, options);
  return '';
}

/**
 * A cell's text as the sheet shows it: rich text joined, links by their text, formulas by their
 * result, errors as written ("#N/A"), dates in the cell's format. A cell covered by a merge
 * (all but its top-left cell) is empty, as on screen. Never throws, unlike exceljs' `.text`.
 */
export function shownText(c: ExcelJS.Cell, options: ShownTextOptions = {}): string {
  if (c.type === ExcelJS.ValueType.Merge) return '';
  return valueText(c.value, c.numFmt, options);
}

/** Every cell of a worksheet as {@link shownText}, row by row, as wide as the sheet. */
export function shownRows(sheet: ExcelJS.Worksheet, options: ShownTextOptions = {}): Table {
  const width = sheet.columnCount;
  const rows: Table = [];
  for (let r = 1; r <= sheet.rowCount; r++) {
    const row = sheet.getRow(r);
    rows.push(Array.from({ length: width }, (_, i) => shownText(row.getCell(i + 1), options)));
  }
  return rows;
}

/** The rows cut after the last titled column of the header row (untitled columns past it go). */
export function toTitledWidth(rows: Table, headerIndex: number): Table {
  const header = rows[headerIndex] ?? [];
  let width = header.length;
  while (width > 0 && tableCell(header, width - 1) === '') width--;
  return rows.map((row) => row.slice(0, width));
}

/** Mirror cell text: spaces collapsed as usual, but the line breaks of a multi-line cell kept. */
export const keepLines = (text: string): string =>
  text
    .replace(/\r/g, '')
    .split('\n')
    .map((line) => line.replace(/\s+/g, ' ').trim())
    .join('\n')
    .replace(/\n{3,}/g, '\n\n')
    .trim();

// -----------------------------------------------------------------------------------------------
