import path from 'node:path';
import { loadChampionships } from '../../pipeline/config';
import type {
  Championship,
  ChampionshipsFile,
  CustomEvent,
  CustomEventEntry,
} from '../../pipeline/schema/entities';
import { CLASS_MAX_PI, type CarClass } from '../../pipeline/schema/enums';
import { slugify } from '../../pipeline/lib/text';
import type { Locale } from '../i18n';
import { loadCustomEvents } from './data';
import { CLASS_ORDER } from './ui';

/** A championship page: the site's own words (by hand) joined with the organizer's sheet. */
export interface ChampionshipView {
  id: string;
  name: string;
  organizer: string;
  /** Texts written by hand; missing for a cup that has just appeared in the sheet. */
  text?: Championship;
  /** The organizer's sheet it comes from; missing for a championship with rules only. */
  sourceId?: string;
  packs: { id: string; name: string; cars: CustomEventEntry[] }[];
  cars: CustomEventEntry[];
  cops: CustomEventEntry[];
  routes: CustomEventEntry[];
}

/** "Tier 1 car pack (NFS Legends)" → "NFS Legends"; any other title stays as written. */
export const packTheme = (title: string): string =>
  /\bpack\b.*?\((.+)\)\s*$/i.exec(title)?.[1]?.trim() ?? title;

export function groupName(file: ChampionshipsFile, locale: Locale, title: string): string {
  const theme = packTheme(title);
  return file.groups[theme]?.[locale] ?? theme;
}

const isRacer = (e: CustomEventEntry) => e.kind === 'car' && e.role !== 'cop';

/** Hand-written championships first, in their order; then the ones only the sheets have. */
export function joinChampionships(
  file: ChampionshipsFile,
  events: readonly CustomEvent[],
): ChampionshipView[] {
  const cups = events.filter((e) => e.kind !== 'tracks');
  const view = (id: string, text?: Championship, event?: CustomEvent): ChampionshipView => {
    const groups = (event?.groups ?? []).map((g) => ({
      ...g,
      entries: g.entries.map((e) => ({
        ...e,
        tunedBy: e.tunedBy ?? text?.tuners[e.tuneCode ?? ''],
      })),
    }));
    const entries = groups.flatMap((g) => g.entries);
    return {
      id,
      name: text?.name ?? event?.name ?? id,
      organizer: event?.organizer ?? file.organizers[0]?.name ?? '',
      text,
      sourceId: event?.sourceId,
      packs: groups
        .map((g) => ({
          id: slugify(packTheme(g.name)),
          name: g.name,
          cars: g.entries.filter(isRacer),
        }))
        .filter((p) => p.cars.length > 0),
      cars: entries.filter(isRacer),
      cops: entries.filter((e) => e.role === 'cop'),
      routes: entries.filter((e) => e.kind === 'route'),
    };
  };
  const written = new Set(file.championships.map((c) => c.id));
  return [
    ...file.championships.map((c) =>
      view(
        c.id,
        c,
        cups.find((e) => e.id === c.id),
      ),
    ),
    ...cups.filter((e) => !written.has(e.id)).map((e) => view(e.id, undefined, e)),
    // A hand-written championship whose cars left the sheet has nothing to race with: it only
    // stays when its rules stand alone.
  ].filter((c) => c.cars.length > 0 || (c.text?.rules.length && !c.text.fromSheet));
}

export function championships(): { file: ChampionshipsFile; list: ChampionshipView[] } {
  // The built site runs from another folder: read from the project's, as src/lib/data.ts does.
  const file = loadChampionships(path.resolve(process.cwd(), 'data/manual'));
  return { file, list: joinChampionships(file, loadCustomEvents()) };
}

/** Who made the tunes and the tracks besides the organizer, the one with the most work first. */
export function helpers(
  file: ChampionshipsFile,
  list: readonly ChampionshipView[],
): { tunes: string[]; tracks: string[] } {
  const own = new Set(file.organizers.flatMap((o) => [o.name, ...o.alsoKnownAs]));
  const names = (entries: readonly CustomEventEntry[]) => {
    const count = new Map<string, number>();
    for (const { tunedBy } of entries) {
      if (tunedBy && !own.has(tunedBy)) count.set(tunedBy, (count.get(tunedBy) ?? 0) + 1);
    }
    return [...count].sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0])).map(([n]) => n);
  };
  return {
    tunes: names(list.flatMap((c) => [...c.cars, ...c.cops])),
    tracks: names(list.flatMap((c) => c.routes)),
  };
}

/** The custom tracks the organizers share, grouped as in their sheet. */
export const trackLists = () => loadCustomEvents().filter((e) => e.kind === 'tracks');

export const classOfPi = (pi: number): CarClass =>
  CLASS_ORDER.find((c) => pi <= CLASS_MAX_PI[c]) ?? 'X';

/** Lowest and highest PI of the cars, when the sheet gives them. */
export function piRange(cars: readonly CustomEventEntry[]): [number, number] | undefined {
  const all = cars.flatMap((c) => c.pi ?? []);
  return all.length ? [Math.min(...all), Math.max(...all)] : undefined;
}

/** The value every car shares (all rear-wheel drive, all on rally tires), if there is one. */
export function shared<K extends 'drivetrain' | 'tires'>(
  cars: readonly CustomEventEntry[],
  key: K,
): CustomEventEntry[K] | undefined {
  const first = cars[0]?.[key];
  return first && cars.every((c) => c[key] === first) ? first : undefined;
}

/** Tracks every car was timed on, with the gap between the fastest and the slowest (ms). */
export function lapGaps(cars: readonly CustomEventEntry[]): { track: string; gapMs: number }[] {
  const tracks = [...new Set(cars.flatMap((c) => (c.times ?? []).map((t) => t.track)))];
  return tracks.flatMap((track) => {
    const times = cars.flatMap((c) => c.times?.find((t) => t.track === track)?.timeMs ?? []);
    return cars.length > 1 && times.length === cars.length
      ? [{ track, gapMs: Math.max(...times) - Math.min(...times) }]
      : [];
  });
}
