import { parseClass, parseDrivetrain } from '../../pipeline/normalize/fields';
import type { Mirror, MirrorCell, MirrorTab } from '../../pipeline/schema/entities';
import { tMaybe, type Locale } from '../i18n';
import { CLASS_COLORS, DIFFICULTY_COLORS, PLATFORM_TIER_COLORS, TIER_COLORS } from './ui';

/** Name of a mirrored table in the Meta submenu (ADR-0037). */
export const mirrorLabel = (locale: Locale, m: Pick<Mirror, 'sourceId' | 'author' | 'name'>) =>
  tMaybe(locale, `mirror.label.${m.sourceId}`, m.author ?? m.name);

/** A mirrored cell in the page's language. */
export const cellText = (locale: Locale, cell: MirrorCell | undefined): string =>
  cell === undefined ? '' : typeof cell === 'string' ? cell : cell[locale];

/** A cell that is a plain web address (a profile link in an introduction tab). */
export const isUrl = (text: string): boolean => /^https?:\/\/\S+$/.test(text);

/** What a link cell shows: the site it leads to ("space.bilibili.com"), not the whole address. */
export const linkLabel = (url: string): string => {
  try {
    return new URL(url).hostname.replace(/^www\./, '');
  } catch {
    return url;
  }
};

/** "2026-12-14" in the page's language, as a date only. */
export const formatDay = (locale: Locale, day: string | undefined): string =>
  day
    ? new Intl.DateTimeFormat(locale === 'en' ? 'en' : 'pt-BR', {
        dateStyle: 'long',
        timeZone: 'UTC',
      }).format(new Date(`${day.slice(0, 10)}T12:00:00Z`))
    : '';

// --- Reading aids (ADR-0037, owner 2026-12-15) ---------------------------------------------------
// Colours and a tune number, drawn by the site over the author's text. The text stays as written.

/** A cell of share codes ("133 074 988", one per line): kept whole, never broken mid-number. */
export const SHARE_CODES = /^\d{3} ?\d{3} ?\d{3}(\n\d{3} ?\d{3} ?\d{3})*$/;

export type ColumnKind =
  'class' | 'tier' | 'difficulty' | 'surface' | 'drivetrain' | 'tuner' | 'lap';

/** Column kinds by the column's English title (the site's labels, or the original's English). */
const KINDS: readonly [RegExp, ColumnKind][] = [
  [/^class$/, 'class'],
  [/^tier$/, 'tier'],
  [/^difficulty$/, 'difficulty'],
  [/^(road )?surface$|^terrain$/, 'surface'],
  [/^drivetrain$/, 'drivetrain'],
  [/^(tuner|creator|driver|tuned by)$/, 'tuner'],
  [/^lap ?time$/, 'lap'],
];

export const columnKinds = (columns: readonly MirrorCell[]): (ColumnKind | undefined)[] =>
  columns.map((c) => {
    const title = (typeof c === 'string' ? c : c.en).trim().toLowerCase();
    return KINDS.find(([re]) => re.test(title))?.[1];
  });

/** How a value is drawn: a filled chip, an outlined chip, coloured text or monospaced digits. */
export interface CellLook {
  look: 'fill' | 'line' | 'text' | 'mono';
  color?: string;
}

const words = (text: string) =>
  text.trim().toLowerCase().replace(/[-_]+/g, ' ').replace(/\s+/g, ' ');

const D = DIFFICULTY_COLORS;
/** Between the site's steps: "Medium-Easy" (owner's sheet) and 稍微困难 ("slightly hard"). */
const MEDIUM_EASY = '#cfd925';
const SLIGHTLY_HARD = '#fbaf2a';
/** Difficulty as the author wrote it (translated or not), from relaxed (green) to demanding (red). */
const DIFFICULTY_WORDS: Readonly<Record<string, string>> = {
  'brain afk': D['brain-afk'],
  brainafk: D['brain-afk'],
  'very easy': D['very-easy'],
  'muito fácil': D['very-easy'],
  easy: D.easy,
  fácil: D.easy,
  'medium easy': MEDIUM_EASY,
  'médio fácil': MEDIUM_EASY,
  medium: D.medium,
  médio: D.medium,
  normal: D.medium,
  'slightly hard': SLIGHTLY_HARD,
  'um pouco difícil': SLIGHTLY_HARD,
  hard: D.hard,
  difícil: D.hard,
  'very hard': D.death,
  'muito difícil': D.death,
  death: D.death,
};

/** Tiers: the site's own colours; LetzeLU's lap bands (Meta, Offmeta, Decent…) on the same scale. */
const TIER_WORDS: Readonly<Record<string, string>> = {
  'meta+': TIER_COLORS['meta-plus'],
  meta: TIER_COLORS.meta,
  't0.5': TIER_COLORS['t0.5'],
  t1: TIER_COLORS.t1,
  't1.5': TIER_COLORS['t1.5'],
  t2: TIER_COLORS.t2,
  t3: TIER_COLORS.t3,
  offmeta: PLATFORM_TIER_COLORS['off-meta'],
  'off meta': PLATFORM_TIER_COLORS['off-meta'],
  decent: TIER_COLORS.t1,
  average: TIER_COLORS.t2,
  slow: TIER_COLORS.t3,
};

export const SURFACE_COLORS = { road: '#8fa7bf', dirt: '#c98a4b', cross: '#7cb342' } as const;
export const DRIVETRAIN_COLORS = { AWD: '#5cc8ff', RWD: '#ff8a5c', FWD: '#c9a0ff' } as const;

/** The colour of a tier cell ("Meta+", "T0.5", "Meta < 59.5"), if it names a tier. */
export const tierColor = (text: string): string | undefined => {
  const first =
    words(text)
      .replace(/^(off) (meta)/, '$1$2')
      .split(' ')[0] ?? '';
  return TIER_WORDS[first];
};

export const difficultyColor = (text: string): string | undefined => DIFFICULTY_WORDS[words(text)];

export const surfaceColor = (text: string): string | undefined => {
  // "Dirt/CC": the first surface named.
  const t = words(text.split('/')[0] ?? '');
  if (/^(road|road and street|asfalto|asfalto e rua|rua|street|tarmac)$/.test(t)) {
    return SURFACE_COLORS.road;
  }
  if (/^(dirt|terra|rally)$/.test(t)) return SURFACE_COLORS.dirt;
  if (/^(cc|cross ?country|off ?road)$/.test(t)) return SURFACE_COLORS.cross;
  return undefined;
};

/** How a cell of a column of this kind is drawn; undefined → plain text. */
export function cellLook(kind: ColumnKind | undefined, text: string): CellLook | undefined {
  if (!kind || !text || text.includes('\n') || text.length > 24) return undefined;
  const color = (() => {
    switch (kind) {
      case 'class': {
        const c = parseClass(text);
        return c && CLASS_COLORS[c];
      }
      case 'tier':
        return tierColor(text);
      case 'difficulty':
        return difficultyColor(text);
      case 'surface':
        return surfaceColor(text);
      case 'drivetrain': {
        const d = parseDrivetrain(text);
        return d && words(text) === d.toLowerCase() ? DRIVETRAIN_COLORS[d] : undefined;
      }
      default:
        return undefined;
    }
  })();
  if (kind === 'lap')
    return /^\d{0,2}:?\d{1,2}\.\d{1,3}$/.test(text) ? { look: 'mono' } : undefined;
  if (!color) return undefined;
  const look = kind === 'class' || kind === 'tier' ? 'fill' : kind === 'surface' ? 'line' : 'text';
  return { look, color };
}

/** The page's rows with their reading aids. */
export interface MirrorRowView {
  /** Tune number (1, 2, 3…) in tabs that list tunes. */
  number?: number;
  /** Colour of the tier the row sits under: a bar on its left edge. */
  band?: string;
  /** Alternate shading, one shade per car (a car and its extra tuner rows share it). */
  shaded: boolean;
}

/**
 * Numbers, tier bars and shading of a table tab. A tab lists tunes when its rows have tuners or
 * share codes; each row with a car, a tuner or a code is then one tune, numbered in the
 * original's order (a car's extra tuner rows are tunes too).
 */
export function rowViews(
  tab: MirrorTab,
  kinds: readonly (ColumnKind | undefined)[],
): MirrorRowView[] {
  const text = (c: MirrorCell | undefined) =>
    c === undefined ? '' : typeof c === 'string' ? c : c['pt-br'];
  const tierCol = kinds.indexOf('tier');
  const listsTunes = tab.rows.some(
    (r) =>
      !r.heading &&
      (Object.keys(r.tunerIds ?? {}).length > 0 ||
        r.cells.some((c) => SHARE_CODES.test(text(c))) ||
        kinds.some((k, i) => k === 'tuner' && text(r.cells[i]) !== '')),
  );
  let number = 0;
  let band: string | undefined;
  let shaded = true;
  return tab.rows.map((row) => {
    if (row.heading) {
      band = undefined;
      shaded = true;
      return { shaded: false };
    }
    const tier = tierCol >= 0 ? text(row.cells[tierCol]) : '';
    if (tier) band = tierColor(tier);
    const startsCar = tab.carColumn === undefined || text(row.cells[tab.carColumn]) !== '';
    if (startsCar) shaded = !shaded;
    // A tune: a car, a tuner or a share code (not a placeholder such as Noa's "not rated yet").
    const isTune =
      startsCar && tab.carColumn === undefined
        ? row.cells.some((c) => text(c) !== '')
        : (tab.carColumn !== undefined && text(row.cells[tab.carColumn]) !== '') ||
          Object.keys(row.tunerIds ?? {}).length > 0 ||
          row.cells.some(
            (c, i) => SHARE_CODES.test(text(c)) || (kinds[i] === 'tuner' && text(c) !== ''),
          );
    return {
      number: listsTunes && isTune ? ++number : undefined,
      band: tierCol >= 0 ? band : undefined,
      shaded,
    };
  });
}

/**
 * Columns of long text (tune names, notes): drawn wider, so they do not wrap into tall rows. A
 * column is long when a quarter of its cells pass 24 characters.
 */
export function wideColumns(tab: MirrorTab, locale: Locale): boolean[] {
  const width = Math.max(tab.columns.length, ...tab.rows.map((r) => r.cells.length), 0);
  return Array.from({ length: width }, (_, c) => {
    const lengths = tab.rows
      .filter((r) => !r.heading)
      .map((r) => cellText(locale, r.cells[c]).length)
      .filter((n) => n > 0)
      .sort((a, b) => a - b);
    const upper = lengths[Math.floor(lengths.length * 0.75)] ?? 0;
    return upper > 24;
  });
}
