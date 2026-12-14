import type { CarRef, RawMirrorTab } from '../adapters/types';
import { slugify } from '../lib/text';
import { lapRefParser, lapRefStripper } from '../normalize/lap-refs';
import type { Localized, Mirror, MirrorCell, MirrorRow, MirrorTab } from '../schema/entities';
import type { SourceDef } from '../schema/source';
import type { SourceResult } from './dataset';

/**
 * Mirror pages (ADR-0037): each source's tables as the original shows them, translated, with
 * credit and links. The adapter hands over the tables (`AdapterOutput.mirror`); this step:
 * - translates text in another language through the translation memory (ADR-0014), lap times
 *   included as text; a cell still without translation is hidden and listed for review;
 * - removes tuners who opted out (ADR-0016): their row when the table has one tune per row,
 *   otherwise the cell that names them;
 * - links the car of each row and the tuners to their pages when the site knows them.
 */

const HAN = /\p{Script=Han}/u;
const PLACEHOLDER = /\{([a-z]+)\}/g;
const HAS_PLACEHOLDER = /\{[a-z]+\}/;

const escapeRegExp = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

interface Template {
  pattern: RegExp;
  names: string[];
  value: Localized;
}

/**
 * Memory keys with placeholders ("车展购入 调校师: {tuner} 调校代码: {code}") translate a whole
 * family of cells; each `{name}` takes any text and is copied into the translation.
 */
function compileTemplates(memory: Readonly<Record<string, Localized>>): Template[] {
  return Object.entries(memory)
    .filter(([key]) => HAS_PLACEHOLDER.test(key))
    .map(([key, value]) => {
      const names: string[] = [];
      const source = key
        .split(/\{([a-z]+)\}/)
        .map((part, i) => {
          // Spaces are optional, and half- and full-width colons and commas are the same.
          if (i % 2 === 0)
            return escapeRegExp(part)
              .replace(/\s+/g, '\\s*')
              .replace(/[:：]/g, '\\s*[:：]\\s*')
              .replace(/[,，]/g, '\\s*[,，]\\s*');
          names.push(part);
          return '(.+?)';
        })
        .join('');
      return { pattern: new RegExp(`^${source}$`, 'u'), names, value };
    })
    .sort((a, b) => b.pattern.source.length - a.pattern.source.length);
}

const fill = (text: string, values: Record<string, string>) =>
  text.replace(PLACEHOLDER, (whole, name: string) => values[name] ?? whole);

/**
 * Translator for mirror cells. Returns the text itself when it needs no translation, a
 * `Localized` when the memory has it, or `undefined` when it is still missing.
 * - Lap times quoted in the text ("白川1:04.3") are written out as "Shirakawa 1:04.3": the memory's
 *   translations leave them out, because the other pages show them as chips.
 * - In a template, a placeholder named `{text…}` is translated in turn ("S{n}赛季加强 {text}" for
 *   "S8赛季加强 白川1:00.6 滑成宝马"); `{name…}` and `{tuner…}` are copied as written; any other
 *   placeholder (a number, a code) must hold no Chinese.
 */
export function mirrorTranslator(
  memory: Readonly<Record<string, Localized>>,
  trackAliases: Readonly<Record<string, string>>,
) {
  const templates = compileTemplates(memory);
  const refs = lapRefParser(trackAliases);
  const strip = lapRefStripper(trackAliases);
  const lapText = (text: string, lang: keyof Localized) =>
    refs(text)
      .map(
        (r) =>
          `${r.track} ${r.time}` +
          (r.worldRecord ? (lang === 'en' ? ' (world record)' : ' (recorde mundial)') : ''),
      )
      .join(', ');
  const withLaps = (text: string, words: Localized): Localized => {
    const join = (lang: keyof Localized) =>
      [lapText(text, lang), words[lang]].filter((part) => part !== '').join(' · ');
    return { 'pt-br': join('pt-br'), en: join('en') };
  };

  const fromTemplate = (text: string, depth: number): Localized | undefined => {
    for (const t of templates) {
      const match = t.pattern.exec(text);
      if (!match) continue;
      const values: Record<keyof Localized, Record<string, string>> = { 'pt-br': {}, en: {} };
      let ok = true;
      t.names.forEach((name, i) => {
        const value = (match[i + 1] ?? '').trim();
        if (!name.startsWith('text')) {
          // Names are copied as written; a number or code with Chinese in it is not a match.
          if (!/^(name|tuner)/.test(name) && HAN.test(value)) ok = false;
          values['pt-br'][name] = values.en[name] = value;
          return;
        }
        const inner = depth < 3 ? translate(value, depth + 1) : undefined;
        if (inner === undefined) ok = false;
        else if (typeof inner === 'string') values['pt-br'][name] = values.en[name] = inner;
        else {
          values['pt-br'][name] = inner['pt-br'];
          values.en[name] = inner.en;
        }
      });
      if (ok)
        return {
          'pt-br': fill(t.value['pt-br'], values['pt-br']),
          en: fill(t.value.en, values.en),
        };
    }
    return undefined;
  };

  function translate(text: string, depth = 0): MirrorCell | undefined {
    if (!text || !HAN.test(text)) return text;
    const known = memory[text];
    if (known) return refs(text).length ? withLaps(text, known) : known;
    const templated = fromTemplate(text, depth);
    if (templated) return templated;
    const rest = strip(text).replace(/\s+/g, ' ').trim();
    // The same words with other lap times ("白川1:00.6 X" when the memory has "白川1:01.0 X" or "X").
    const sameWords = memory[rest] ?? (rest !== text ? fromTemplate(rest, depth) : undefined);
    if (sameWords) return withLaps(text, sameWords);
    if (HAN.test(rest)) return undefined;
    return withLaps(text, { 'pt-br': rest, en: rest });
  }

  return (text: string): MirrorCell | undefined => translate(text);
}

export interface MirrorContext {
  /** Source text → translation (the translation memory, with templates). */
  translations: Readonly<Record<string, Localized>>;
  trackAliases: Readonly<Record<string, string>>;
  /** Column titles and tab names (any language) → their name on the site. */
  labels: Readonly<Record<string, Localized>>;
  /** Tuners who asked to leave (gamertag → reason), and gamertag variants → canonical names. */
  optOut: Readonly<Record<string, string>>;
  tunerAliases: Readonly<Record<string, string>>;
  /** The car id of a car reference, when the site knows the car. */
  resolveCar: (car: CarRef) => string | undefined;
  /** The id of a tuner page, when the site has one for this gamertag. */
  tunerId: (name: string) => string | undefined;
  /** Lists a text still without translation (data/review/untranslated-texts.json). */
  untranslated: (sourceId: string, text: string) => void;
}

/** Chinese, Japanese or Korean script: such a name has no Latin slug and is matched as written. */
const CJK = /[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}\p{Script=Hangul}]/u;
const folded = (text: string) => text.normalize('NFKC').toLowerCase();

/**
 * Does the text name one of the tuners who opted out? Latin names match as whole words in any
 * spelling the alias list knows ("MSR Sola", "MSR_Sola"); names in Chinese or Japanese match
 * where they appear. An opt-out key that is itself a variant pulls in its canonical name and the
 * other variants too.
 */
export function optOutMatcher(
  optOut: Readonly<Record<string, string>>,
  aliases: Readonly<Record<string, string>>,
) {
  const canonicalOf = (name: string): string => {
    if (aliases[name]) return aliases[name];
    const slug = slugify(name);
    if (slug) {
      for (const [variant, canonical] of Object.entries(aliases))
        if (slugify(variant) === slug) return canonical;
    }
    return name;
  };
  const gone = new Set(Object.keys(optOut).map((name) => folded(canonicalOf(name))));
  const all = new Set<string>(Object.keys(optOut));
  for (const name of [...all]) all.add(canonicalOf(name));
  for (const [variant, canonical] of Object.entries(aliases))
    if (gone.has(folded(canonical))) all.add(variant);

  const slugs = new Set<string>();
  const written = new Set<string>();
  for (const name of all) {
    const slug = slugify(name);
    if (CJK.test(name) || !slug) {
      const raw = folded(name).trim();
      if (raw) written.add(raw);
    }
    if (slug) slugs.add(slug);
  }
  return (text: string): boolean => {
    if (!text || (!slugs.size && !written.size)) return false;
    if (slugs.size) {
      // "aTTaX Johnson's tune list" names aTTaX Johnson too.
      const padded = `-${slugify(text)}-${slugify(text.replace(/['’]s\b/gi, ''))}-`;
      for (const slug of slugs) if (padded.includes(`-${slug}-`)) return true;
    }
    if (written.size && CJK.test(text)) {
      const raw = folded(text);
      for (const name of written) if (raw.includes(name)) return true;
    }
    return false;
  };
}

/** A source written in English: every cell as written. */
const asWritten = (text: string): MirrorCell => text;

/** Builds the mirror of every source that hands over its tables. Pass only publishable sources. */
export function buildMirrors(results: readonly SourceResult[], ctx: MirrorContext): Mirror[] {
  const translate = mirrorTranslator(ctx.translations, ctx.trackAliases);
  const mirrors: Mirror[] = [];

  for (const { source, output } of results) {
    // The source's own exclusions count as opt-outs on its page.
    const excluded = Object.fromEntries(
      (source.excludedTuners ?? []).map((name) => [name, 'excluded']),
    );
    const mentionsOptOut = optOutMatcher({ ...ctx.optOut, ...excluded }, ctx.tunerAliases);
    // A table whose own author opted out has no page: their name is on every line of it.
    if (source.ownerTuner && mentionsOptOut(source.ownerTuner)) continue;
    if (mentionsOptOut(source.name)) continue;
    const tabs = (output.mirror?.tabs ?? [])
      .map((tab, index) =>
        mirrorTab(
          source,
          tab,
          index,
          ctx,
          output.mirror?.language === 'zh' ? translate : asWritten,
          mentionsOptOut,
        ),
      )
      .filter((tab) => tab.rows.length > 0);
    if (!tabs.length) continue;
    mirrors.push({
      sourceId: source.id,
      name: source.name,
      ...(source.ownerTuner ? { author: source.ownerTuner } : {}),
      url: source.url,
      tabs,
    });
  }
  return mirrors.sort((a, b) => a.sourceId.localeCompare(b.sourceId));
}

/**
 * Takes the tunes of opted-out tuners out of a row that keeps other content. In each tuner
 * column, the lines naming an opted-out tuner go; in the tune's columns (share code, what it is
 * made for) the same lines go when the cell has as many lines, and the whole cell otherwise.
 * Returns undefined when the tab names its tune columns and none of them has anything left.
 */
function withoutOptedOutTunes(
  cells: readonly string[],
  tab: RawMirrorTab,
  mentionsOptOut: (text: string) => boolean,
): readonly string[] | undefined {
  const tunerColumns = tab.tunerColumns ?? [];
  const tuneColumns = new Set([...tunerColumns, ...(tab.tuneColumns ?? [])]);
  let out = cells;
  let removed = false;
  for (const c of tunerColumns) {
    const lines = (out[c] ?? '').split('\n');
    const drop = new Set(lines.flatMap((line, i) => (mentionsOptOut(line) ? [i] : [])));
    if (!drop.size) continue;
    removed = true;
    out = out.map((text, k) => {
      if (!tuneColumns.has(k)) return text;
      const own = text.split('\n');
      if (own.length !== lines.length) return '';
      return own.filter((_, i) => !drop.has(i)).join('\n');
    });
  }
  if (removed && tab.tuneColumns?.length && [...tuneColumns].every((c) => !out[c]?.trim()))
    return undefined;
  return out;
}

function mirrorTab(
  source: SourceDef,
  tab: RawMirrorTab,
  index: number,
  ctx: MirrorContext,
  translate: (text: string) => MirrorCell | undefined,
  mentionsOptOut: (text: string) => boolean,
): MirrorTab {
  let untranslated = 0;
  const show = (text: string): MirrorCell => {
    if (mentionsOptOut(text)) return '';
    const done = translate(text);
    if (done !== undefined) return done;
    untranslated++;
    ctx.untranslated(source.id, text);
    return '';
  };
  const label = (text: string): MirrorCell =>
    mentionsOptOut(text) ? '' : (ctx.labels[text] ?? show(text));
  const tunerColumns = new Set(tab.tunerColumns ?? []);
  // A person's rows (a team member's accounts) go together when one of them opted out.
  const goneGroups = new Set(
    tab.rows.flatMap((r) => (r.group && r.cells.some(mentionsOptOut) ? [r.group] : [])),
  );

  const rows: MirrorRow[] = [];
  // Merged block text (an event, a tier) of a dropped first row, waiting for the next row.
  let carried = new Map<number, string>();
  for (const raw of tab.rows) {
    if (raw.group && goneGroups.has(raw.group)) continue;
    let cells: readonly string[] = raw.cells;
    if (carried.size) {
      cells = cells.map((text, c) => (text === '' ? (carried.get(c) ?? '') : text));
      carried = new Map();
    }
    const drop = (): void => {
      for (const c of tab.blockColumns ?? []) if (cells[c]) carried.set(c, cells[c]!);
    };
    if (tab.rowPerTune) {
      if ([...tunerColumns].some((c) => mentionsOptOut(cells[c] ?? ''))) {
        drop();
        continue;
      }
    } else {
      const kept = withoutOptedOutTunes(cells, tab, mentionsOptOut);
      if (!kept) {
        drop();
        continue;
      }
      cells = kept;
    }
    const tunerIds: Record<string, string> = {};
    for (const c of tunerColumns) {
      const text = cells[c] ?? '';
      if (!text || mentionsOptOut(text)) continue;
      const id = ctx.tunerId(text);
      if (id) tunerIds[String(c)] = id;
    }
    const carId = raw.car && !raw.heading ? ctx.resolveCar(raw.car) : undefined;
    rows.push({
      ...(raw.row ? { row: raw.row } : {}),
      cells: cells.map(show),
      ...(raw.heading ? { heading: true as const } : {}),
      ...(raw.carClass ? { carClass: raw.carClass } : {}),
      ...(carId ? { carId } : {}),
      ...(Object.keys(tunerIds).length ? { tunerIds } : {}),
    });
  }

  // A tab named after a tuner who opted out keeps its place under a neutral name.
  const hidden = mentionsOptOut(tab.name) || mentionsOptOut(tab.id);
  const name = hidden ? '' : label(tab.name);
  const fallback = { 'pt-br': `Aba ${index + 1}`, en: `Tab ${index + 1}` };
  return {
    id: hidden ? `tab-${index + 1}` : tab.id,
    name: hidden ? '' : tab.name,
    title:
      typeof name === 'string'
        ? name
          ? { 'pt-br': name, en: name }
          : hidden
            ? fallback
            : { 'pt-br': tab.id, en: tab.id }
        : name,
    ...(tab.url ? { url: tab.url } : {}),
    kind: tab.kind ?? 'table',
    columns: tab.columns.map(label),
    ...(tab.carColumn !== undefined ? { carColumn: tab.carColumn } : {}),
    ...(tab.stale ? { stale: true as const } : {}),
    rows,
    untranslated,
  };
}
