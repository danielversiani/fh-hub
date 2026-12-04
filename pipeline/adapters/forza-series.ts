import { markdownToText } from '../lib/markdown';
import { collectStrings } from './forza-playlist';
import {
  emptyOutput,
  requireTab,
  type Adapter,
  type RawEventPick,
  type RawPlaylistSeries,
} from './types';

/** The article's entry in the Nuxt payload: "/api/articles/forza-horizon-6-series-8?locale=en". */
const ARTICLE = /^\/api\/articles\/forza-horizon-6-series-(\d+)(?:\?|$)/;

const SEASON_ORDER: readonly RawEventPick['season'][] = ['summer', 'autumn', 'winter', 'spring'];

const MONTHS = [
  'january',
  'february',
  'march',
  'april',
  'may',
  'june',
  'july',
  'august',
  'september',
  'october',
  'november',
  'december',
];

/**
 * "Earn 15 PTS during the Summer season on the 'Horizon Holidays' Festival Playlist Series.
 * Available from December 3 – December 10." The series-wide line has no season and is skipped.
 */
const SEASON_LINE =
  /during the (Summer|Autumn|Winter|Spring) season on the ['‘’"](.+?)['‘’"] Festival Playlist Series\.?\s*Available from ([A-Z][a-z]+ \d{1,2})\s*[-–—]\s*([A-Z][a-z]+ \d{1,2})/i;

export interface SeasonLine {
  season: RawEventPick['season'];
  seriesName: string;
  from: string;
  to: string;
}

export function parseSeasonLine(text: string): SeasonLine | undefined {
  const m = SEASON_LINE.exec(markdownToText(text).replace(/\s+/g, ' '));
  if (!m) return undefined;
  return {
    season: m[1]!.toLowerCase() as RawEventPick['season'],
    seriesName: m[2]!.trim(),
    from: m[3]!,
    to: m[4]!,
  };
}

/**
 * "December 3" as an ISO date near `reference` (the article's publication): a month far before
 * it belongs to the next year ("January 7" published in late December).
 */
export function datedNear(monthDay: string, reference: string): string | undefined {
  const m = /^([A-Za-z]+)\s+(\d{1,2})$/.exec(monthDay.trim());
  const month = m ? MONTHS.indexOf(m[1]!.toLowerCase()) : -1;
  const ref = new Date(reference);
  if (!m || month < 0 || Number.isNaN(ref.getTime())) return undefined;
  const year = ref.getUTCFullYear() + (month < ref.getUTCMonth() - 6 ? 1 : 0);
  return new Date(Date.UTC(year, month, Number(m[2]))).toISOString().slice(0, 10);
}

/**
 * The newest series article on forza.net ("forza-horizon-6-series-<n>", ADR-0027): the series
 * name and each season's dates, published a few days before the series starts. A backup for the
 * playlist table, which can take hours to show a new series.
 */
export const forzaSeries: Adapter = {
  id: 'forza-series',
  parse(input) {
    const out = emptyOutput();
    for (const tab of input.source.tabs) {
      const { data } = requireTab(input, tab.id, 'json');
      const entries = Object.entries(
        ((data as { data?: Record<string, unknown> } | null)?.data ?? {}) as Record<
          string,
          unknown
        >,
      );
      const found = entries.map(([key, node]) => ({ m: ARTICLE.exec(key), node })).find((e) => e.m);
      if (!found) throw new Error(`[${input.source.id}/${tab.id}] series article not found`);
      const article = (found.node as { data?: { publishedAt?: unknown } } | null)?.data;
      const publishedAt =
        typeof article?.publishedAt === 'string' ? article.publishedAt : undefined;

      const lines = new Map<RawEventPick['season'], SeasonLine>();
      for (const text of collectStrings(article)) {
        const line = parseSeasonLine(text);
        if (line && !lines.has(line.season)) lines.set(line.season, line);
      }
      const series: RawPlaylistSeries = {
        series: Number(found.m![1]),
        seriesName: '',
        publishedAt,
        seasons: [],
      };
      for (const season of SEASON_ORDER) {
        const line = lines.get(season);
        if (!line) continue;
        const reference = publishedAt ?? new Date().toISOString();
        const startsOn = datedNear(line.from, reference);
        let endsOn = datedNear(line.to, reference);
        if (!startsOn || !endsOn) {
          out.warnings.push(`${season}: dates not understood ("${line.from} – ${line.to}")`);
          continue;
        }
        // "December 31 – January 7": the end is in the next year.
        if (endsOn < startsOn) endsOn = `${Number(endsOn.slice(0, 4)) + 1}${endsOn.slice(4)}`;
        series.seriesName ||= line.seriesName;
        series.seasons.push({ season, startsOn, endsOn });
      }
      if (series.seasons.length) out.playlistSeries.push(series);
      else out.warnings.push(`series ${series.series}: no season dates found in the article`);
    }
    return out;
  },
};
