import type { CarClass, ListLevel, Surface, TuneStyle } from '../schema/enums';
import type { SourceDef } from '../schema/source';
import type { Table } from '../lib/table';

/** How a source refers to a car. The resolver turns it into a canonical car id (ADR-0006). */
export interface CarRef {
  text: string;
  year?: number;
  make?: string;
  model?: string;
}

/** A tune as read from a source, before normalization. Values are kept as source text. */
export interface RawTune {
  tab: string;
  row: number;
  car: CarRef;
  tuner: string;
  name: string;
  /** Class already known with certainty (e.g. from the tab or the cell colour). */
  carClass?: CarClass | null;
  classText?: string;
  surfaceText?: string;
  drivetrain?: string;
  tires?: string;
  engine?: string;
  build?: string;
  notes?: string;
  shareCode?: string;
  createdAt?: string;
  /** The tune's difficulty as written ("Very Easy", "简单"…). */
  difficulty?: string;
  /** Recommended by the Forza Paddock itself (owner's sheet, ADR-0020). */
  recommended?: boolean;
  raw: Record<string, string>;
}

export interface CatalogCar {
  year: number;
  make: string;
  model: string;
  displayName: string;
  carTypes: string[];
  country?: string;
  stockClass?: CarClass;
  stockPi?: number;
  acquisitionRaw?: string;
  addOns?: string;
}

export interface RawLapTime {
  tab: string;
  row: number;
  car: CarRef;
  track: string;
  carClass: CarClass;
  time: string;
  driver: string;
  tuner?: string;
  tuneName?: string;
  tierLabel?: string;
  build?: string;
  difficulty?: string;
  tires?: string;
  drivetrain?: string;
  engine?: string;
  aero?: string;
  notes?: string;
}

export interface RawCustomEventEntry {
  row: number;
  /** `route`: an event blueprint (track) shared by code, not a car. */
  kind: 'car' | 'route';
  label: string;
  car: CarRef;
  tuneCode?: string;
  livery?: string;
  pi?: string;
  adjustableAero?: string;
  drivetrain?: string;
  tunedBy?: string;
  /** A police car of the event (Underground Racing League), not one of the racers'. */
  role?: 'cop';
  tires?: string;
  /** Lap times the organizer measured with this tune, by track. */
  times?: { track: string; time: string }[];
  /** Routes: laps, or length in km, when the name says it. */
  laps?: string;
  km?: string;
}

export interface RawCustomEvent {
  id: string;
  /** `tracks`: a list of custom tracks, not a championship. */
  kind?: 'tracks';
  organizer: string;
  name: string;
  groups: { name: string; entries: RawCustomEventEntry[] }[];
}

/** One row of the official Festival Playlist table (forza.net/fh6playlists). */
export interface RawPlaylistRow {
  row: number;
  /** "S07 City Life - Summer" (a season) or "S07 City Life" (series-wide rows). */
  seasonLabel: string;
  reward: string;
  type: string;
  name: string;
  requirement: string;
  route: string;
}

export interface RawPlaylist {
  /** Season the page says is live, e.g. "City Life - Summer". */
  currentSeasonLabel?: string;
  /** Last day of the live season as written on the page, e.g. "November 12". */
  currentSeasonEnds?: string;
  /** When forza.net last updated the page (ISO). */
  updatedAt?: string;
  rows: RawPlaylistRow[];
}

/** One car in a meta ranking (e.g. Noa Miyako's table for "S1 800 Road"). */
export interface RawMetaEntry {
  tab: string;
  row: number;
  carClass: CarClass;
  surface: Surface;
  car: CarRef;
  /** Tier as written: "Meta+", "Meta", "T0.5", "T1"… */
  tier: string;
  /** Position inside the table (1 = best). */
  rank: number;
  drivetrain?: string;
  difficulty?: string;
  tires?: string;
  /** Tune profile as written ("全能" all-round, "动力" power, "操控" handling). */
  role?: string;
  /** Tuners whose tune for this car is recommended (search them in game by gamertag). */
  tuners: string[];
  shareCode?: string;
  notes?: string;
  raw: Record<string, string>;
}

/** A fact about an existing car from a non-catalog source (e.g. its rarity from the wiki). */
export interface RawCarAttribute {
  tab: string;
  row: number;
  car: CarRef;
  rarity?: string;
  /** Stock drivetrain: FWD, RWD or AWD. */
  drivetrain?: string;
  /** Photo of the car (thumbnail URL), ADR-0013. */
  image?: string;
}

/** A dated "news" row of a meta table: a car whose tune/tier was updated, or a new car. */
export interface RawMetaUpdate {
  tab: string;
  row: number;
  kind: 'update' | 'new-car';
  carClass: CarClass;
  surface: Surface;
  car: CarRef;
  tier: string;
  tuners: string[];
  /** ISO date when the table states it (Noa's update log does; the new-cars tab does not). */
  date?: string;
  notes?: string;
}

/** A car at the top of a Rivals leaderboard (1st or 2nd most used) for a track and class. */
export interface RawRivalsPick {
  tab: string;
  row: number;
  track: string;
  surface: Surface;
  carClass: CarClass;
  choice: 1 | 2;
  car: CarRef;
}

/** A car picked by a community list (fhstats online meta, LogikJ, Attax Johnson…). */
export interface RawListEntry {
  tab: string;
  row: number;
  car: CarRef;
  carClass: CarClass;
  surface: Surface;
  level: ListLevel;
  /** As written by the source ("Meta+", "Offmeta", "Pure Handling"…). */
  label: string;
  style?: TuneStyle;
  /** The source says the build is pure handling / pure power (strong in Rivals, weak online). */
  extreme?: boolean;
  /** The source says the car is good online (lobbies), not only in Rivals. */
  online?: boolean;
  tuners: string[];
  /** When the source last changed this pick (ISO date), if it says. */
  date?: string;
}

/** Rivals leaderboard statistics of a car in a class × surface (e.g. fhstats). */
export interface RawRivalsStat {
  tab: string;
  row: number;
  car: CarRef;
  /** Other names the source uses for the same car. */
  altNames: string[];
  carClass: CarClass;
  surface: Surface;
  top10: number;
  top50: number;
  wins: number;
}

/** Kind of playlist event a community sheet recommends a car for (matched to forza.net's types). */
export type EventPickKind =
  | 'championship'
  | 'trial'
  | 'weekly-challenge'
  | 'time-attack'
  | 'speed-trap'
  | 'speed-zone'
  | 'drift-zone'
  | 'danger-sign'
  | 'drag'
  | 'trailblazer';

/**
 * A car (and usually a tune) a community sheet recommends for one event of a playlist week
 * (LogikJ's season tabs, Noa Miyako's weekly tab).
 */
export interface RawEventPick {
  tab: string;
  row: number;
  /** The week: series number and season. */
  series: number;
  season: 'summer' | 'autumn' | 'winter' | 'spring';
  kind: EventPickKind;
  /** The event's name as the sheet writes it (may differ from forza.net's, or be in Chinese). */
  eventName: string;
  car: CarRef;
  tuner?: string;
  tuneName?: string;
  shareCode?: string;
  notes?: string;
}

/** Season dates of one series, from its official article on forza.net (ADR-0027). */
export interface RawPlaylistSeries {
  series: number;
  seriesName: string;
  /** When forza.net published the article (ISO); used to place the dates in a year. */
  publishedAt?: string;
  seasons: { season: RawEventPick['season']; startsOn: string; endsOn: string }[];
}

/**
 * An event of a playlist week as a backup source writes it (LogikJ's season tabs, ADR-0027).
 * Used only for a week the official table does not have yet.
 */
export interface RawBackupEvent {
  tab: string;
  row: number;
  series: number;
  season: RawEventPick['season'];
  kind: EventPickKind;
  name: string;
  /** Surface written next to the kind: "Road Sprint", "Street", "Dirt", "CC"… */
  surfaceText?: string;
  /** The restriction in forza.net's style: "Ford - B Class", "1984 Honda City E II; Photo". */
  requirement: string;
}

/**
 * A row of a source table as the original shows it, for the mirror page (ADR-0037). Cells keep
 * the source's text, in column order; the build translates, filters opted-out tuners and links.
 */
export interface RawMirrorRow {
  /** Row number in the original (1-based), when it is a sheet row. */
  row?: number;
  /** Cells in column order, as written ("" for an empty cell). */
  cells: string[];
  /** A heading inside the tab (a week title, a group name): shown across the whole table. */
  heading?: boolean;
  /** Class the source shows outside the text (kleis' fill colour of column A). */
  carClass?: CarClass;
  /** The car this row is about, as the adapter reads it (links the car column to its page). */
  car?: CarRef;
  /**
   * Rows about one person (a team member's accounts on several platforms): when one of them
   * names a tuner who opted out, all of them go.
   */
  group?: string;
}

/** One tab of the original, mirrored (ADR-0037). */
export interface RawMirrorTab {
  /** Stable id for the page anchor: the tab id in sources.yaml, or the original's own id. */
  id: string;
  /** Tab name as written in the original. */
  name: string;
  /** Link to this tab in the original, when the source has one per tab (Google gid, QQ tab). */
  url?: string;
  /** `text`: a free-text tab (an introduction), shown as paragraphs, not as a grid. */
  kind?: 'table' | 'text';
  /** Column titles as written ("" for a column without a title). */
  columns: string[];
  /** Columns (0-based) that hold tuner gamertags: linked to tuner pages, opt-out removes them. */
  tunerColumns?: number[];
  /** Column (0-based) that holds the car's name: linked to the car page when recognised. */
  carColumn?: number;
  /** One tune per row: a row whose tuner opted out is dropped (otherwise the cell is blanked). */
  rowPerTune?: boolean;
  /**
   * Columns that belong to the tune the tuner column names (share code, what it is made for).
   * When that tuner opted out, their part of these cells goes too (their line, when a cell lists
   * several tunes one per line), and a row left without any tune is dropped.
   */
  tuneColumns?: number[];
  /**
   * Columns merged over a block of rows in the original and shown on its first row only (an
   * event, a tier). When that first row is dropped, the text moves down to the next row.
   */
  blockColumns?: number[];
  /** Set by the sync: the tab could not be read this time, so this is the last good read. */
  stale?: boolean;
  rows: RawMirrorRow[];
}

/** The tables the site reads from a source, as the original shows them (ADR-0037). */
export interface RawMirror {
  /**
   * `zh` when the source writes in Chinese: its cells are translated (ADR-0014). Any other
   * source is shown as written; Chinese or Japanese text in it is a name (a livery, a gamertag).
   */
  language?: 'zh';
  tabs: RawMirrorTab[];
}

/** Everything an adapter can extract. This object is also the per-source snapshot. */
export interface AdapterOutput {
  catalog: CatalogCar[];
  tunes: RawTune[];
  lapTimes: RawLapTime[];
  customEvents: RawCustomEvent[];
  playlists: RawPlaylist[];
  meta: RawMetaEntry[];
  metaUpdates: RawMetaUpdate[];
  carAttributes: RawCarAttribute[];
  rivals: RawRivalsPick[];
  lists: RawListEntry[];
  rivalsStats: RawRivalsStat[];
  eventPicks: RawEventPick[];
  playlistSeries: RawPlaylistSeries[];
  backupEvents: RawBackupEvent[];
  /** The source's tables as the original shows them, for its mirror page (ADR-0037). */
  mirror?: RawMirror;
  warnings: string[];
}

export type TabPayload =
  | { kind: 'table'; rows: Table }
  | { kind: 'workbook'; bytes: Buffer }
  | { kind: 'json'; data: unknown };

export interface AdapterInput {
  source: SourceDef;
  tabs: Record<string, TabPayload>;
}

export interface Adapter {
  id: string;
  parse(input: AdapterInput): AdapterOutput | Promise<AdapterOutput>;
}

export const emptyOutput = (): AdapterOutput => ({
  catalog: [],
  tunes: [],
  lapTimes: [],
  customEvents: [],
  playlists: [],
  meta: [],
  metaUpdates: [],
  carAttributes: [],
  rivals: [],
  lists: [],
  rivalsStats: [],
  eventPicks: [],
  playlistSeries: [],
  backupEvents: [],
  warnings: [],
});

/** Fills fields added after a snapshot was written, so old snapshots stay readable. */
export const withDefaults = (o: Partial<AdapterOutput>): AdapterOutput => ({
  ...emptyOutput(),
  ...o,
});

export const countRecords = (o: AdapterOutput): number =>
  o.catalog.length +
  o.tunes.length +
  o.lapTimes.length +
  o.customEvents.reduce((n, e) => n + e.groups.reduce((m, g) => m + g.entries.length, 0), 0) +
  o.playlists.reduce((n, p) => n + p.rows.length, 0) +
  o.meta.length +
  o.metaUpdates.length +
  o.carAttributes.length +
  o.rivals.length +
  o.lists.length +
  o.rivalsStats.length +
  o.eventPicks.length +
  o.playlistSeries.reduce((n, s) => n + s.seasons.length, 0) +
  o.backupEvents.length;

export function requireTab<K extends TabPayload['kind']>(
  input: AdapterInput,
  tabId: string,
  kind: K,
): Extract<TabPayload, { kind: K }> {
  const payload = input.tabs[tabId];
  if (!payload) throw new Error(`[${input.source.id}] missing tab payload "${tabId}"`);
  if (payload.kind !== kind) {
    throw new Error(`[${input.source.id}/${tabId}] expected ${kind} payload, got ${payload.kind}`);
  }
  return payload as Extract<TabPayload, { kind: K }>;
}
