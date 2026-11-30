import type { Tier } from '../../pipeline/schema/enums';
import { loadChanges, loadHighlights, loadList, loadSourceStatus, maps } from './data';
import { TIER_LABELS } from './ui';

/** A label as the source writes it; `tier` when it is Noa Miyako's scale (coloured chip). */
export interface NewsChip {
  label: string;
  tier?: Tier;
}

/** One update of a reference source, already in the source's own words. */
export interface NewsItem {
  carId: string;
  cls: string | null;
  surface: string | null;
  /** Day of the update (YYYY-MM-DD). */
  date: string;
  kind: string;
  magnitude: number;
  before?: NewsChip;
  after?: NewsChip;
  tuners?: string;
  /** Tuners of the entry (finds the updated tune among the site's tunes). */
  tunerIds?: readonly string[];
  /** The tune itself, when the update is a tune added to the source. */
  tuneId?: string;
}

/** The updates of one reference source. */
export interface NewsBlock {
  id: string;
  /** The author, as the community calls the source. */
  title: string;
  url: string;
  /** When the source last changed (ISO), if known. */
  checkedAt?: string;
  /** Day of its newest update (YYYY-MM-DD). */
  newest: string;
  /** One per car × class × surface, the latest change; bigger changes first. */
  items: NewsItem[];
  /** Earlier changes of the same car × class × surface, newest first. */
  history: NewsItem[];
}

/** Short names: the author, as the community calls each source. */
const SHORT: Record<string, string> = {
  'noa-miyako': 'Noa Miyako',
  fhstats: 'fhstats',
  logikj: 'LogikJ',
  'attax-johnson': 'Attax Johnson',
  kleis: 'kleis',
  'letzelu-shirakawa': 'LetzeLU',
  'k1z-gray': 'K1Z Gray',
};
const DAY = 86_400_000;
const daysBefore = (iso: string, n: number) =>
  new Date(Date.parse(iso) - n * DAY).toISOString().slice(0, 10);

/** Weight of a community-list label ("Meta+", "Strong"…), for the "bigger update first" rule. */
const labelPoints = (label: string | undefined) =>
  !label
    ? 1
    : /meta\s*\+|s\+/i.test(label)
      ? 5
      : /^meta|\bmeta\b/i.test(label)
        ? 4
        : /strong/i.test(label)
          ? 3
          : 2;

/**
 * More changes than this from one source in one sync are our own processing (a new source, a
 * tuner leaving, a name fix), not the author's update: left out.
 */
const BULK = 25;
// The Forza Paddock's own sheet (ADR-0020) shows up only inside the site (tune list, car cards),
// not as an update of a reference list (owner, 2026-11-14).
const INTERNAL_SOURCES = new Set(['forza-paddock']);

/**
 * Updates of every reference source (owner: the site is an aggregator, and every source gets the
 * same look and the same ordering rules), for the home page and for the Windows app
 * (/data/news.json). Every update counts, up or down (owner): last 14 days before the source's
 * newest update; bigger changes first; one card per car × class × surface; no limit per source.
 * Changes are told in the source's own words (its tiers, labels and tune names), not ours.
 *
 * @param today The day the site is built (YYYY-MM-DD).
 */
export function buildNews(today: string): NewsBlock[] {
  const { tuners } = maps();
  const statuses = new Map(loadSourceStatus().map((st) => [st.id, st]));
  const tunerNames = (ids: readonly string[]) =>
    ids.map((id) => tuners.get(id)?.displayName ?? id).join(', ') || undefined;

  const news = new Map<string, NewsItem[]>();
  const add = (id: string, n: NewsItem) => news.set(id, [...(news.get(id) ?? []), n]);

  // Noa Miyako: the meta table's own update log and tier changes (highlights.json).
  for (const h of loadHighlights()) {
    add(h.sourceId, {
      carId: h.carId,
      cls: h.class,
      surface: h.surface,
      date: h.date,
      kind: h.kind,
      magnitude: h.magnitude,
      before: h.previousTier
        ? { label: TIER_LABELS[h.previousTier], tier: h.previousTier }
        : undefined,
      after: { label: TIER_LABELS[h.tier], tier: h.tier },
      tuners: tunerNames(h.tunerIds),
      tunerIds: h.tunerIds,
    });
  }

  // Every other source: entries and tunes added or moved up, from the change log.
  const recent = loadChanges().filter(
    (c) =>
      c.sourceId &&
      c.sourceId !== 'noa-miyako' &&
      !INTERNAL_SOURCES.has(c.sourceId) &&
      c.at.slice(0, 10) >= daysBefore(today, 14),
  );
  const batch = (c: (typeof recent)[number]) => `${c.sourceId}|${c.at}|${c.entity.type}`;
  const batchSize = new Map<string, number>();
  for (const c of recent) batchSize.set(batch(c), (batchSize.get(batch(c)) ?? 0) + 1);
  // A tune removed and added for the same car in the same window is a re-read, not news.
  const reread = new Set<string>();
  const seenKind = new Map<string, Set<string>>();
  for (const c of recent) {
    const k = `${c.sourceId}|${c.entity.type}|${c.carId}|${c.class}|${c.surface}|${c.after ?? c.before ?? ''}`;
    seenKind.set(k, (seenKind.get(k) ?? new Set()).add(c.kind));
    if (seenKind.get(k)!.has('added') && seenKind.get(k)!.has('removed')) reread.add(k);
  }
  for (const c of recent) {
    if ((batchSize.get(batch(c)) ?? 0) > BULK) continue;
    const k = `${c.sourceId}|${c.entity.type}|${c.carId}|${c.class}|${c.surface}|${c.after ?? c.before ?? ''}`;
    if (reread.has(k)) continue;
    // Noa Miyako's tier moves and new entries come from highlights.json; only its removals here.
    if (c.entity.type === 'meta-ranking' && c.kind !== 'removed') continue;
    const isTune = c.entity.type === 'tune';
    const noaTier = (v: string | undefined) =>
      c.entity.type === 'meta-ranking' && v && v in TIER_LABELS
        ? { label: TIER_LABELS[v as keyof typeof TIER_LABELS], tier: v as keyof typeof TIER_LABELS }
        : v
          ? { label: v }
          : undefined;
    const removed = c.kind === 'removed';
    add(c.sourceId!, {
      carId: c.carId,
      cls: c.class,
      surface: c.surface,
      date: c.at.slice(0, 10),
      kind: isTune
        ? removed
          ? 'tune-removed'
          : 'tune-added'
        : removed
          ? 'list-removed'
          : c.kind === 'added'
            ? 'list-added'
            : c.kind,
      // Size of the change, up or down: a move of several levels beats a new tune.
      magnitude: isTune
        ? 1
        : c.kind === 'tier-up' || c.kind === 'tier-down'
          ? 3 +
            Math.abs(labelPoints(c.after) - labelPoints(c.before)) +
            labelPoints(c.after ?? c.before)
          : 2 + labelPoints(c.after ?? c.before),
      before: !isTune && c.before ? noaTier(c.before) : undefined,
      after: removed && !isTune ? undefined : noaTier(c.after ?? c.before),
      tuneId: isTune ? c.entity.id : undefined,
    });
  }
  // Lists that date their own entries (fhstats): entries updated in the window.
  for (const id of ['fhstats', 'logikj', 'attax-johnson']) {
    for (const e of loadList(id)) {
      if (!e.date || e.date < daysBefore(today, 14)) continue;
      add(id, {
        carId: e.carId,
        cls: e.class,
        surface: e.surface,
        date: e.date,
        kind: 'tune-update',
        magnitude: labelPoints(e.label),
        after: { label: e.label },
        tuners: tunerNames(e.tunerIds),
        tunerIds: e.tunerIds,
      });
    }
  }

  return [...news]
    .map(([id, list]) => {
      const newest = list.reduce((max, n) => (n.date > max ? n.date : max), '');
      const cutoff = daysBefore(newest, 14);
      const seen = new Set<string>();
      const slot = (n: NewsItem) => `${n.carId}|${n.cls}|${n.surface}`;
      // Per car × class × surface, the latest change is the current state (a car can go down and
      // back up in the same week) and gets a card; the earlier ones go to a short history list
      // (owner: they are interesting history). Cards: bigger changes first.
      const recentFirst = list
        .filter((n) => n.date >= cutoff)
        .sort((a, b) => b.date.localeCompare(a.date));
      const history: NewsItem[] = [];
      const latest = recentFirst.filter((n) => {
        if (seen.has(slot(n))) return (history.push(n), false);
        seen.add(slot(n));
        return true;
      });
      const items = latest.sort(
        (a, b) => b.magnitude - a.magnitude || b.date.localeCompare(a.date),
      );
      const status = statuses.get(id);
      return { id, status, items, history, newest };
    })
    .filter((b) => b.status && b.status.public !== false && b.items.length > 0)
    .sort((a, b) => b.newest.localeCompare(a.newest) || a.id.localeCompare(b.id))
    .map(({ id, status, items, history, newest }) => ({
      id,
      title: SHORT[id] ?? status!.name,
      url: status!.url,
      checkedAt: status!.lastChangedAt,
      newest,
      items,
      history,
    }));
}
