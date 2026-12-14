import { parse } from 'csv-parse/sync';

export type Table = string[][];

export function parseCsv(text: string): Table {
  return parse(text, { relax_column_count: true, skip_empty_lines: false, bom: true }) as Table;
}

/** Raised when a source no longer has the columns its adapter expects (ADR-0005). */
export class HeaderMismatchError extends Error {
  constructor(
    readonly sourceId: string,
    readonly tab: string,
    readonly expected: readonly string[],
  ) {
    super(`[${sourceId}/${tab}] header row not found; expected columns: ${expected.join(', ')}`);
    this.name = 'HeaderMismatchError';
  }
}

const normalizeLabel = (value: string) => value.replace(/\s+/g, ' ').trim().toLowerCase();

/** Cell value with collapsed whitespace ('' when missing). */
export const cell = (row: readonly string[] | undefined, index: number): string =>
  (row?.[index] ?? '').replace(/\s+/g, ' ').trim();

/**
 * "制造商 Manufacturer" → "制造商": drops an English gloss written after a Chinese column title
 * (Noa Miyako's sheet added them to every tab on 2026-12-07). Labels without Chinese characters
 * are left alone, so "Tuned By" stays "Tuned By".
 */
export const withoutEnglishGloss = (label: string): string =>
  // Titles are short; a long cell is never one (and the pattern is slow on very long text).
  label.length > 200
    ? label.trim()
    : label.replace(/^(.*\p{Script=Han}.*?)\s+[A-Za-z][A-Za-z .&/'()-]*$/u, '$1').trim();

export interface FindHeaderOptions {
  /** Rows to scan from the top (default 40). */
  maxScan?: number;
  /** Also accept a Chinese label followed by its English translation ("调校师 Tuner"). */
  englishGloss?: boolean;
}

/**
 * Finds the first row (within `maxScan`) that contains every expected label and returns its
 * index plus a label → column map. Tolerates extra columns and rows above the header, but not
 * renamed or missing columns.
 */
export function findHeader<L extends string>(
  rows: Table,
  expected: readonly L[],
  context: { sourceId: string; tab: string },
  { maxScan = 40, englishGloss = false }: FindHeaderOptions = {},
): { index: number; col: Record<L, number> } {
  const label = (value: string) =>
    normalizeLabel(englishGloss ? withoutEnglishGloss(value) : value);
  for (let i = 0; i < Math.min(rows.length, maxScan); i++) {
    const labels = (rows[i] ?? []).map(label);
    const col = {} as Record<L, number>;
    let complete = true;
    for (const name of expected) {
      const position = labels.indexOf(normalizeLabel(name));
      if (position < 0) {
        complete = false;
        break;
      }
      col[name] = position;
    }
    if (complete) return { index: i, col };
  }
  throw new HeaderMismatchError(context.sourceId, context.tab, expected);
}
