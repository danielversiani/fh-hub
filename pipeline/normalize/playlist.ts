import type { RawPlaylist } from '../adapters/types';
import { slugify } from '../lib/text';
import type { Season } from '../schema/enums';
import type { PlaylistSeason } from '../schema/entities';

export interface SeasonLabel {
  id: string;
  seriesId: string;
  series: number;
  seriesName: string;
  season?: Season;
}

/** "S07 City Life - Summer" → s07-summer; "S07 City Life" (series-wide rows) → s07. */
export function parseSeasonLabel(label: string): SeasonLabel | undefined {
  const m = /^S(\d{1,3})\s+(.+?)(?:\s+-\s+(Summer|Autumn|Winter|Spring))?$/i.exec(label.trim());
  if (!m) return undefined;
  const series = Number(m[1]);
  const seriesId = `s${String(series).padStart(2, '0')}`;
  const season = m[3]?.toLowerCase() as Season | undefined;
  return {
    id: season ? `${seriesId}-${season}` : seriesId,
    seriesId,
    series,
    seriesName: m[2]!,
    season,
  };
}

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

const SEASON_ORDER: readonly Season[] = ['summer', 'autumn', 'winter', 'spring'];

const isoDate = (d: Date) => d.toISOString().slice(0, 10);
const DAY = 86_400_000;

/**
 * Seasons in table order with dates. forza.net only states the LIVE season's last day
 * ("available through November 12"); every season lasts one week, so the other dates are
 * derived from the table order and flagged `datesDerived`.
 */
export function buildSeasons(playlist: RawPlaylist): PlaylistSeason[] {
  // Calendar order, not table order: each series runs Summer → Autumn → Winter → Spring (the
  // table lists them in another order, which put the derived dates of other weeks off).
  const labels = [...new Set(playlist.rows.map((r) => r.seasonLabel))]
    .map(parseSeasonLabel)
    .filter((l): l is SeasonLabel & { season: Season } => Boolean(l?.season))
    .sort(
      (a, b) =>
        a.series - b.series || SEASON_ORDER.indexOf(a.season) - SEASON_ORDER.indexOf(b.season),
    );

  const current = playlist.currentSeasonLabel?.toLowerCase();
  const currentIndex = current
    ? labels.findIndex((l) => `${l.seriesName} - ${l.season}`.toLowerCase() === current)
    : -1;

  let currentEnd: Date | undefined;
  const ends = /^([A-Za-z]+)\s+(\d{1,2})$/.exec(playlist.currentSeasonEnds ?? '');
  const month = ends ? MONTHS.indexOf(ends[1]!.toLowerCase()) : -1;
  if (ends && month >= 0) {
    const reference = new Date(playlist.updatedAt ?? Date.now());
    let year = reference.getUTCFullYear();
    // "through January 7" published in late December belongs to the next year.
    if (month < reference.getUTCMonth() - 6) year += 1;
    currentEnd = new Date(Date.UTC(year, month, Number(ends[2])));
  }

  return labels.map((label, index) => {
    const known = currentEnd && currentIndex >= 0;
    const end = known
      ? new Date(currentEnd!.getTime() + (index - currentIndex) * 7 * DAY)
      : undefined;
    return {
      id: label.id,
      seriesId: label.seriesId,
      series: label.series,
      seriesName: label.seriesName,
      season: label.season,
      order: index,
      startsOn: end ? isoDate(new Date(end.getTime() - 7 * DAY)) : undefined,
      endsOn: end ? isoDate(end) : undefined,
      datesDerived: index !== currentIndex,
      current: index === currentIndex,
    };
  });
}

/**
 * Approximate time of the weekly playlist change (Thursdays, ARCHITECTURE §5): a season dated
 * "until December 3" is live until December 3 at this time.
 */
export const WEEKLY_RESET_UTC = '14:30:00Z';

/** The moment a season date (`startsOn` or `endsOn`) turns over: that day at the weekly reset. */
export const seasonBoundary = (date: string): number => Date.parse(`${date}T${WEEKLY_RESET_UTC}`);

/**
 * The season live at `now`. forza.net can take a while to switch after Thursday's change: once
 * the season it names is over, the one whose dates cover `now` takes its place (owner,
 * 2026-11-14). While forza.net has no row for the new week, the ended season is returned.
 */
export function liveSeason(
  seasons: readonly PlaylistSeason[],
  now: Date,
): PlaylistSeason | undefined {
  const flagged = seasons.find((s) => s.current);
  const t = now.getTime();
  if (!flagged?.endsOn || t < seasonBoundary(flagged.endsOn)) return flagged;
  const next = seasons.find(
    (s) =>
      s.startsOn && s.endsOn && seasonBoundary(s.startsOn) <= t && t < seasonBoundary(s.endsOn),
  );
  return next ? { ...next, current: true } : flagged;
}

/**
 * The seasons with `current` moved to the live one (`liveSeason`). The data then follows the week
 * in the game, not forza.net's header, which can stay on the old week for days (on 2026-12-15 it
 * still said "Summer, ends December 10", five days into autumn). Written by every sync, so the
 * first sync after Thursday's reset changes the data and the site is rebuilt on the new week.
 */
export function withLiveSeason(seasons: readonly PlaylistSeason[], now: Date): PlaylistSeason[] {
  const live = liveSeason(seasons, now);
  if (!live) return [...seasons];
  return seasons.map((s) =>
    s.current === (s.id === live.id) ? s : { ...s, current: s.id === live.id },
  );
}

/** The scheduled sync starts checking forza.net for the next week this long before it is due. */
export const WATCH_BEFORE_MS = 48 * 3_600_000;
/** It stops after this long without a new week: by then forza.net has probably changed. */
export const WATCH_AFTER_MS = 7 * DAY;

/**
 * - `idle`: nothing to wait for; the scheduled sync runs on GitHub's timetable only.
 * - `watch`: the live week ends within 48 h: forza.net is checked every 30 min.
 * - `late`: the live week is over, or only provisional (ADR-0027), and forza.net does not have
 *   the new one: forza.net and the backup sources are checked every 30 min.
 */
export type WatchState = 'idle' | 'watch' | 'late';

export interface PlaylistWatch {
  state: WatchState;
  reason: string;
}

const utc = (ms: number) => `${new Date(ms).toISOString().slice(0, 16).replace('T', ' ')} UTC`;

/**
 * What the scheduled sync should do about the next playlist week (.github/scripts/sync.sh): keep
 * checking from 48 h before the live season ends until the official table has the new week (a
 * provisional week from the backups does not count), for at most 7 days after. GitHub starts
 * the hourly schedule only a few times a day, so without this the new week could reach the site
 * a day late.
 */
export function playlistWatch(seasons: readonly PlaylistSeason[], now: Date): PlaylistWatch {
  const live = liveSeason(seasons, now);
  const t = now.getTime();
  if (live?.backup && live.startsOn) {
    const start = seasonBoundary(live.startsOn);
    const from = [live.backup.dates, live.backup.events].filter(Boolean).join(' + ');
    if (t - start <= WATCH_AFTER_MS) {
      return {
        state: 'late',
        reason: `${live.id} is provisional (${from}); checking forza.net and the backups`,
      };
    }
    return {
      state: 'idle',
      reason: `${live.id} started ${utc(start)} and is still provisional; check the source (RUNBOOK §1b)`,
    };
  }
  if (!live?.endsOn) return { state: 'idle', reason: 'the live season is unknown' };
  const end = seasonBoundary(live.endsOn);
  if (t < end - WATCH_BEFORE_MS) {
    return {
      state: 'idle',
      reason: `${live.id} ends ${utc(end)}; watching from ${utc(end - WATCH_BEFORE_MS)}`,
    };
  }
  if (t < end) {
    return {
      state: 'watch',
      reason: `${live.id} ends ${utc(end)}; checking forza.net for the next week`,
    };
  }
  if (t - end <= WATCH_AFTER_MS) {
    return {
      state: 'late',
      reason: `${live.id} ended ${utc(end)}; the next week is not on forza.net yet`,
    };
  }
  return {
    state: 'idle',
    reason: `${live.id} ended ${utc(end)} and forza.net still has no next week; check the source (RUNBOOK §1b)`,
  };
}

export type EventCategory =
  | 'championship'
  | 'trial'
  | 'weekly-challenge'
  | 'daily-challenge'
  | 'pr-stunt'
  | 'horizon-life'
  | 'rivals'
  | 'online'
  | 'photo'
  | 'treasure-hunt'
  | 'reward'
  | 'other';

export function eventCategory(type: string): EventCategory {
  if (type === 'Championship') return 'championship';
  if (/The Trial/.test(type)) return 'trial';
  if (type === 'Weekly Challenge') return 'weekly-challenge';
  if (type === 'Daily Challenge') return 'daily-challenge';
  if (/^PR Stunt/.test(type)) return 'pr-stunt';
  if (/^Horizon Life/.test(type)) return 'horizon-life';
  if (/Rivals/.test(type)) return 'rivals';
  if (/^Horizon Play|Hide & Seek|Stunt Party/.test(type)) return 'online';
  if (/Photo/.test(type)) return 'photo';
  if (/Treasure/.test(type)) return 'treasure-hunt';
  if (/Reward|Gift|Badge/.test(type)) return 'reward';
  return 'other';
}

export const eventId = (seasonId: string, type: string, name: string): string =>
  `${seasonId}--${slugify(type)}--${slugify(name) || 'event'}`;
