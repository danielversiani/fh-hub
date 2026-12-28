import { z } from 'zod';
import {
  PlatformTier,
  BuildTag,
  CarClass,
  Category,
  Difficulty,
  Discipline,
  Drivetrain,
  ListLevel,
  Permission,
  Rarity,
  Season,
  Slug,
  SourceHealth,
  Surface,
  TireCompound,
  Tier,
  TuneStyle,
} from './enums';

export const SCHEMA_VERSION = 1;

export const ShareCode = z.string().regex(/^\d{9}$/);

export const Car = z.object({
  id: Slug,
  year: z.number().int(),
  make: z.string(),
  model: z.string(),
  displayName: z.string(),
  carTypes: z.array(z.string()),
  country: z.string().optional(),
  stock: z.object({ class: CarClass, pi: z.number().int() }).optional(),
  rarity: Rarity.optional(),
  /** Stock drivetrain (Forza Wiki), used by "Total FWD/RWD/AWD" playlist restrictions. */
  drivetrain: Drivetrain.optional(),
  /** Photo (thumbnail URL on the Forza Wiki's image server), ADR-0013. */
  image: z.url().optional(),
  acquisition: z.object({ raw: z.string(), methods: z.array(Slug) }).optional(),
  addOns: z.string().optional(),
  sourceIds: z.array(Slug).min(1),
});
export type Car = z.infer<typeof Car>;

export const Tuner = z.object({
  id: Slug,
  displayName: z.string(),
  team: z.string().optional(),
  aliases: z.array(z.string()),
  tuneCount: z.number().int().nonnegative(),
});
export type Tuner = z.infer<typeof Tuner>;

/** Provenance of a record: which source, tab and row it came from (ADR-0005). */
export const Observation = z.object({
  sourceId: Slug,
  tab: Slug,
  row: z.number().int().positive(),
  raw: z.record(z.string(), z.string()),
});
export type Observation = z.infer<typeof Observation>;

/** A text in both site languages (translated from the source, ADR-0014). Empty = nothing to show. */
export const Localized = z.object({ 'pt-br': z.string(), en: z.string() });
export type Localized = z.infer<typeof Localized>;

/** A lap time quoted in a note ("白川1:04.3" → Shirakawa 1:04.3), track name in English. */
export const LapRef = z.object({
  track: z.string(),
  time: z.string(),
  worldRecord: z.boolean().optional(),
});
export type LapRef = z.infer<typeof LapRef>;

export const TuneRole = z.enum(['allround', 'power', 'handling']);

export const Tune = z.object({
  /** `sc-<share code>` or `nc-<hash>` for tunes without a share code (ADR-0006). */
  id: z.string().regex(/^(sc-\d{9}|nc-[0-9a-f]{10})$/),
  shareCode: ShareCode.optional(),
  carId: Slug,
  tunerId: Slug,
  name: z.string(),
  /** The name translated, when the tuner wrote it in another language (e.g. Chinese). */
  nameI18n: Localized.optional(),
  class: CarClass.nullable(),
  surface: Surface.nullable(),
  drivetrain: Drivetrain.optional(),
  tires: TireCompound.optional(),
  engine: z.string().optional(),
  buildTags: z.array(BuildTag),
  notes: z.string().optional(),
  createdAt: z.iso.date().optional(),
  /**
   * A source logged a newer version of this tune after `createdAt` (Noa Miyako's update tab):
   * the share code shown may be the old version's (owner, 2026-11-22).
   */
  newerVersion: z.object({ date: z.iso.date(), sourceId: Slug }).optional(),
  observations: z.array(Observation).min(1),
  /**
   * Tier of the car in the tune's class × surface: from the meta table (Noa Miyako) or, when the
   * table does not list the car, the default tier (T3) until it does (owner's rule, CURATION.md).
   */
  tier: Tier.optional(),
  tierSource: z.enum(['meta-table', 'default']).optional(),
  /** Position of the car in the meta table for this class × surface. */
  metaRank: z.number().int().positive().optional(),
  /** The meta table credits this tune's tuner for this car. */
  credited: z.boolean().optional(),
  /** Internal 0–1 score, only used to break ties between tunes of the same tier. */
  score: z.number().min(0).max(1).optional(),
  /** Share of signal weight that had data (0–1). */
  confidence: z.number().min(0).max(1).optional(),
  categories: z.array(Category).optional(),
  /**
   * The tune exists only as a meta-table recommendation (car + tuner, no share code): players
   * find it in game by the tuner's gamertag.
   */
  fromMeta: z.boolean().optional(),
  /**
   * The tune's own rating (Forza Paddock's sheet) or, failing that, the meta-table row that
   * credits this tune's tuner (difficulty, style, lap times).
   */
  difficulty: Difficulty.optional(),
  /** Recommended by the Forza Paddock itself (owner's sheet, ADR-0020). */
  recommended: z.boolean().optional(),
  /**
   * "Cérebro desligado" (brain AFK): overpowered and very easy to drive (ADR-0018). "auto" = easy
   * tune of a Meta / Meta+ car; "curator" = set in data/manual/brain-afk.yaml.
   */
  brainAfk: z.enum(['auto', 'curator']).optional(),
  role: TuneRole.optional(),
  metaNotes: z.string().optional(),
  /** `metaNotes` translated (lap times left out: they are in `lapRefs`). */
  metaNotesI18n: Localized.optional(),
  lapRefs: z.array(LapRef).optional(),
});
export type Tune = z.infer<typeof Tune>;

/** Slim tune record for the global search index. */
export const TuneIndexEntry = Tune.pick({
  id: true,
  shareCode: true,
  carId: true,
  tunerId: true,
  name: true,
  class: true,
  surface: true,
  drivetrain: true,
  tires: true,
  buildTags: true,
  tier: true,
  tierSource: true,
  metaRank: true,
  credited: true,
  score: true,
  categories: true,
  fromMeta: true,
  createdAt: true,
  newerVersion: true,
  difficulty: true,
  recommended: true,
  brainAfk: true,
  role: true,
  metaNotes: true,
  metaNotesI18n: true,
  nameI18n: true,
  lapRefs: true,
}).extend({ sourceIds: z.array(Slug).min(1) });
export type TuneIndexEntry = z.infer<typeof TuneIndexEntry>;

export const LapTime = z.object({
  sourceId: Slug,
  row: z.number().int().positive(),
  track: z.string(),
  class: CarClass,
  carId: Slug,
  timeMs: z.number().int().positive(),
  driver: z.string(),
  tunerId: Slug.optional(),
  tuneName: z.string().optional(),
  tierLabel: z.string().optional(),
  build: z.string().optional(),
  difficulty: Difficulty.optional(),
  tires: TireCompound.optional(),
  drivetrain: Drivetrain.optional(),
  engine: z.string().optional(),
  aero: z.string().optional(),
  notes: z.string().optional(),
});
export type LapTime = z.infer<typeof LapTime>;

export const CustomEventEntry = z.object({
  row: z.number().int().positive(),
  /** `route`: an event blueprint (track) shared by code; `carText` holds the route name. */
  kind: z.enum(['car', 'route']),
  label: z.string(),
  carText: z.string(),
  carId: Slug.nullable(),
  /** Tune share code for cars; event share code for routes. */
  tuneCode: ShareCode.optional(),
  liveryCode: ShareCode.optional(),
  liveryNote: z.string().optional(),
  pi: z.number().int().optional(),
  adjustableAero: z.boolean().optional(),
  drivetrain: Drivetrain.optional(),
  /** Tuner of the car, or creator of the route. */
  tunedBy: z.string().optional(),
  /** A police car of the event, not one of the racers'. */
  role: z.literal('cop').optional(),
  tires: TireCompound.optional(),
  /** Lap times the organizer measured with this tune. */
  times: z.array(z.object({ track: z.string(), timeMs: z.number().int().positive() })).optional(),
  /** Routes: laps, or length in km, when the organizer says it. */
  laps: z.number().int().positive().optional(),
  km: z.number().positive().optional(),
});
export type CustomEventEntry = z.infer<typeof CustomEventEntry>;
export const CustomEvent = z.object({
  id: Slug,
  /** `tracks`: a list of custom tracks, not a championship. */
  kind: z.literal('tracks').optional(),
  sourceId: Slug,
  organizer: z.string(),
  name: z.string(),
  groups: z.array(z.object({ name: z.string(), entries: z.array(CustomEventEntry) })),
});
export type CustomEvent = z.infer<typeof CustomEvent>;

/**
 * What a championship page says in the site's own words (ADR-0044), written by hand in
 * data/manual/championships.yaml. Cars, codes and times come from the organizer's sheet
 * (CustomEvent, same id); a championship without cars of its own has only the rules.
 */
export const Championship = z.object({
  id: Slug,
  name: z.string().min(1),
  /** One line under the name, on the card. */
  tagline: Localized,
  summary: Localized,
  rules: z.array(Localized).default([]),
  /** Rules of the chasing cars, shown with them instead of with the race rules. */
  copRules: z.array(Localized).default([]),
  /** Shown first and on its own, apart from the other championships. */
  featured: z.boolean().default(false),
  /** Its cars live in a sheet: without them there, it leaves the site. */
  fromSheet: z.boolean().default(true),
  /** The car whose photo opens the card and the page. */
  coverCarId: Slug.optional(),
  surface: Surface.optional(),
  /** Car → what it does best, in one line. */
  notes: z.record(Slug, Localized).default({}),
  /** Event code → what the sheet only shows by colour, or what the organizer says elsewhere. */
  routes: z
    .record(
      ShareCode,
      z.object({
        difficulty: z.enum(['easy', 'medium', 'hard']).optional(),
        minutes: z.number().int().positive().optional(),
      }),
    )
    .default({}),
  /** The newest one: first on the page, with a tag. */
  latest: z.boolean().default(false),
  /** What every car of `cars` shares. */
  class: CarClass.optional(),
  drivetrain: Drivetrain.optional(),
  tires: TireCompound.optional(),
  /** Cars and tracks written by hand, for what the organizer shares outside the sheets. */
  cars: z
    .array(
      z.object({
        car: Slug,
        /** Or one tune per body kit, in `kits`. */
        tune: ShareCode.optional(),
        kits: z.array(z.object({ name: z.string().min(1), tune: ShareCode })).default([]),
        livery: ShareCode.optional(),
        by: z.string().min(1).optional(),
        /** The side or pack it belongs to, when the championship has them. */
        group: z.string().min(1).default(''),
        pi: z.number().int().positive().optional(),
        tires: TireCompound.optional(),
        /** Track → lap time ("1:20.126"). */
        times: z.record(z.string().min(1), z.string().regex(/^\d:[0-5]\d\.\d{3}$/)).optional(),
      }),
    )
    .default([]),
  tracks: z
    .array(
      z.object({
        name: z.string().min(1),
        code: ShareCode,
        laps: z.number().int().positive().optional(),
        km: z.number().positive().optional(),
        by: z.string().min(1).optional(),
      }),
    )
    .default([]),
  /** Tune code → who made it, when the sheet's cup does not say. */
  tuners: z.record(ShareCode, z.string().min(1)).default({}),
});
export type Championship = z.infer<typeof Championship>;

/** data/manual/championships.yaml. */
export const ChampionshipsFile = z.object({
  organizers: z.array(
    z.object({
      /** As written in the sources (`ownerTuner`). */
      name: z.string().min(1),
      about: Localized,
      /** Other names the sheets use for the organizer ("WHD"). */
      alsoKnownAs: z.array(z.string().min(1)).default([]),
      links: z.array(z.object({ label: z.string().min(1), url: z.url() })),
    }),
  ),
  /** In the order the page shows them. */
  championships: z.array(Championship),
  /** Title of a group in a sheet → its name on the site. */
  groups: z.record(z.string(), Localized).default({}),
});
export type ChampionshipsFile = z.infer<typeof ChampionshipsFile>;

/**
 * A car at the top of a Rivals leaderboard (community "Rivals Meta" sheet): for a track and a
 * class, the most used car (choice 1) and the runner-up (choice 2).
 */
export const RivalsPick = z.object({
  sourceId: Slug,
  track: z.string(),
  surface: Surface,
  class: CarClass,
  choice: z.union([z.literal(1), z.literal(2)]),
  carId: Slug,
});
export type RivalsPick = z.infer<typeof RivalsPick>;

/** A car picked by a community list for a class × surface (ADR-0017). */
export const ListEntry = z.object({
  sourceId: Slug,
  carId: Slug,
  class: CarClass,
  surface: Surface,
  level: ListLevel,
  label: z.string(),
  style: TuneStyle.optional(),
  extreme: z.boolean().optional(),
  online: z.boolean().optional(),
  tunerIds: z.array(Slug),
  date: z.iso.date().optional(),
});
export type ListEntry = z.infer<typeof ListEntry>;

/** Rivals leaderboard statistics of a car in a class × surface. */
export const RivalsStat = z.object({
  sourceId: Slug,
  carId: Slug,
  class: CarClass,
  surface: Surface,
  top10: z.number().int().nonnegative(),
  top50: z.number().int().nonnegative(),
  wins: z.number().int().nonnegative(),
});
export type RivalsStat = z.infer<typeof RivalsStat>;

/**
 * Role and tier of a car in a class × surface, computed by the "alternatives" formula (ADR-0017):
 * meta (Meta+ / Meta: what you meet online), alternative (Off-meta: competitive beyond the
 * obvious), niche (set by hand) or other (cited, but weaker or mostly pure handling/speed builds).
 */
export const CarRole = z.object({
  carId: Slug,
  class: CarClass,
  surface: Surface,
  role: z.enum(['meta', 'alternative', 'niche', 'other']),
  /** The platform's tier (Meta+, Meta, Off-meta, Rivals, Niche). */
  tier: PlatformTier,
  /** Order inside the role (1 = first). */
  rank: z.number().int().positive(),
  /** How many independent sources back the car (lists + Rivals data). */
  sources: z.number().int().nonnegative(),
  evidence: z.array(z.object({ sourceId: Slug, label: z.string() })),
  rivalsTop10: z.number().int().nonnegative().optional(),
  rivalsWins: z.number().int().nonnegative().optional(),
  /** Points in the Rivals Meta Sheet (2 per track as 1st choice, 1 as 2nd). */
  rivalsPicks: z.number().int().nonnegative().optional(),
  /** When the site first saw the car in this class × surface (kept from sync to sync). */
  firstSeen: z.iso.date().optional(),
  /** Earliest date a source mentions (how long the car has been known). */
  since: z.iso.date().optional(),
  /** Latest change any source reports. */
  updated: z.iso.date().optional(),
  /** Known for a long time by many sources ("manjado"): ranked lower among alternatives. */
  wellKnown: z.boolean().optional(),
  /**
   * Highlights (ADR-0017): "recent" = first listed in the last weeks by 2+ sources;
   * "sleeper" = strong in the Rivals data but cited by a single list;
   * "featured" = the platform's own pick (data/manual/featured-picks.yaml);
   * "rivals" = a source lists a pure handling / pure speed build of it (good for time trials).
   */
  tags: z.array(z.enum(['recent', 'sleeper', 'featured', 'rivals'])).optional(),
  /** The platform's comment (featured pick or tier override). */
  note: Localized.optional(),
});
export type CarRole = z.infer<typeof CarRole>;

/** The platform's own tier for a car, by hand (data/manual/tier-overrides.yaml), e.g. Niche. */
export const TierOverride = z.object({
  carId: Slug,
  class: CarClass,
  surface: Surface,
  tier: PlatformTier,
  note: Localized.optional(),
});
export type TierOverride = z.infer<typeof TierOverride>;

/** A rule of data/manual/brain-afk.yaml: marks (or unmarks) tunes as "brain AFK". */
export const BrainAfkRule = z.object({
  carId: Slug,
  class: CarClass.optional(),
  surface: Surface.optional(),
  /** Tuner's gamertag; without it the rule covers every tune of the car. */
  tuner: z.string().optional(),
  /** false removes an automatic mark. */
  brainAfk: z.boolean().default(true),
});
export type BrainAfkRule = z.infer<typeof BrainAfkRule>;

/** A car the platform itself recommends in a class × surface (data/manual/featured-picks.yaml). */
export const FeaturedPick = z.object({
  carId: Slug,
  class: CarClass,
  surface: Surface,
  date: z.iso.date(),
  note: Localized.optional(),
});
export type FeaturedPick = z.infer<typeof FeaturedPick>;

/** One car in a meta ranking for a class × surface (e.g. Noa Miyako's "S1 800 Road"). */
export const MetaRanking = z.object({
  sourceId: Slug,
  tab: Slug,
  row: z.number().int().positive(),
  class: CarClass,
  surface: Surface,
  carId: Slug,
  tier: Tier,
  /** Position inside the ranking (1 = best). */
  rank: z.number().int().positive(),
  drivetrain: Drivetrain.optional(),
  difficulty: Difficulty.optional(),
  tires: TireCompound.optional(),
  role: TuneRole.optional(),
  /** Tuners whose tune is recommended for this car (search by gamertag in game). */
  tunerIds: z.array(Slug),
  shareCode: ShareCode.optional(),
  notes: z.string().optional(),
  /** Lap times quoted in the notes, with the track name translated (data/manual/track-aliases.yaml). */
  lapRefs: z.array(LapRef).optional(),
  /** `notes` translated (data/manual/translations.yaml); absent while not translated yet. */
  notesI18n: Localized.optional(),
});
export type MetaRanking = z.infer<typeof MetaRanking>;

export const PlaylistSeason = z.object({
  /** "s07-summer" */
  id: Slug,
  seriesId: Slug,
  series: z.number().int().positive(),
  seriesName: z.string(),
  season: Season,
  /** Position in the official table (chronological). */
  order: z.number().int().nonnegative(),
  startsOn: z.iso.date().optional(),
  endsOn: z.iso.date().optional(),
  /** Only the live season's dates are stated by forza.net; the rest are computed (1 week each). */
  datesDerived: z.boolean(),
  current: z.boolean(),
  /**
   * A week the official table does not have yet, filled from backup sources (ADR-0027): the
   * source of its dates (the series article) and of its events (LogikJ's tab). Provisional:
   * replaced by the official rows as soon as forza.net publishes them.
   */
  backup: z.object({ dates: Slug.optional(), events: Slug.optional() }).optional(),
});
export type PlaylistSeason = z.infer<typeof PlaylistSeason>;

export const EventTarget = z.object({
  kind: z.enum(['speed', 'distance', 'time', 'score']),
  value: z.number(),
  unit: z.enum(['mph', 'ft', 's', 'pts']),
  raw: z.string(),
});
export type EventTarget = z.infer<typeof EventTarget>;

export const Requirement = z.object({
  status: z.enum(['parsed', 'partial', 'unparsed', 'no-car']),
  class: CarClass.optional(),
  scope: z.enum([
    'any',
    'car',
    'car-type',
    'make',
    'country',
    'family',
    'rarity',
    'drivetrain',
    'unknown',
  ]),
  scopeLabel: z.string().optional(),
  decade: z.number().int().optional(),
  drivetrain: Drivetrain.optional(),
  carIds: z.array(Slug).optional(),
  activities: z.array(z.string()).optional(),
  target: EventTarget.optional(),
  note: z.string().optional(),
});
export type Requirement = z.infer<typeof Requirement>;

export const PlaylistEvent = z.object({
  /** "<season id>--<type>--<name>" */
  id: z.string(),
  /** Season id, or the series id ("s07") for series-wide rows (series rewards, monthly rivals). */
  seasonId: Slug,
  seriesId: Slug,
  type: z.string(),
  category: z.enum([
    'championship',
    'trial',
    'weekly-challenge',
    'daily-challenge',
    'pr-stunt',
    'horizon-life',
    'rivals',
    'online',
    'photo',
    'treasure-hunt',
    'reward',
    'other',
  ]),
  name: z.string(),
  reward: z.string().optional(),
  requirementRaw: z.string(),
  /** The challenge text translated (data/manual/playlist-texts.yaml), for events without a car. */
  requirementI18n: Localized.optional(),
  requirement: Requirement,
  routeRaw: z.string(),
  routes: z.array(z.object({ name: z.string(), discipline: Discipline.optional() })),
  surface: Surface.nullable(),
  discipline: Discipline.optional(),
  /** Points shown for reward thresholds ("15 pts"). */
  points: z.number().int().optional(),
  row: z.number().int().positive(),
});
export type PlaylistEvent = z.infer<typeof PlaylistEvent>;

/**
 * A piece of news for the home page: a car whose tier went up, a new meta entry, a tune update
 * logged by the meta table, or a new car. Bigger upgrades get a bigger `magnitude` (more highlight).
 */
export const Highlight = z.object({
  id: z.string(),
  kind: z.enum(['tier-up', 'tier-down', 'new-entry', 'tune-update', 'new-car']),
  date: z.iso.date(),
  carId: Slug,
  class: CarClass,
  surface: Surface,
  tier: Tier,
  previousTier: Tier.optional(),
  tunerIds: z.array(Slug),
  sourceId: Slug,
  magnitude: z.number(),
});
export type Highlight = z.infer<typeof Highlight>;

/** One change between two syncs (DATA_MODEL: ChangeLogEntry). */
export const ChangeLogEntry = z.object({
  at: z.iso.datetime(),
  sourceId: Slug.optional(),
  kind: z.enum(['added', 'removed', 'tier-up', 'tier-down']),
  entity: z.object({ type: z.enum(['tune', 'meta-ranking', 'list-entry']), id: z.string() }),
  carId: Slug,
  class: CarClass.nullable(),
  surface: Surface.nullable(),
  before: z.string().optional(),
  after: z.string().optional(),
});
export type ChangeLogEntry = z.infer<typeof ChangeLogEntry>;

/** A tune suggested for a Festival Playlist event, in one category (docs/CURATION.md §5). */
export const Suggestion = z.object({
  eventId: z.string(),
  seasonId: Slug,
  category: Category,
  tuneId: z.string(),
  carId: Slug,
  score: z.number().min(0).max(1),
  confidence: z.number().min(0).max(1),
  /** i18n keys (+ params) explaining the pick, shown on the site. */
  reasons: z.array(
    z.object({
      key: z.string(),
      params: z.record(z.string(), z.union([z.string(), z.number()])).optional(),
    }),
  ),
  origin: z.enum(['rules', 'ai']),
  /** No share code: find it in game by the tuner's gamertag. */
  needsGamertagSearch: z.boolean().optional(),
  commentary: z.object({ 'pt-br': z.string(), en: z.string() }).optional(),
});
export type Suggestion = z.infer<typeof Suggestion>;

/**
 * A car (and tune) a community sheet recommends for one playlist event, credited to the sheet
 * (LogikJ, Noa Miyako…), shown next to the site's own suggestions (ADR-0020).
 */
export const EventPick = z.object({
  eventId: z.string(),
  seasonId: Slug,
  sourceId: Slug,
  carId: Slug,
  tunerId: Slug.optional(),
  shareCode: ShareCode.optional(),
  /** The site's tune with that share code, when it has it. */
  tuneId: z.string().optional(),
  tuneName: z.string().optional(),
  /** Where it came from in the sheet (row), for review. */
  row: z.number().int().positive(),
});
export type EventPick = z.infer<typeof EventPick>;

/**
 * A cell of a mirrored table (ADR-0037): the text as written, or its translation when the
 * source writes in another language. An empty string is an empty (or hidden) cell.
 */
export const MirrorCell = z.union([z.string(), Localized]);
export type MirrorCell = z.infer<typeof MirrorCell>;

export const MirrorRow = z.object({
  /** Row number in the original. */
  row: z.number().int().positive().optional(),
  cells: z.array(MirrorCell),
  heading: z.literal(true).optional(),
  carClass: CarClass.optional(),
  /** Car of the row, linked from the car column. */
  carId: Slug.optional(),
  /** Column index (as text) → tuner id, linked to the tuner page. */
  tunerIds: z.record(z.string(), Slug).optional(),
});
export type MirrorRow = z.infer<typeof MirrorRow>;

export const MirrorTab = z.object({
  id: z.string().min(1),
  /** Name as written in the original, and translated. */
  name: z.string(),
  title: Localized,
  url: z.url().optional(),
  kind: z.enum(['table', 'text']),
  columns: z.array(MirrorCell),
  carColumn: z.number().int().nonnegative().optional(),
  /** The tab could not be read in the latest sync: this is its last good read. */
  stale: z.literal(true).optional(),
  rows: z.array(MirrorRow),
  /** Cells hidden because their translation is still missing (ADR-0014). */
  untranslated: z.number().int().nonnegative(),
});
export type MirrorTab = z.infer<typeof MirrorTab>;

/** A source's tables as the original shows them, translated, with credit (ADR-0037). */
export const Mirror = z.object({
  sourceId: Slug,
  name: z.string(),
  author: z.string().optional(),
  url: z.url(),
  tabs: z.array(MirrorTab).min(1),
});
export type Mirror = z.infer<typeof Mirror>;

export const SourceStatus = z.object({
  id: Slug,
  name: z.string(),
  url: z.url(),
  permission: Permission,
  public: z.boolean(),
  status: SourceHealth,
  records: z.number().int().nonnegative(),
  usedSnapshot: z.boolean(),
  error: z.string().optional(),
  /** When this source's data last changed (not when it was last checked, to keep commits quiet). */
  lastChangedAt: z.iso.datetime().optional(),
  /** Day of the last good read (YYYY-MM-DD; a day, not a time, to keep commits quiet). */
  lastReadOn: z.iso.date().optional(),
  /**
   * When the source stopped being healthy: the first sync that saw it `degraded` or `failing`,
   * kept while it stays so and dropped once it is healthy again (it changes only along with
   * `status`, so no extra commits). Drives the source alerts (pipeline/health/source-alerts.ts).
   */
  unhealthySince: z.iso.datetime().optional(),
});
export type SourceStatus = z.infer<typeof SourceStatus>;

export const ReviewKind = z.enum([
  'unmatched-car',
  'unmatched-tuner',
  'unknown-value',
  'unparsed-requirement',
  'untranslated-text',
  /** A backup source disagrees with the official playlist (ADR-0027). */
  'backup-diff',
]);
export const ReviewItem = z.object({
  kind: ReviewKind,
  sourceId: Slug,
  raw: z.string(),
  count: z.number().int().positive(),
  candidates: z.array(z.object({ id: Slug, similarity: z.number() })),
});
export type ReviewItem = z.infer<typeof ReviewItem>;

/** Envelope shared by every generated JSON file (DATA_MODEL §1). */
export const generatedFile = <T extends z.ZodType>(item: T) =>
  z.object({
    schemaVersion: z.literal(SCHEMA_VERSION),
    generatedAt: z.iso.datetime(),
    items: z.array(item),
  });

/**
 * The line of a route the public race list has no picture of (one added to the game after it),
 * taken from a lap the owner recorded with the Windows app (ADR-0021): only the map plane, the
 * game's x and z, about every 10 m. data/manual/route-lines/<id>.json, written by
 * `pnpm telemetry:lap-line`; the route itself is in data/manual/routes.yaml.
 */
export const RouteLine = z.object({
  id: Slug,
  /** When the app recorded the lap the line came from. */
  recordedAt: z.string(),
  /** The lap's length. */
  lengthM: z.number().positive(),
  line: z.array(z.tuple([z.number(), z.number()])).min(20),
});
export type RouteLine = z.infer<typeof RouteLine>;

/**
 * A route measured from the game's Data Out telemetry (ADR-0021): only what holds for any car
 * (no speeds). Distances in metres along the driven line; angles in degrees.
 */
export const Track = z.object({
  id: Slug,
  name: z.string(),
  /** From the route's name (its race type), not from the telemetry. */
  surface: Surface,
  kind: z.enum(['sprint', 'circuit']),
  /** Length of one lap (circuit) or of the whole route (sprint). */
  lengthM: z.number().positive(),
  laps: z.number().int().positive().optional(),
  /**
   * `telemetry`: measured from recorded laps (ADR-0021). `map`: sketched from the route picture,
   * flat, with computed racing lines (ADR-0023); `recordings` is then 0.
   */
  source: z.enum(['telemetry', 'map']).default('telemetry'),
  recordings: z.number().int().nonnegative(),
  updatedAt: z.iso.date(),
  /** Every 10 m: x, z (map plane), y (elevation), camber (+ = tilted into the turn). */
  path: z.array(z.tuple([z.number(), z.number(), z.number(), z.number()])).min(2),
  turns: z.array(
    z.object({
      n: z.number().int().positive(),
      dir: z.enum(['L', 'R']),
      startM: z.number(),
      endM: z.number(),
      angleDeg: z.number(),
      radiusM: z.number(),
      camberDeg: z.number(),
      gradePct: z.number(),
    }),
  ),
  straights: z.array(z.object({ startM: z.number(), endM: z.number() })),
  jumps: z.array(z.object({ atM: z.number(), lengthM: z.number() })),
  crests: z.array(z.object({ atM: z.number() })),
  stats: z.object({
    elevationMin: z.number(),
    elevationMax: z.number(),
    climbM: z.number(),
    descentM: z.number(),
    maxGradePct: z.number(),
    maxCamberDeg: z.number(),
  }),
});
export type Track = z.infer<typeof Track>;

/** What lines one side of the road along a stretch (ADR-0021, 3D model). */
export const TrackSide = z.object({
  /** Right next to the road; `paved` is asphalt run-off beyond the edge line. */
  edge: z
    .enum(['grass', 'gravel', 'sand', 'curb', 'sidewalk', 'dirt', 'snow', 'paved'])
    .default('grass'),
  /** How wide that edge strip is (m). */
  edgeWidth: z.number().positive().optional(),
  /** `boards`: the Festival's low blue walls with banners. */
  barrier: z
    .enum(['none', 'guardrail', 'wall', 'fence', 'tires', 'cones', 'boards'])
    .default('none'),
  /** Further out: what you see. */
  scenery: z
    .array(
      z.object({
        type: z.enum([
          'trees',
          'buildings',
          'hangars',
          'tanks',
          'water',
          'field',
          'rocks',
          'stands',
          'lights',
          'chevrons',
          'tents',
          'retaining-wall',
          'concrete-wall',
          'banners',
          'cones',
        ]),
        /** Distance from the road edge (m) and how full the stretch is (0–1). */
        offset: z.number().nonnegative().default(15),
        density: z.number().min(0).max(1).default(0.5),
        height: z.number().positive().optional(),
      }),
    )
    .default([]),
});

/**
 * How a measured route looks (data/tracks/<id>.scene.yaml), written from race videos and
 * reviewed by the owner. With the measured line it is enough to build a simplified, realistic 3D
 * model; a route only goes on the site when `published` is true (owner releases them gradually).
 */
export const TrackScene = z.object({
  published: z.boolean().default(false),
  /** Videos used as reference, with the moment the lap starts. */
  references: z.array(z.object({ url: z.url(), lapStart: z.string() })).default([]),
  /**
   * The measured lap as a short clip served by the site (`src`, under public/), and where the car
   * is along the lap at moments of it (`sync`: [clip seconds, metres]). Lets the page loop the
   * clip next to the model, both moving together.
   */
  lapVideo: z
    .object({
      src: z.string().startsWith('/'),
      sync: z.array(z.tuple([z.number().nonnegative(), z.number().nonnegative()])).min(2),
    })
    .optional(),
  road: z.object({
    width: z.number().positive().default(12),
    surface: z.enum(['asphalt', 'concrete', 'dirt', 'gravel', 'snow']).default('asphalt'),
    centerLine: z.enum(['none', 'dashed', 'solid', 'double']).default('none'),
    edgeLines: z.boolean().default(true),
  }),
  /**
   * Where the recorded lap runs across the road, read from the reference video, on the racing
   * lines' scale (−1 = car against the right edge, 0 = middle, +1 = against the left edge; beyond
   * ±1 the car ran off the asphalt, on the grass or kerb). The
   * measured line is the driver's line, not the road's middle: with this the model puts the road
   * where it really is, instead of bending it along the driver's line. Widths come from
   * `sections[].width`.
   */
  drivenLine: z
    .array(z.object({ at: z.number().nonnegative(), pos: z.number().min(-1.6).max(1.6) }))
    .default([]),
  /**
   * Camber: `measured` uses the telemetry; `flat` draws the road level. The first method mixed the
   * car's own body roll into the road's tilt, so it stays `flat` until re-measured.
   */
  camber: z.enum(['measured', 'flat']).default('flat'),
  /** Paint on the road (between `from` and `to`, metres along the lap). */
  markings: z
    .array(
      z.object({
        from: z.number().nonnegative(),
        to: z.number().nonnegative(),
        type: z.enum([
          'center-dashed',
          'center-solid',
          'center-yellow',
          'crosswalk',
          'block',
          'text',
        ]),
        /**
         * Lateral position for blocks and text (−1 right edge … +1 left edge; beyond ±1 is paint
         * on the shoulder), their size and the painted text.
         */
        pos: z.number().min(-1.6).max(1.6).default(0),
        width: z.number().positive().optional(),
        color: z.string().optional(),
        text: z.string().optional(),
      }),
    )
    .default([]),
  /** Stretches along the lap (metres from the start line); the last one runs to the end. */
  sections: z
    .array(
      z.object({
        from: z.number().nonnegative(),
        note: z.string().optional(),
        /** Road width (m); it carries on to the next stretches until one sets another. */
        width: z.number().positive().optional(),
        left: TrackSide.default({ edge: 'grass', barrier: 'none', scenery: [] }),
        right: TrackSide.default({ edge: 'grass', barrier: 'none', scenery: [] }),
      }),
    )
    .min(1),
  /** One-off things that make the place recognisable (a rocket, a bridge, a tower…). */
  landmarks: z
    .array(
      z.object({
        at: z.number().nonnegative(),
        side: z.enum(['left', 'right']),
        offset: z.number().default(40),
        /** `arch`, `overpass` and `truss` span the road at `at` (`length` along it). */
        type: z.enum([
          'rocket',
          'tower',
          'bridge',
          'building',
          'gantry',
          'dome',
          'tank',
          'sign',
          'sphere',
          'arch',
          'overpass',
          'truss',
        ]),
        length: z.number().positive().optional(),
        size: z.number().positive().default(20),
        note: z.string().optional(),
      }),
    )
    .default([]),
  /**
   * Map sketches (ADR-0023): points the optimised line must pass, from people who know the route
   * (a grass cut at a checkpoint, a late apex). Positions on the lines' scale; beyond ±1 is off
   * the asphalt. The note, when given, is shown as the reasoning for that stretch.
   */
  linePins: z
    .array(
      z.object({
        at: z.number().nonnegative(),
        pos: z.number().min(-1.6).max(1.6),
        note: z.object({ 'pt-br': z.string(), en: z.string() }).optional(),
      }),
    )
    .default([]),
  /** Show each checkpoint's number; off while only some of a route's checkpoints are placed. */
  checkpointNumbers: z.boolean().default(true),
  /** The ground around the track. */
  ground: z.enum(['grass', 'dry-grass', 'dirt', 'snow', 'concrete', 'sand']).default('grass'),
  /**
   * The race's checkpoints (metres along the lap), each marked in game by a pair of tall flags.
   * Racing lines aim at them, so their place matters. Flags sit at the road edges unless an
   * offset from the edge is given (m, + = further out).
   */
  checkpoints: z
    .array(
      z.object({
        at: z.number().nonnegative(),
        left: z.number().optional(),
        right: z.number().optional(),
        note: z.string().optional(),
      }),
    )
    .default([]),
  /** Tree colours (the game's season changes them). */
  foliage: z.enum(['green', 'autumn', 'snow']).default('green'),
});
export type TrackScene = z.infer<typeof TrackScene>;

const LocalizedText = z.object({ 'pt-br': z.string(), en: z.string() });

/**
 * Racing-line guides of a route (data/tracks/<id>.lines.yaml, ADR-0021): lines painted on the
 * road, aiming arrows and the reasoning, corner sequence by corner sequence. Lateral positions go
 * from −1 (the car against the right edge) to +1 (against the left edge), 0 being the middle.
 */
export const TrackLines = z.object({
  lines: z.array(
    z.object({
      id: Slug,
      name: LocalizedText,
      /** Which cars or conditions the line is for. */
      for: LocalizedText.optional(),
      /** Colours along the line, from its start to its end (like the reference videos). */
      colors: z.array(z.string()).min(1).default(['#2fb7ff', '#3ee07a']),
      /** Shown when the page opens (the others can be switched on). */
      visible: z.boolean().default(true),
      /**
       * Between points: `ease` holds the line at each point (hand-written, few points); `spline`
       * runs a smooth curve through them (computed lines, a point every 10 m).
       */
      interpolation: z.enum(['ease', 'spline']).default('ease'),
      /** The car follows this line in the Drive view when the route has no recorded lap. */
      drive: z.boolean().default(false),
      /** Where the line starts and ends (m); without them it covers the whole lap. */
      from: z.number().nonnegative().optional(),
      to: z.number().nonnegative().optional(),
      /** Beyond ±1 the line runs off the asphalt (kerb or grass), as the recorded lap does at T1. */
      points: z
        .array(z.object({ at: z.number().nonnegative(), pos: z.number().min(-1.6).max(1.6) }))
        .min(2),
    }),
  ),
  /** Aiming arrows: `best` ✓, `good` green arrow, `ok` orange arrow, `avoid` ✗. */
  marks: z
    .array(
      z.object({
        at: z.number().nonnegative(),
        pos: z.number().min(-1.3).max(1.3),
        kind: z.enum(['best', 'good', 'ok', 'avoid']),
        line: Slug.optional(),
      }),
    )
    .default([]),
  /** The reasoning, per stretch (shown next to the model and as labels in it). */
  notes: z
    .array(
      z.object({
        from: z.number().nonnegative(),
        to: z.number().nonnegative(),
        title: LocalizedText,
        text: LocalizedText,
        line: Slug.optional(),
      }),
    )
    .default([]),
});
export type TrackLines = z.infer<typeof TrackLines>;
