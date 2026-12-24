import type { Car, EventPick, EventTarget, PlaylistEvent } from '../../pipeline/schema/entities';
import { slugify } from '../../pipeline/lib/text';
import { WEEKLY_RESET_UTC } from '../../pipeline/normalize/playlist';
import { formatNumber, t, tMaybe, type Locale, type MessageKey } from '../i18n';

const RARITY_KEYS = new Set<string>(
  ['common', 'rare', 'epic', 'legendary', 'forza-edition'].map((r) => `rarity.${r}`),
);

/** A car type ("Retro Hot Hatch") in the site's language; unknown types stay as written. */
export const carTypeLabel = (locale: Locale, type: string): string =>
  tMaybe(locale, `carType.${slugify(type)}`, type);

/** "PR Stunt - Speed Trap" → "Acrobacia de RP · Radar". */
export const eventTypeLabel = (locale: Locale, type: string): string =>
  tMaybe(locale, `eventType.${slugify(type)}`, type);

/** The card's title: "Acrobacia de RP · Radar" → "Radar", as each kind has its own section. */
export const shortTypeLabel = (locale: Locale, type: string): string =>
  eventTypeLabel(locale, type).split(' · ').at(-1)!;

/** Event names stay as forza.net writes them, except the generic reward rows. */
export function eventName(locale: Locale, event: PlaylistEvent): string {
  const reward = /^(Season|Series) Reward (\d+)$/i.exec(event.name);
  if (!reward) return event.name;
  const key = reward[1]!.toLowerCase() === 'season' ? 'reward.seasonReward' : 'reward.seriesReward';
  return t(locale, key, { n: reward[2]! });
}

/** What a challenge without a car asks for, translated when we have the text. */
export function challengeText(locale: Locale, event: PlaylistEvent): string {
  const points = /^([\d,]+)\s*(?:points|pts)$/i.exec(event.requirementRaw);
  if (points) {
    return t(locale, 'playlist.points', {
      n: formatNumber(locale, Number(points[1]!.replace(/,/g, ''))),
    });
  }
  return event.requirementI18n?.[locale] || event.requirementRaw;
}

const REWARD_PREFIXES: [RegExp, MessageKey][] = [
  [/^Car Horn:\s*/i, 'reward.horn'],
  [/^Clothing:\s*/i, 'reward.clothing'],
  [/^Quick ?Chat:\s*/i, 'reward.quickchat'],
  [/^Emote:\s*/i, 'reward.emote'],
  [/^Badge:\s*/i, 'reward.badge'],
];

/** "Car: 2009 Ferrari 458 Italia" → "2009 Ferrari 458 Italia"; "Credits: 150000" → "150.000 CR". */
export function formatReward(locale: Locale, reward: string | undefined): string | undefined {
  if (!reward) return undefined;
  const car = /^Car:\s*(.+)$/i.exec(reward);
  if (car) return car[1];
  const credits = /^Credits:\s*([\d,.]+)$/i.exec(reward);
  if (credits) return `${formatNumber(locale, Number(credits[1]!.replace(/[,.]/g, '')))} CR`;
  if (/^Super Wheelspin$/i.test(reward)) return t(locale, 'reward.superWheelspin');
  if (/^Wheelspin$/i.test(reward)) return t(locale, 'reward.wheelspin');
  for (const [prefix, key] of REWARD_PREFIXES) {
    if (prefix.test(reward)) return `${t(locale, key)}: ${reward.replace(prefix, '')}`;
  }
  return reward;
}

/** The car a reward gives ("Car: 2009 Ferrari 458 Italia"), by its name; undefined for the rest. */
export const rewardCarName = (reward: string | undefined): string | undefined =>
  /^Car:\s*(.+)$/i.exec(reward ?? '')?.[1];

/** A reward split for the event card: the tag (kind of item), the text and whether it is money. */
export function rewardParts(
  locale: Locale,
  reward: string | undefined,
): { text: string; tag?: string; credits: boolean } | undefined {
  const full = formatReward(locale, reward);
  if (!reward || !full) return undefined;
  if (/^Credits:/i.test(reward)) return { text: full.replace(/ CR$/, ''), credits: true };
  if (REWARD_PREFIXES.some(([prefix]) => prefix.test(reward))) {
    const colon = full.indexOf(': ');
    return { tag: full.slice(0, colon), text: full.slice(colon + 2), credits: false };
  }
  return { text: full, credits: false };
}

/** A PR stunt / time attack goal; in Portuguese, imperial units become metric. */
export function formatTarget(locale: Locale, target: EventTarget): string {
  if (locale === 'en') return target.raw;
  switch (target.unit) {
    case 'mph':
      return `${formatNumber(locale, Math.round(target.value * 1.609344))} km/h (${formatNumber(locale, target.value)} mph)`;
    case 'ft':
      return `${formatNumber(locale, Math.round(target.value * 0.3048 * 10) / 10)} m`;
    case 's':
      return /^[\d.]+ seconds?$/i.test(target.raw)
        ? t(locale, 'playlist.seconds', { n: formatNumber(locale, target.value) })
        : target.raw;
    case 'pts':
      return t(locale, 'playlist.points', { n: formatNumber(locale, target.value) });
    default:
      return target.raw;
  }
}

/** Translates the car-type parts of a restriction ("1980s Total Rally", "Honda & Acura"). */
function subjectLabel(locale: Locale, label: string): string {
  const decade = /^(\d{3}0)s\s*(.*)$/.exec(label);
  if (decade) {
    const rest = decade[2] ? ` · ${subjectLabel(locale, decade[2])}` : '';
    return t(locale, 'playlist.decade', { decade: decade[1]! }) + rest;
  }
  const total = /^Total\s+(.+)$/i.exec(label);
  if (total) return t(locale, 'playlist.allOfType', { type: subjectLabel(locale, total[1]!) });
  return label
    .split(/(\s+(?:&|vs\.?)\s+)/i)
    .map((part) => (/^\s+(?:&|vs\.?)\s+$/i.test(part) ? part : carTypeLabel(locale, part)))
    .join('');
}

/** What the requirement asks for, in one short line. */
export function requirementText(locale: Locale, event: PlaylistEvent): string {
  const req = event.requirement;
  if (req.scope === 'rarity') {
    const key = `rarity.${(req.scopeLabel ?? '').toLowerCase().replace(/\s+/g, '-')}` as MessageKey;
    const value = RARITY_KEYS.has(key) ? t(locale, key) : (req.scopeLabel ?? '');
    return t(locale, 'playlist.rarity', { value });
  }
  if (!req.scopeLabel || req.scope === 'any') return t(locale, 'playlist.anyCar');
  if (req.scope === 'country') {
    return t(locale, 'playlist.country', {
      value: tMaybe(locale, `country.${slugify(req.scopeLabel)}`, req.scopeLabel),
    });
  }
  return subjectLabel(locale, req.scopeLabel);
}

/**
 * Who a community sheet belongs to, for "Recommended by …" (ADR-0020) and the notice on a
 * provisional week (ADR-0027).
 */
export const SHEET_AUTHORS: Readonly<Record<string, string>> = {
  'logikj-playlist': 'LogikJ',
  'noa-miyako': 'Noa Miyako',
};

/** Approximate reset time of the weekly playlist (Thursday, ~14:30 UTC). */
export const seasonEndsAt = (endsOn: string | undefined): string | undefined =>
  endsOn ? `${endsOn}T${WEEKLY_RESET_UTC}` : undefined;

/**
 * Which kinds of event share one row of four on wide screens: a kind with a single event that
 * would be left alone in its row sits beside the next kind when that one has three.
 * `groups` comes in page order: championships, The Trial (two rows high), single events, the rest.
 */
export function quarterGroups(groups: readonly { category: string; count: number }[]): Set<string> {
  const championships = groups.find((g) => g.category === 'championship')?.count ?? 0;
  const hasTrial = groups.some((g) => g.category === 'trial');
  const others = groups.filter((g) => !['championship', 'trial'].includes(g.category));
  const singles = others.filter((g) => g.count === 1);
  const next = others.find((g) => g.count > 1);
  // Cells left in the championships' row, plus the ones beside The Trial.
  const free = (3 - (championships >= 3 ? 0 : championships)) % 3;
  const beside = hasTrial ? (free === 0 ? 4 : free - 1 + 2) : free;
  const alone = singles.length - beside;
  return alone > 0 && alone % 3 === 1 && next?.count === 3
    ? new Set([singles.at(-1)!.category, next.category])
    : new Set();
}

/** Whether the event accepts the car, as far as the site knows its rules. */
const accepts = (event: PlaylistEvent, carId: string): boolean =>
  !event.requirement.carIds || event.requirement.carIds.includes(carId);

/**
 * Drift tunes recommended in other weeks' drift events that also fit this one (same class, car
 * accepted), newest week first and one per car. Used while nobody has recommended a car for the
 * event yet: the tune lists have racing tunes only, so nothing else is known to drift.
 */
export function driftPicksFromOtherWeeks(
  event: PlaylistEvent,
  events: readonly PlaylistEvent[],
  picks: readonly EventPick[],
  max = 4,
): EventPick[] {
  if (event.discipline !== 'drift' || !event.requirement.class) return [];
  const source = new Map(
    events
      .filter(
        (e) =>
          e.id !== event.id &&
          e.discipline === 'drift' &&
          e.requirement.class === event.requirement.class,
      )
      .map((e) => [e.id, e]),
  );
  const seen = new Set<string>();
  return picks
    .filter((p) => source.has(p.eventId) && accepts(event, p.carId))
    .sort((a, b) => b.seasonId.localeCompare(a.seasonId) || a.row - b.row)
    .filter((p) => !seen.has(p.carId) && Boolean(seen.add(p.carId)))
    .slice(0, max);
}

/**
 * The car in an event's picture: the only one it accepts, else the first one recommended for it
 * that the event is known to accept. The game's own art often shows a car the event refuses; ours
 * never should, so without such a car the card shows the event's symbol.
 */
export function pictureCar(
  event: PlaylistEvent,
  recommended: readonly string[],
  cars: ReadonlyMap<string, Car>,
): { name: string; image: string; required: boolean } | undefined {
  const { carIds } = event.requirement;
  const required = carIds?.length === 1;
  const id = required
    ? carIds[0]!
    : recommended.find((carId) => accepts(event, carId) && cars.get(carId)?.image);
  const car = id ? cars.get(id) : undefined;
  return car?.image ? { name: car.displayName, image: car.image, required } : undefined;
}
