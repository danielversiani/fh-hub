import type { BrowseCar, BrowseLap, BrowseMeta, BrowseRole, BrowseTune } from '../lib/browse';
import {
  CLASS_COLORS,
  CLASS_ORDER,
  DIFFICULTY_COLORS,
  formatShareCode,
  RARITY_COLORS,
  PLATFORM_TIER_COLORS,
  PLATFORM_TIER_ORDER,
  TIER_COLORS,
  TIER_LABELS,
} from '../lib/ui';
import { slugify } from '../../pipeline/lib/text';
import type {
  CarClass,
  Difficulty,
  PlatformTier,
  Rarity,
  Surface,
  Tier,
} from '../../pipeline/schema/enums';

type RoleTag = NonNullable<BrowseRole['tags']>[number];

/** Texts of the notes under a car's tier. */
export interface TierNoteLabels {
  /** "Nas tabelas": introduces what each source calls the car. */
  inTables: string;
  /** "{n}× no top 10 de Rivais" */
  rivalsTop10: string;
  tags: Record<RoleTag, string>;
  tagHelp: Record<RoleTag, string>;
}

export interface CarCardLabels extends TierNoteLabels {
  shareCode: string;
  copy: string;
  copied: string;
  noCode: string;
  tuneBy: string;
  recommendedWhy: string;
  defaultTier: string;
  otherTunes: string;
  /** "Também recomendadas pela tabela de meta" */
  alsoRecommended: string;
  noTunes: string;
  obtain: string;
  auction: string;
  openPage: string;
  stock: string;
  notes: string;
  /** Site language: picks the translated notes and names. */
  lang: 'pt-br' | 'en';
  worldRecord: string;
  lapBy: string;
  /** "{source} logged a newer version on {date}…" (with and without a share code). */
  newerVersion: string;
  newerVersionCode: string;
  /** Platform tier names (Meta+, Meta, Off-meta, Rivais, Nicho). */
  tiers: Record<PlatformTier, string>;
  brainAfk: string;
  brainAfkHelp: string;
  /** "Recomendada pelo Forza Paddock" */
  recommended: string;
  spec: { drivetrain: string; tires: string; style: string; difficulty: string; published: string };
  surfaces: Record<string, string>;
  categories: Record<string, string>;
  tires: Record<string, string>;
  rarities: Record<string, string>;
  roles: Record<string, string>;
  difficulties: Record<string, string>;
  obtainMethods: Record<string, string>;
  /** Car type slug → name in the site's language. */
  carTypes: Record<string, string>;
}

export interface Build {
  cls: CarClass | null;
  surface: Surface | null;
  /** The platform's tier here; undefined when no source cites the car in this class × surface. */
  tier?: PlatformTier;
  rank?: number;
  /** Why: "Noa Miyako: T0.5 · fhstats: Meta". */
  evidence: string[];
  rivalsTop10?: number;
  tags?: BrowseRole['tags'];
  tunes: BrowseTune[];
  /** Lap times from time sheets for this car in this class (road only). */
  laps: BrowseLap[];
}

const TIER_ORDER: readonly Tier[] = ['meta-plus', 'meta', 't0.5', 't1', 't1.5', 't2', 't3'];
const tierIndex = (t: Tier) => TIER_ORDER.indexOf(t);
/** Platform tier order; builds no source cites come last. */
export const platformIndex = (t: PlatformTier | undefined) =>
  t ? PLATFORM_TIER_ORDER.indexOf(t) : PLATFORM_TIER_ORDER.length;
const SURFACE_ORDER: readonly (Surface | null)[] = ['road', 'dirt', 'cross-country', null];

/**
 * The Forza Paddock's own pick first (ADR-0020), then better tier, credited by the meta table,
 * has a share code, table rank, internal score.
 */
export const compareTunes = (a: BrowseTune, b: BrowseTune) =>
  Number(Boolean(b.recommended)) - Number(Boolean(a.recommended)) ||
  tierIndex(a.tier ?? 't3') - tierIndex(b.tier ?? 't3') ||
  Number(b.credited) - Number(a.credited) ||
  Number(Boolean(b.code)) - Number(Boolean(a.code)) ||
  (a.rank ?? 9999) - (b.rank ?? 9999) ||
  b.score - a.score ||
  a.id.localeCompare(b.id);

/**
 * One "build" per class × surface: the car's tier there in the platform's ranking (ADR-0017; none
 * when no source cites it) and its tunes, best first.
 */
export function buildsFor(
  tunes: readonly BrowseTune[],
  meta: readonly BrowseMeta[],
  filter: { cls?: string; surface?: string } = {},
  laps: readonly BrowseLap[] = [],
): Build[] {
  const builds = new Map<string, Build>();
  const keyOf = (cls: string | null, surface: string | null) => `${cls ?? '?'}|${surface ?? '?'}`;
  const metaByKey = new Map(meta.map((m) => [keyOf(m.cls, m.surface), m]));
  for (const t of tunes) {
    const key = keyOf(t.cls, t.surface);
    const m = metaByKey.get(key);
    const build: Build = builds.get(key) ?? {
      cls: t.cls,
      surface: t.surface,
      tier: m?.tier,
      rank: m?.rank,
      evidence: m?.evidence ?? [],
      rivalsTop10: m?.rivalsTop10,
      tags: m?.tags,
      tunes: [],
      laps: laps.filter((l) => t.surface === 'road' && l.cls === t.cls),
    };
    build.tunes.push(t);
    builds.set(key, build);
  }
  return [...builds.values()]
    .filter(
      (b) =>
        (!filter.cls || b.cls === filter.cls) && (!filter.surface || b.surface === filter.surface),
    )
    .map((b) => ({ ...b, tunes: [...b.tunes].sort(compareTunes) }))
    .sort(
      (a, b) =>
        platformIndex(a.tier) - platformIndex(b.tier) ||
        CLASS_ORDER.indexOf(b.cls ?? 'D') - CLASS_ORDER.indexOf(a.cls ?? 'D') ||
        (a.surface ?? 'z').localeCompare(b.surface ?? 'z'),
    );
}

/** "Concessionária, Roleta" + whether the auction house is worth a look (owner's rule). */
export function obtainText(
  methods: readonly string[],
  labels: Pick<CarCardLabels, 'obtainMethods'>,
): { text: string; auction: boolean } {
  return {
    text: methods.map((m) => labels.obtainMethods[m] ?? m).join(', '),
    // Wheelspin / playlist cars that the Autoshow does not sell are traded at the auction house.
    auction:
      methods.some((m) => m === 'wheelspin' || m === 'seasonal') &&
      !methods.some((m) => m === 'autoshow' || m === 'autoshow-dlc'),
  };
}

/** The car's photo (Forza Wiki, ADR-0013), 16:9, loaded only when visible. */
export function CarPhoto({ car, class: className = '' }: { car: BrowseCar; class?: string }) {
  if (!car.image) return null;
  return (
    <div class={`car-photo ${className}`}>
      <img
        src={car.image}
        alt={car.name}
        loading="lazy"
        decoding="async"
        referrerpolicy="no-referrer"
      />
    </div>
  );
}

export function ClassChip({
  cls,
  pi,
}: {
  cls: CarClass | null | undefined;
  pi?: number | undefined;
}) {
  if (!cls) return null;
  return (
    <span class="chip text-white" style={{ background: CLASS_COLORS[cls] }}>
      {cls}
      {pi !== undefined && <span class="ml-1 font-semibold opacity-90">{pi}</span>}
    </span>
  );
}

export function RarityChip({ rarity, label }: { rarity: Rarity | undefined; label: string }) {
  if (!rarity) return null;
  return (
    <span class="chip chip-outline" style={{ color: RARITY_COLORS[rarity] }}>
      {label}
    </span>
  );
}

export function TierChip({ tier, muted = false }: { tier: Tier; muted?: boolean }) {
  return (
    <span
      class="chip text-white"
      style={{ background: TIER_COLORS[tier], opacity: muted ? 0.55 : 1 }}
    >
      {TIER_LABELS[tier]}
    </span>
  );
}

/** The platform's tier chip (Meta+, Meta, Off-meta, Rivais, Nicho). */
export function PlatformChip({ tier, label }: { tier: PlatformTier; label: string }) {
  return (
    <span class="chip text-white" style={{ background: PLATFORM_TIER_COLORS[tier] }}>
      {label}
    </span>
  );
}

/**
 * Tags beside the tier: "Meta" + "Rivais" says the car is probably stronger in Rivals than online
 * (owner, 2026-12-24). The platform's own pick has a chip of its own on the tune. Each one opens
 * its explanation by tap, click or keyboard, like the chip below.
 */
export function RoleTags({ tags, labels }: { tags?: BrowseRole['tags']; labels: TierNoteLabels }) {
  const shown = (tags ?? []).filter((tag) => tag !== 'featured');
  return (
    <>
      {shown.map((tag) => (
        <details class="open:w-full">
          <summary class={`alt-tag alt-tag-${tag}`} title={labels.tagHelp[tag]}>
            {labels.tags[tag]}
          </summary>
          <span class="mt-1 block max-w-prose text-xs text-muted">{labels.tagHelp[tag]}</span>
        </details>
      ))}
    </>
  );
}

/** What each source calls the car, in its own words: "Nas tabelas Noa Miyako: Meta+ · …". */
export function TierNotes({
  evidence,
  rivalsTop10,
  labels,
}: {
  evidence: readonly string[];
  rivalsTop10?: number | undefined;
  labels: TierNoteLabels;
}) {
  const facts = [
    ...evidence,
    ...(rivalsTop10 ? [labels.rivalsTop10.replace('{n}', String(rivalsTop10))] : []),
  ];
  if (facts.length === 0) return null;
  return (
    <p class="text-xs text-muted">
      {evidence.length > 0 && <span class="label mr-1.5">{labels.inTables}</span>}
      {facts.join(' · ')}
    </p>
  );
}

/**
 * "Cérebro desligado": a tune so strong and easy it needs no thinking (ADR-0018). The explanation
 * used to live only in the hover title; now a native disclosure opens it by tap, click, Enter or
 * Space and screen readers announce the state (UX pass 2026-12-18, S14). A <details> rather than a
 * button with state because the chip is also rendered without hydration (home news, playlist),
 * where a Preact handler never runs. `.brain-afk` makes the summary inline-block, which drops the
 * disclosure triangle; the -webkit pseudo-element covers older Safari. The hover title stays.
 */
export function BrainAfkChip({ label, help }: { label: string; help: string }) {
  return (
    <details class="open:w-full">
      <summary class="brain-afk [&::-webkit-details-marker]:hidden" title={help}>
        {label}
      </summary>
      <span class="mt-1 block max-w-prose text-xs text-muted">{help}</span>
    </details>
  );
}

/** The Forza Paddock's own pick (owner's sheet, ADR-0020). */
export function RecommendedChip({ label }: { label: string }) {
  return <span class="fp-pick">★ {label}</span>;
}

export function DifficultyText({ difficulty, label }: { difficulty: Difficulty; label: string }) {
  return (
    <span class="font-semibold" style={{ color: DIFFICULTY_COLORS[difficulty] }}>
      {label}
    </span>
  );
}

function CodeBox({ tune, labels }: { tune: BrowseTune; labels: CarCardLabels }) {
  if (!tune.code) {
    return (
      <p class="code-box text-sm text-muted">{labels.noCode.replace('{tuner}', tune.tunerName)}</p>
    );
  }
  return (
    <div class="code-box">
      <div>
        <p class="label">{labels.shareCode}</p>
        <p class="code-digits">{formatShareCode(tune.code)}</p>
      </div>
      <button
        type="button"
        data-copy={tune.code}
        data-copied-label={labels.copied}
        title={labels.copy}
        aria-label={labels.copy}
        class="rounded-xs border border-border px-2.5 py-1.5 text-sm text-muted hover:border-accent hover:text-text"
      >
        ⧉
      </button>
    </div>
  );
}

/** The meta table's columns for a tune: drivetrain, tires, style, difficulty. */
function Specs({ tune, labels }: { tune: BrowseTune; labels: CarCardLabels }) {
  /** Label, value and, optionally, classes for the cell. */
  const specs: [string, preact.ComponentChildren, string?][] = [];
  if (tune.drivetrain) specs.push([labels.spec.drivetrain, tune.drivetrain]);
  if (tune.tires) specs.push([labels.spec.tires, labels.tires[tune.tires] ?? tune.tires]);
  if (tune.role) specs.push([labels.spec.style, labels.roles[tune.role] ?? tune.role]);
  if (tune.brainAfk)
    specs.push([
      labels.spec.difficulty,
      <BrainAfkChip label={labels.brainAfk} help={labels.brainAfkHelp} />,
      // The open explanation takes the whole row instead of one narrow column.
      'has-open:col-span-full',
    ]);
  else if (tune.difficulty)
    specs.push([
      labels.spec.difficulty,
      <DifficultyText
        difficulty={tune.difficulty}
        label={labels.difficulties[tune.difficulty] ?? tune.difficulty}
      />,
    ]);
  // The tune's own date is its publication date, in a field of its own; "updated" belongs to the
  // sheets' changes (subiu, caiu, entrou), shown in the updates (owner, 2026-11-22).
  if (tune.date) specs.push([labels.spec.published, formatDay(tune.date, labels.lang)]);
  if (specs.length === 0) return null;
  return (
    <dl class="specs">
      {specs.map(([label, value, cellClass]) => (
        <div class={cellClass}>
          <dt class="label">{label}</dt>
          <dd>{value}</dd>
        </div>
      ))}
    </dl>
  );
}

function LapChips({
  tune,
  laps,
  labels,
}: {
  tune?: BrowseTune;
  laps: readonly BrowseLap[];
  labels: CarCardLabels;
}) {
  const refs = tune?.laps ?? [];
  if (refs.length === 0 && laps.length === 0) return null;
  return (
    <ul class="flex flex-wrap gap-1.5">
      {refs.map((r) => (
        <li class="lap-chip">
          <span class="tabular-nums">{r.time}</span> · {r.track}
          {r.worldRecord && <span class="ml-1 text-accent">{labels.worldRecord}</span>}
        </li>
      ))}
      {laps.map((l) => (
        <li class="lap-chip" title={l.tuner ? `${l.driver} · ${l.tuner}` : l.driver}>
          <span class="tabular-nums">{l.time}</span> · {l.track}
          <span class="ml-1 text-muted">{labels.lapBy.replace('{driver}', l.driver)}</span>
          {/* The tune's author in text, not only in the hover title (S14, 2026-12-18); most
              drivers lap their own tunes, so it shows only when the names differ. */}
          {l.tuner && !sameName(l.tuner, l.driver) && (
            <span class="ml-1 text-muted">
              · <span class="lowercase">{labels.tuneBy}</span> {l.tuner}
            </span>
          )}
        </li>
      ))}
    </ul>
  );
}

/** The meta table's note, already translated by the pipeline (ADR-0014); hidden when empty. */
function Notes({ tune, labels }: { tune: BrowseTune; labels: CarCardLabels }) {
  const text = tune.notes?.[labels.lang];
  if (!text) return null;
  return (
    <p class="text-sm">
      <span class="label mr-1.5">{labels.notes}</span>
      {text}
    </p>
  );
}

/** Same gamertag apart from case and spacing (the sheets and tuners.json spell them freely). */
const sameName = (a: string, b: string) =>
  a.replace(/\s+/g, '').toLowerCase() === b.replace(/\s+/g, '').toLowerCase();

/** "19 ago 2026" in the site's language. */
export const formatDay = (iso: string, lang: string) =>
  new Intl.DateTimeFormat(lang === 'en' ? 'en' : 'pt-BR', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  }).format(new Date(iso));

/** The tune's name in the site's language (a few tuners write it in Chinese). */
const tuneName = (tune: BrowseTune, labels: CarCardLabels) =>
  tune.nameI18n?.[labels.lang] || tune.name;

export const carTypeName = (type: string, labels: Pick<CarCardLabels, 'carTypes'>) =>
  labels.carTypes[slugify(type)] ?? type;

/** A tune in full: tuner, name, date, share code, specs, laps and notes. */
function TopTune({
  tune,
  laps = [],
  labels,
  base,
}: {
  tune: BrowseTune;
  laps?: readonly BrowseLap[];
  labels: CarCardLabels;
  base: string;
}) {
  return (
    <>
      {tune.recommended && <RecommendedChip label={labels.recommended} />}
      <div>
        <p class="label">{labels.tuneBy}</p>
        <a href={`${base}/tuners/${tune.tuner}/`} class="tuner-name">
          {tune.tunerName}
        </a>
        {!tune.fromMeta && <p class="mt-0.5 text-sm text-muted">{tuneName(tune, labels)}</p>}
        <NewerVersion tune={tune} labels={labels} />
      </div>
      <CodeBox tune={tune} labels={labels} />
      <Specs tune={tune} labels={labels} />
      <LapChips tune={tune} laps={laps} labels={labels} />
      <Notes tune={tune} labels={labels} />
      {tune.credited && !tune.fromMeta && <p class="text-xs text-muted">{labels.recommendedWhy}</p>}
    </>
  );
}

/** A source logged a newer version than this tune's code (Tune.newerVersion). */
function NewerVersion({ tune, labels }: { tune: BrowseTune; labels: CarCardLabels }) {
  if (!tune.newer) return null;
  return (
    <p class="mt-1 border-l-2 border-l-warn pl-2 text-xs text-warn">
      {(tune.code ? labels.newerVersionCode : labels.newerVersion)
        .replace('{date}', formatDay(tune.newer.date, labels.lang))
        .replace('{source}', tune.newer.source)
        .replace('{tuner}', tune.tunerName)}
    </p>
  );
}

/** A tune in one line (tuner, name, code), with its specs (date included) and notes below. */
function TuneRow({
  tune: t,
  labels,
  base,
  surface = false,
}: {
  tune: BrowseTune;
  labels: CarCardLabels;
  base: string;
  /** Show the tune's surface (lists that mix surfaces). */
  surface?: boolean;
}) {
  return (
    <li class="flex flex-col gap-1.5 py-2.5">
      {/* py + negative my: a ≥ 24 px hit area without moving the line (S3, 2026-12-18). */}
      <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
        <a
          href={`${base}/tuners/${t.tuner}/`}
          class="-my-1 inline-block py-1 font-semibold hover:text-accent"
        >
          {t.tunerName}
        </a>
        {!t.fromMeta && <span class="text-xs text-muted">{tuneName(t, labels)}</span>}
        {surface && t.surface && (
          <span class="text-xs text-season">· {labels.surfaces[t.surface]}</span>
        )}
        {t.recommended && <RecommendedChip label={labels.recommended} />}
        {t.brainAfk && <BrainAfkChip label={labels.brainAfk} help={labels.brainAfkHelp} />}
        <span class="ml-auto">
          {t.code ? (
            <button
              type="button"
              data-copy={t.code}
              data-copied-label={labels.copied}
              title={labels.copy}
              class="-my-0.5 rounded-xs border border-border px-2 py-1 font-mono text-xs tabular-nums hover:border-accent"
            >
              {formatShareCode(t.code)}
            </button>
          ) : (
            <span class="text-xs text-muted">{labels.noCode.replace('{tuner}', t.tunerName)}</span>
          )}
        </span>
      </div>
      <NewerVersion tune={t} labels={labels} />
      <Specs tune={t} labels={labels} />
      {(t.laps?.length ?? 0) > 0 && <LapChips tune={t} laps={[]} labels={labels} />}
      <Notes tune={t} labels={labels} />
    </li>
  );
}

/**
 * The best tune, then every other tune the meta table recommends (always in view: a tuner the
 * table names must not hide behind the "+N" list, owner 2026-12-14), then the rest, folded.
 */
export function splitBuildTunes(tunes: readonly BrowseTune[]) {
  const [top, ...rest] = tunes;
  return {
    top,
    recommended: rest.filter((t) => t.credited),
    others: rest.filter((t) => !t.credited),
  };
}

function BuildCard({ build, labels, base }: { build: Build; labels: CarCardLabels; base: string }) {
  const { top, recommended, others } = splitBuildTunes(build.tunes);
  return (
    <div class="build-card flex flex-col gap-3">
      <div class="flex flex-wrap items-center gap-2">
        {build.tier && <PlatformChip tier={build.tier} label={labels.tiers[build.tier]} />}
        <ClassChip cls={build.cls} />
        <RoleTags tags={build.tags} labels={labels} />
      </div>
      {build.evidence.length > 0 || build.rivalsTop10 ? (
        <TierNotes evidence={build.evidence} rivalsTop10={build.rivalsTop10} labels={labels} />
      ) : (
        <p class="text-xs text-muted">{labels.defaultTier}</p>
      )}
      {top ? (
        <TopTune tune={top} laps={build.laps} labels={labels} base={base} />
      ) : (
        <p class="text-sm text-muted">{labels.noTunes}</p>
      )}
      {recommended.length > 0 && (
        <div class="text-sm">
          <p class="text-xs text-muted">{labels.alsoRecommended}</p>
          <ul class="mt-1 divide-y divide-border">
            {recommended.map((t) => (
              <TuneRow tune={t} labels={labels} base={base} />
            ))}
          </ul>
        </div>
      )}
      {others.length > 0 && (
        <details class="text-sm">
          <summary class="text-muted hover:text-text">
            {labels.otherTunes.replace('{n}', String(others.length))} ▾
          </summary>
          <ul class="mt-2 divide-y divide-border">
            {others.map((t) => (
              <TuneRow tune={t} labels={labels} base={base} />
            ))}
          </ul>
        </details>
      )}
    </div>
  );
}

export interface NewsTunesLabels {
  /** "Tune desta atualização · {date}" */
  updated: string;
  /** "Outras tunes deste carro na classe {cls} nesta lista ({n})" */
  more: string;
  /** "Esta lista não tem outras tunes deste carro na classe {cls}." */
  none: string;
}

/**
 * The tunes behind one home-page update (owner, 2026-11-14): the updated tune(s) first, in full,
 * then the source's other tunes for the same car and class (only that source's, 2026-11-22), so
 * the update can be explored in place.
 */
export function NewsTunes({
  updated,
  others,
  cls,
  date,
  labels,
  newsLabels,
  base,
  href,
}: {
  updated: readonly BrowseTune[];
  others: readonly BrowseTune[];
  cls: CarClass | null;
  /** When the sheet changed (the update's date, already formatted). */
  date: string;
  labels: CarCardLabels;
  newsLabels: NewsTunesLabels;
  base: string;
  href: string;
}) {
  return (
    <div class="flex flex-col gap-3">
      {updated.map((t) => (
        <div class="build-card news-updated flex flex-col gap-3">
          <p class="label text-season">{newsLabels.updated.replace('{date}', date)}</p>
          <TopTune tune={t} labels={labels} base={base} />
        </div>
      ))}
      {others.length > 0 && (
        <div class="text-sm">
          <p class="label">
            {newsLabels.more.replace('{cls}', cls ?? '').replace('{n}', String(others.length))}
          </p>
          <ul class="mt-1 divide-y divide-border">
            {others.map((t) => (
              <TuneRow tune={t} labels={labels} base={base} surface />
            ))}
          </ul>
        </div>
      )}
      {updated.length === 0 && others.length === 0 && (
        <p class="text-sm text-muted">{newsLabels.none.replace('{cls}', cls ?? '')}</p>
      )}
      <a href={href} class="-my-1 inline-block self-end py-1 text-sm text-accent hover:underline">
        {labels.openPage} →
      </a>
    </div>
  );
}

interface Props {
  car: BrowseCar;
  builds: Build[];
  labels: CarCardLabels;
  /** "" for Portuguese, "/en" for English: links to tuner pages. */
  base: string;
  /** Link to the car's own page (omitted on the car page itself). */
  href?: string;
}

/** The expanded view of a car: its builds grouped by surface (asphalt, dirt, cross country). */
export default function CarCard({ car, builds, labels, base, href }: Props) {
  const obtain = obtainText(car.obtain, labels);
  const groups = SURFACE_ORDER.map((surface) => ({
    surface,
    builds: builds.filter((b) => b.surface === surface),
  })).filter((g) => g.builds.length > 0);
  // Stock class, PI and drivetrain: a footnote, since a tune changes all three (owner's request).
  const stock = [car.cls && `${car.cls} ${car.pi ?? ''} PI`, car.drivetrain]
    .filter(Boolean)
    .join(' · ');
  return (
    <div class="flex flex-col gap-5">
      <div class="flex flex-col gap-4 sm:flex-row sm:items-center">
        {car.image && <CarPhoto car={car} class="sm:w-64" />}
        <div class="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm text-muted">
          <span>{car.types.map((type) => carTypeName(type, labels)).join(', ')}</span>
          {obtain.text && (
            <span>
              <span class="label mr-1.5">{labels.obtain}</span>
              {obtain.text}
              {obtain.auction && <span class="ml-1.5 text-text">· {labels.auction}</span>}
            </span>
          )}
        </div>
      </div>
      {groups.length === 0 ? (
        <p class="text-sm text-muted">{labels.noTunes}</p>
      ) : (
        groups.map((g) => (
          <section>
            <h4 class="surface-divider">
              <span>{g.surface ? labels.surfaces[g.surface] : labels.surfaces.unknown}</span>
            </h4>
            <div class="mt-3 grid gap-3 md:grid-cols-2">
              {g.builds.map((b) => (
                <BuildCard build={b} labels={labels} base={base} />
              ))}
            </div>
          </section>
        ))
      )}
      <p class="flex flex-wrap items-center gap-x-4 gap-y-1 border-t border-border pt-3 text-xs text-muted">
        {stock && (
          <span>
            {labels.stock}: {stock}
          </span>
        )}
        {href && (
          <a href={href} class="-my-1 ml-auto inline-block py-1 text-accent hover:underline">
            {labels.openPage} →
          </a>
        )}
      </p>
    </div>
  );
}
