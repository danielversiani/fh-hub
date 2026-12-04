import type {
  EventPickKind,
  RawBackupEvent,
  RawEventPick,
  RawPlaylistSeries,
} from '../adapters/types';
import { normalizeName } from '../lib/text';
import { eventCategory, eventId } from '../normalize/playlist';
import { parseRoute, type Requirement, type RequirementParser } from '../normalize/requirement';
import type { PlaylistEvent, PlaylistSeason } from '../schema/entities';
import type { Discipline, Surface } from '../schema/enums';

/** forza.net's event type for each kind of event a backup source writes. */
export const OFFICIAL_TYPE: Readonly<Record<EventPickKind, string>> = {
  championship: 'Championship',
  trial: 'Horizon Life - The Trial',
  'weekly-challenge': 'Weekly Challenge',
  'time-attack': 'Horizon Life - Time Attack',
  'speed-trap': 'PR Stunt - Speed Trap',
  'speed-zone': 'PR Stunt - Speed Zone',
  'drift-zone': 'PR Stunt - Drift Zone',
  'danger-sign': 'PR Stunt - Danger Sign',
  drag: 'Horizon Life - Drag Meet',
  trailblazer: 'PR Stunt - Trailblazer',
};
const BACKUP_TYPES = new Set(Object.values(OFFICIAL_TYPE));

/** "Road Sprint", "Street", "CC"… (written next to the kind) → surface and discipline. */
export function surfaceOf(
  text: string | undefined,
): { surface: Surface; discipline?: Discipline } | undefined {
  const t = (text ?? '').toLowerCase();
  if (/street/.test(t)) return { surface: 'road', discipline: 'street' };
  if (/touge/.test(t)) return { surface: 'road', discipline: 'touge' };
  if (/\bcc\b|cross/.test(t)) return { surface: 'cross-country' };
  if (/dirt/.test(t)) return { surface: 'dirt' };
  if (/road/.test(t)) {
    const discipline = /circuit/.test(t) ? 'circuit' : /sprint/.test(t) ? 'sprint' : undefined;
    return { surface: 'road', discipline };
  }
  return undefined;
}

/** forza.net names every time attack "<place> Time Attack"; LogikJ writes the place only. */
export const officialName = (kind: EventPickKind, name: string): string =>
  kind === 'time-attack' && !/time attack$/i.test(name) ? `${name} Time Attack` : name;

const SEASON_ORDER: readonly RawEventPick['season'][] = ['summer', 'autumn', 'winter', 'spring'];
const weekIndex = (series: number, season: string) =>
  series * 4 + SEASON_ORDER.indexOf(season as RawEventPick['season']);
const weekId = (series: number, season: string) => `s${String(series).padStart(2, '0')}-${season}`;

const DAY = 86_400_000;
const addDays = (date: string, days: number) =>
  new Date(Date.parse(`${date}T00:00:00Z`) + days * DAY).toISOString().slice(0, 10);

export interface BackupInput {
  /** The official table's seasons and events (ADR-0009). */
  seasons: readonly PlaylistSeason[];
  events: readonly PlaylistEvent[];
  /** Series articles and backup events, in source order (the first source wins a week). */
  series: readonly { sourceId: string; series: RawPlaylistSeries }[];
  backupEvents: readonly { sourceId: string; event: RawBackupEvent }[];
  requirements: RequirementParser;
}

export interface BackupOutput {
  /** Weeks after the official table's last one, with `backup` saying where they came from. */
  seasons: PlaylistSeason[];
  events: PlaylistEvent[];
  /** Where a backup and the official table disagree, for weeks both have. */
  diffs: { sourceId: string; raw: string }[];
  unparsed: { sourceId: string; raw: string }[];
}

/**
 * Provisional weeks (ADR-0027): a week the official table does not have yet gets its name and
 * dates from the series article and its events from one backup source. The official table always
 * wins: only weeks after its last one are built, so they disappear as soon as it has them.
 */
export function buildBackupWeeks(input: BackupInput): BackupOutput {
  const out: BackupOutput = { seasons: [], events: [], diffs: [], unparsed: [] };

  const officialEnd = new Map<number, string>();
  let lastOfficial = -Infinity;
  let order = -1;
  for (const s of input.seasons) {
    const index = weekIndex(s.series, s.season);
    lastOfficial = Math.max(lastOfficial, index);
    order = Math.max(order, s.order);
    if (s.endsOn) officialEnd.set(index, s.endsOn);
  }

  const articles = new Map<string, { sourceId: string; name: string; from: string; to: string }>();
  const seriesNames = new Map<number, string>();
  for (const { sourceId, series } of input.series) {
    if (!seriesNames.has(series.series)) seriesNames.set(series.series, series.seriesName);
    for (const s of series.seasons) {
      const id = weekId(series.series, s.season);
      if (!articles.has(id)) {
        articles.set(id, { sourceId, name: series.seriesName, from: s.startsOn, to: s.endsOn });
      }
    }
  }
  const weeks = new Map<string, { sourceId: string; events: RawBackupEvent[] }>();
  for (const { sourceId, event } of input.backupEvents) {
    const id = weekId(event.series, event.season);
    const week = weeks.get(id) ?? { sourceId, events: [] };
    if (week.sourceId !== sourceId) continue; // one source per week, no mixed lists
    week.events.push(event);
    weeks.set(id, week);
  }

  compareWithOfficial(input, articles, weeks, out);

  const official = new Set(input.seasons.map((s) => s.id));
  const candidates = [...new Set([...articles.keys(), ...weeks.keys()])]
    .map((id) => {
      const [, series, season] = /^s(\d+)-(\w+)$/.exec(id)!;
      return { id, series: Number(series), season: season as RawEventPick['season'] };
    })
    .filter((w) => !official.has(w.id) && weekIndex(w.series, w.season) > lastOfficial)
    .sort((a, b) => weekIndex(a.series, a.season) - weekIndex(b.series, b.season));

  const ends = new Map(officialEnd);
  for (const w of candidates) {
    const index = weekIndex(w.series, w.season);
    const article = articles.get(w.id);
    const week = weeks.get(w.id);
    // Without the article, the week follows the one before it (every week lasts 7 days).
    const previousEnd = ends.get(index - 1);
    const startsOn = article?.from ?? previousEnd;
    const endsOn = article?.to ?? (previousEnd ? addDays(previousEnd, 7) : undefined);
    if (endsOn) ends.set(index, endsOn);
    const seriesId = `s${String(w.series).padStart(2, '0')}`;
    out.seasons.push({
      id: w.id,
      seriesId,
      series: w.series,
      seriesName:
        article?.name ??
        seriesNames.get(w.series) ??
        input.seasons.find((s) => s.series === w.series)?.seriesName ??
        '',
      season: w.season,
      order: ++order,
      startsOn,
      endsOn,
      datesDerived: !article,
      current: false,
      backup: { dates: article?.sourceId, events: week?.sourceId },
    });
    if (!week) continue;
    const seen = new Map<string, number>();
    for (const e of week.events) {
      const event = toEvent(w.id, seriesId, e, input.requirements);
      const n = (seen.get(event.id) ?? 0) + 1;
      seen.set(event.id, n);
      if (n > 1) event.id = `${event.id}-${n}`;
      if (event.requirement.status === 'unparsed') {
        out.unparsed.push({ sourceId: week.sourceId, raw: `${event.type}: ${e.requirement}` });
      }
      out.events.push(event);
    }
  }
  return out;
}

function toEvent(
  seasonId: string,
  seriesId: string,
  e: RawBackupEvent,
  requirements: RequirementParser,
): PlaylistEvent {
  const type = OFFICIAL_TYPE[e.kind];
  const byType = parseRoute(type, '');
  const written =
    e.kind === 'championship' || e.kind === 'trial' ? surfaceOf(e.surfaceText) : undefined;
  return {
    id: eventId(seasonId, type, officialName(e.kind, e.name)),
    seasonId,
    seriesId,
    type,
    category: eventCategory(type),
    name: officialName(e.kind, e.name),
    requirementRaw: e.requirement,
    requirement: requirements.parse(type, e.requirement),
    routeRaw: '',
    routes: [],
    surface: written?.surface ?? byType.surface,
    discipline: written?.discipline ?? byType.discipline,
    row: e.row,
  };
}

const words = (text: string) =>
  new Set(
    normalizeName(text)
      .split(' ')
      .filter((w) => w.length > 2),
  );
const overlap = (a: string, b: string) => {
  const wa = words(a);
  return [...words(b)].filter((w) => wa.has(w)).length;
};
const sameSet = (a: readonly string[] = [], b: readonly string[] = []) =>
  a.length === b.length && a.every((x) => b.includes(x));

/** Same car rule: class, allowed cars and (when the backup states one) the target. */
function sameRule(
  backup: { raw: string; rule: Requirement },
  official: { raw: string; rule: Requirement },
): boolean {
  // A rule our parser does not read yet: compared as written.
  if (backup.rule.status === 'unparsed' || official.rule.status === 'unparsed') {
    return normalizeName(backup.raw) === normalizeName(official.raw);
  }
  const [b, o] = [backup.rule, official.rule];
  if (b.class !== o.class) return false;
  if ((b.carIds || o.carIds) && !sameSet(b.carIds, o.carIds)) return false;
  // LogikJ rounds targets ("722 feet" for 721.8).
  const [bt, ot] = [b.target?.value, o.target?.value];
  return bt === undefined || (ot !== undefined && Math.abs(bt - ot) <= Math.max(1, ot * 0.01));
}

/**
 * For weeks both a backup and the official table have: what the backup got wrong or missed, to
 * measure how far it can be trusted (data/review/playlist-backup-diff.json).
 */
function compareWithOfficial(
  input: BackupInput,
  articles: ReadonlyMap<string, { sourceId: string; name: string; from: string; to: string }>,
  weeks: ReadonlyMap<string, { sourceId: string; events: RawBackupEvent[] }>,
  out: BackupOutput,
): void {
  for (const season of input.seasons) {
    const article = articles.get(season.id);
    if (article) {
      if (normalizeName(article.name) !== normalizeName(season.seriesName)) {
        out.diffs.push({
          sourceId: article.sourceId,
          raw: `${season.id}: series "${article.name}" ≠ "${season.seriesName}"`,
        });
      }
      if (season.startsOn && (article.from !== season.startsOn || article.to !== season.endsOn)) {
        out.diffs.push({
          sourceId: article.sourceId,
          raw: `${season.id}: dates ${article.from}–${article.to} ≠ ${season.startsOn}–${season.endsOn}`,
        });
      }
    }

    const week = weeks.get(season.id);
    if (!week) continue;
    const pool = input.events.filter((e) => e.seasonId === season.id && BACKUP_TYPES.has(e.type));
    for (const b of week.events) {
      const type = OFFICIAL_TYPE[b.kind];
      const backup = { raw: b.requirement, rule: input.requirements.parse(type, b.requirement) };
      const same = pool.filter((e) => e.type === type);
      const ranked = [...same].sort((x, y) => overlap(y.name, b.name) - overlap(x.name, b.name));
      const byRule = same.filter((e) =>
        sameRule(backup, { raw: e.requirementRaw, rule: e.requirement }),
      );
      // The name decides; without one (LogikJ leaves some blank), a single event with the same rule.
      const match =
        same.length === 1 ||
        (ranked.length > 1 && overlap(ranked[0]!.name, b.name) > overlap(ranked[1]!.name, b.name))
          ? ranked[0]
          : byRule.length === 1
            ? byRule[0]
            : undefined;
      const label = `${season.id} · ${type}`;
      if (!match) {
        out.diffs.push({ sourceId: week.sourceId, raw: `${label}: extra "${b.name}"` });
        continue;
      }
      pool.splice(pool.indexOf(match), 1);
      const name = officialName(b.kind, b.name);
      if (normalizeName(match.name) !== normalizeName(name)) {
        out.diffs.push({
          sourceId: week.sourceId,
          raw: `${label}: name "${name}" ≠ "${match.name}"`,
        });
      }
      if (!sameRule(backup, { raw: match.requirementRaw, rule: match.requirement })) {
        out.diffs.push({
          sourceId: week.sourceId,
          raw: `${label} "${match.name}": rule "${b.requirement}" ≠ "${match.requirementRaw}"`,
        });
      }
    }
    for (const missed of pool) {
      out.diffs.push({
        sourceId: week.sourceId,
        raw: `${season.id} · ${missed.type}: missing "${missed.name}"`,
      });
    }
  }
}
