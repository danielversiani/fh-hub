import type { CarClass } from '../schema/enums';
import type { CarRef, RawMirror, RawMirrorRow, RawMirrorTab } from '../adapters/types';
import type { SourceDef } from '../schema/source';
import { cell, type Table } from './table';

/**
 * Helpers for the mirror pages (ADR-0037): each adapter hands over the tables it reads, as the
 * original shows them, and the build translates, filters and links them.
 */

/** Link to one tab of a Google Sheet (`gid`), or to the sheet itself without one. */
export const googleTabUrl = (source: Pick<SourceDef, 'url'>, gid?: string): string =>
  gid ? `${source.url}/edit#gid=${gid}` : source.url;

/** Link to one tab of a QQ Docs sheet. */
export const qqTabUrl = (source: Pick<SourceDef, 'url'>, tabId?: string): string =>
  tabId ? `${source.url}?tab=${tabId}` : source.url;

export interface MirrorTableOptions {
  id: string;
  name: string;
  url?: string;
  /** The whole sheet as read. */
  rows: Table;
  /** Index (0-based) of the header row inside `rows`; the data rows follow it. */
  headerIndex: number;
  /** Index after the last data row (exclusive); defaults to the end of the sheet. */
  end?: number;
  /** Column titles (as written) that hold tuner gamertags. */
  tunerColumns?: readonly string[];
  /** Column title (as written) that holds the car's name. */
  carColumn?: string;
  rowPerTune?: boolean;
  /** Column titles (as written) that belong to the tune: see `RawMirrorTab.tuneColumns`. */
  tuneColumns?: readonly string[];
  /** Column titles (as written) merged over blocks of rows: see `RawMirrorTab.blockColumns`. */
  blockColumns?: readonly string[];
  /** Per data row: is it a heading (a group or week title shown across the table)? */
  isHeading?: (row: string[], index: number) => boolean;
  /** Per data row: the car it is about, and a class shown outside the text. */
  rowInfo?: (row: string[], index: number) => { car?: CarRef; carClass?: CarClass } | undefined;
  /** Rewrites a cell before it is stored (e.g. drops the Chinese brand name next to the English). */
  mapCell?: (text: string, column: number, row: string[]) => string;
}

/**
 * A table tab: the header row and every data row after it, in order. Empty rows are dropped,
 * and so are columns empty in the header and in every row; nothing else is changed.
 */
export function mirrorTable(options: MirrorTableOptions): RawMirrorTab {
  const { rows, headerIndex } = options;
  const header = rows[headerIndex] ?? [];
  const body = rows.slice(headerIndex + 1, options.end ?? rows.length);
  const width = Math.max(header.length, ...body.map((r) => r.length), 0);
  const used = Array.from({ length: width }, (_, c) =>
    [header, ...body].some((r) => cell(r, c) !== ''),
  );
  const keep = used.flatMap((u, c) => (u ? [c] : []));
  const position = (title: string | undefined) => {
    if (title === undefined) return undefined;
    const at = keep.findIndex((c) => cell(header, c) === title);
    return at < 0 ? undefined : at;
  };
  const positions = (titles: readonly string[] | undefined) =>
    (titles ?? []).map(position).filter((c): c is number => c !== undefined);
  const tunerColumns = positions(options.tunerColumns);
  const tuneColumns = positions(options.tuneColumns);
  const blockColumns = positions(options.blockColumns);
  const carColumn = position(options.carColumn);

  const out: RawMirrorRow[] = [];
  body.forEach((row, i) => {
    const cells = keep.map((c) => {
      const text = cell(row, c);
      if (!options.mapCell) return text;
      // Line breaks a cell keeps on purpose (several tunes in one cell, line by line) stay;
      // only spaces at the ends of each line go.
      const mapped = options
        .mapCell(text, c, row)
        .replace(/[ \t]+$/gm, '')
        .replace(/^[ \t]+/gm, '');
      return mapped.trim() === '' ? '' : mapped;
    });
    if (cells.every((t) => t === '')) return;
    const info = options.rowInfo?.(row, i);
    out.push({
      row: headerIndex + i + 2,
      cells,
      ...(options.isHeading?.(row, i) ? { heading: true } : {}),
      ...(info?.carClass ? { carClass: info.carClass } : {}),
      ...(info?.car ? { car: info.car } : {}),
    });
  });

  return {
    id: options.id,
    name: options.name,
    ...(options.url ? { url: options.url } : {}),
    columns: keep.map((c) => cell(header, c)),
    ...(tunerColumns.length ? { tunerColumns } : {}),
    ...(carColumn !== undefined ? { carColumn } : {}),
    ...(options.rowPerTune ? { rowPerTune: true } : {}),
    ...(tuneColumns.length ? { tuneColumns } : {}),
    ...(blockColumns.length ? { blockColumns } : {}),
    rows: out,
  };
}

/**
 * A free-text tab (an introduction): every non-empty cell, row by row, as paragraphs. Cells of
 * one row stay together (a label and its value), separated by " · ".
 */
export function mirrorText(options: {
  id: string;
  name: string;
  url?: string;
  rows: Table;
}): RawMirrorTab {
  const rows: RawMirrorRow[] = [];
  options.rows.forEach((row, i) => {
    const cells = row.map((_, c) => cell(row, c)).filter((t) => t !== '');
    if (cells.length) rows.push({ row: i + 1, cells });
  });
  return {
    id: options.id,
    name: options.name,
    ...(options.url ? { url: options.url } : {}),
    kind: 'text',
    columns: [],
    rows,
  };
}

/**
 * A tab whose mirror could not be built this time (the adapter left it out with a "mirror"
 * warning) keeps its last good read, marked stale, in its old place (ADR-0037). A tab that is
 * simply gone (the author deleted or hid it) is not kept: there is no warning for it.
 */
export function withLastGoodTabs(
  current: RawMirror | undefined,
  previous: RawMirror | undefined,
  warnings: readonly string[],
): RawMirror | undefined {
  if (!previous?.tabs.length || !warnings.some((w) => /mirror/i.test(w))) return current;
  const tabs = [...(current?.tabs ?? [])];
  const have = new Set(tabs.map((t) => t.id));
  previous.tabs.forEach((old, i) => {
    if (have.has(old.id)) return;
    const before = previous.tabs
      .slice(0, i)
      .reverse()
      .find((t) => have.has(t.id));
    const at = before ? tabs.findIndex((t) => t.id === before.id) + 1 : 0;
    tabs.splice(at, 0, { ...old, stale: true });
    have.add(old.id);
  });
  const language = current?.language ?? previous.language;
  return { ...(language ? { language } : {}), tabs };
}
