import { inflateSync } from 'node:zlib';
import { mirrorTable, qqTabUrl } from '../lib/mirror';
import { Message } from '../lib/protobuf';
import { decodeCells } from '../lib/qq-sheet';
import { cell, findHeader, withoutEnglishGloss, type Table } from '../lib/table';
import { cleanText } from '../lib/text';
import type { QqBundle } from '../fetchers/qq-docs';
import type { CarClass, Surface } from '../schema/enums';
import type { SourceDef } from '../schema/source';
import { parseClass } from '../normalize/fields';
import { mirrorNoaSeason, NOA_TEAM_TITLE, parseNoaSeasonTab } from './noa-season';
import {
  emptyOutput,
  requireTab,
  type Adapter,
  type RawMetaUpdate,
  type RawMirrorRow,
  type RawMirrorTab,
} from './types';

/**
 * Column labels of every class × surface tab (Chinese). Since 2026-12-07 some titles carry an
 * English translation ("制造商 Manufacturer"), so the headers are matched with `englishGloss`.
 */
const COLUMNS = [
  '竞争力',
  '制造商',
  '车辆型号',
  '驱动',
  '难度',
  '轮胎',
  '定位',
  '调校师',
  '备注',
] as const;

const SURFACES: Record<string, Surface> = { 公路: 'road', 泥地: 'dirt', 越野: 'cross-country' };

/**
 * "Toyota 丰田" → "Toyota" (the make is written in English, then in Chinese). The whole Chinese
 * name goes, with the dash or dot inside it: "Mercedes-Benz 梅赛德斯-奔驰" → "Mercedes-Benz",
 * "Mercedes-AMG 梅赛德斯-AMG" → "Mercedes-AMG". A make written Chinese first loses only the Chinese.
 */
export const makeOf = (text: string): string => {
  const english = /^[^\p{Script=Han}]*/u.exec(text)?.[0] ?? '';
  return cleanText(/[A-Za-z]/.test(english) ? english : text.replace(/\p{Script=Han}+/gu, ' '));
};

/** "S1 800泥地" → { class: S1, surface: dirt }. Other tabs (intro, weekly, changelog) → undefined. */
export function parseMetaTabName(
  name: string,
): { carClass: CarClass; surface: Surface } | undefined {
  const m = /^(S1|S2|[DCBARX])\s*\d{3}\s*(公路|泥地|越野)$/.exec(name.trim());
  const carClass = m ? parseClass(m[1]) : undefined;
  return m && carClass ? { carClass, surface: SURFACES[m[2]!]! } : undefined;
}

/** News tabs: a dated log of updated tunes and a list of new cars' tunes. */
const UPDATE_TABS: Readonly<Record<string, RawMetaUpdate['kind']>> = {
  老车调校更新: 'update',
  新车调校速递: 'new-car',
};
const UPDATE_COLUMNS = ['制造商', '车辆型号', '等级', '赛事', '竞争力', '调校师'] as const;
/** 赛事 ("event") column of the news tabs. */
const EVENT_SURFACES: Readonly<Record<string, Surface>> = {
  公路街头: 'road',
  公路: 'road',
  街头: 'road',
  泥地: 'dirt',
  越野: 'cross-country',
};

/** "26.11.8" → "2026-11-08" */
export function parseShortDate(text: string): string | undefined {
  const m = /^(\d{2})\.(\d{1,2})\.(\d{1,2})$/.exec(text.trim());
  return m ? `20${m[1]}-${m[2]!.padStart(2, '0')}-${m[3]!.padStart(2, '0')}` : undefined;
}

function parseUpdateTab(
  sheet: QqBundle['sheets'][number],
  kind: RawMetaUpdate['kind'],
  sourceId: string,
  tabId: string,
): RawMetaUpdate[] {
  const grid = decodeCells(sheet.relatedSheet);
  const { index, col } = findHeader(
    grid.rows,
    UPDATE_COLUMNS,
    { sourceId, tab: `${tabId}/${sheet.name}` },
    { englishGloss: true },
  );
  const dateCol = grid.rows[index]!.findIndex((label) => withoutEnglishGloss(label) === '日期');
  const tunerCols = [col['调校师'], col['调校师'] + 1];
  const out: RawMetaUpdate[] = [];
  let current: RawMetaUpdate | undefined;
  for (let r = index + 1; r < grid.rows.length; r++) {
    const row = grid.rows[r];
    const tuners = tunerCols.map((c) => cell(row, c)).filter(Boolean);
    const model = cell(row, col['车辆型号']);
    const tier = cell(row, col['竞争力']);
    if (!model || !tier) {
      if (current) current.tuners.push(...tuners);
      continue;
    }
    const carClass = parseClass(cell(row, col['等级']));
    const surface = EVENT_SURFACES[cell(row, col['赛事'])];
    if (!carClass || !surface) {
      current = undefined;
      continue;
    }
    const make = makeOf(cell(row, col['制造商']));
    current = {
      tab: kind === 'update' ? 'updates' : 'new-cars',
      row: r + 1,
      kind,
      carClass,
      surface,
      car: { text: model, make: make || undefined },
      tier,
      tuners,
      date: dateCol >= 0 ? parseShortDate(cell(row, dateCol)) : undefined,
    };
    out.push(current);
  }
  return out;
}

// --- Mirror page (ADR-0037) -------------------------------------------------------------------

/** The intro tab: a layout (title, paragraphs, team grid, quick-jump buttons), not a grid. */
const INTRO_TAB = '引言';
/** Platforms of the intro's team grid: each is followed by a name and maybe a "主页链接". */
const PLATFORMS = new Set(['XBOX ID', '哔哩哔哩', '小黑盒']);
/** "Profile link": a cell whose link leads to the member's page. */
const PROFILE_LINK = '主页链接';
/** Label of the quick-jump grid ("快速跳转入口点击对应颜色"); its buttons link to other tabs. */
const QUICK_JUMP = /快速跳转/u;
const CLASS_LABEL = /^(S1|S2|[DCBARX])\s*\d{3}$/;
const WEB = /^https?:\/\//;

/**
 * Link targets of the cells of a QQ sheet, by "row:column" (0-based). In the rich-text pool
 * (related_sheet body 19 → 5 → repeated 2, see lib/qq-sheet.ts) a run may carry a link at
 * 7 → 11 → 1: a web address (the intro's "主页链接" profile links) or the id of another tab (the
 * quick-jump buttons). Reverse engineered on 2026-12-14; entries it cannot read are skipped.
 */
export function decodeCellLinks(relatedSheet: readonly string[]): Map<string, string> {
  const links = new Map<string, string>();
  const targetOf = (entry: Message): string | undefined => {
    try {
      return entry
        .messages(3)
        .map((run) => run.message(7)?.message(11)?.string(1))
        .find((target) => !!target);
    } catch {
      return undefined;
    }
  };
  for (const blob of relatedSheet) {
    const root = new Message(inflateSync(Buffer.from(blob, 'base64'))).message(1);
    for (const mutation of root?.messages(5) ?? []) {
      if (mutation.int(1) !== 18) continue;
      const body = mutation.message(19);
      if (!body) continue;
      const targets = (body.message(5)?.messages(2) ?? []).map(targetOf);
      for (const entry of body.messages(6)) {
        const value = entry.message(3);
        if (value?.int(1) !== 6) continue;
        const target = targets[value.message(2)?.int(1) ?? 0];
        if (target) links.set(`${entry.int(1)}:${entry.int(2)}`, target);
      }
    }
  }
  return links;
}

/**
 * The intro tab (引言) as text rows, in reading order: the title (a heading), the paragraphs on
 * the left, the team (a heading, then one row per member and platform: platform, name and, when
 * the original links it, the profile address), then the closing text (how to reach the team).
 * The quick-jump buttons (links to other tabs) and their labels are left out: the mirror page
 * has its own tab links. A cell with a web link gets the address as an extra last cell.
 */
export function mirrorNoaIntro(
  rows: Table,
  linkAt: (row: number, col: number) => string | undefined,
): RawMirrorRow[] {
  const web = (r: number, c: number) => {
    const target = linkAt(r, c);
    return target && WEB.test(target) ? target : undefined;
  };
  let teamCol = Infinity;
  let teamTitle: RawMirrorRow | undefined;
  rows.forEach((row, r) =>
    row.forEach((_, c) => {
      const text = cell(row, c);
      if (NOA_TEAM_TITLE.test(text) && !teamTitle) {
        teamTitle = { row: r + 1, cells: [text], heading: true };
        teamCol = Math.min(teamCol, c);
      }
      if (PLATFORMS.has(text)) teamCol = Math.min(teamCol, c);
    }),
  );

  // Team grid: "platform | name | 主页链接" blocks, two members side by side.
  interface Entry {
    r: number;
    c: number;
    platform: string;
    name: string;
    url?: string;
  }
  const entries: Entry[] = [];
  rows.forEach((row, r) => {
    for (let c = teamCol; c < row.length; c++) {
      const platform = cell(row, c);
      if (!PLATFORMS.has(platform)) continue;
      let name = '';
      let url: string | undefined;
      for (let j = c + 1; j < row.length && !PLATFORMS.has(cell(row, j)); j++) {
        const text = cell(row, j);
        if (text === PROFILE_LINK) url ??= web(r, j);
        else if (text && !name) {
          name = text;
          url ??= web(r, j);
        }
      }
      if (name) entries.push({ r, c, platform, name, ...(url ? { url } : {}) });
    }
  });
  // A member is a run of entries in one column of the grid; "XBOX ID" (or a platform the
  // member already has) starts the next one. Members come in reading order.
  const members: Entry[][] = [];
  const open = new Map<number, Entry[]>();
  for (const entry of entries) {
    let member = open.get(entry.c);
    if (
      !member ||
      entry.platform === 'XBOX ID' ||
      member.some((e) => e.platform === entry.platform)
    ) {
      member = [];
      members.push(member);
      open.set(entry.c, member);
    }
    member.push(entry);
  }
  // Each member's rows form a group: if one of their names opted out, every account goes.
  const team: RawMirrorRow[] = members.flatMap((member, m) =>
    member.map((e) => ({
      row: e.r + 1,
      cells: [e.platform, e.name, ...(e.url ? [e.url] : [])],
      group: `member-${m + 1}`,
    })),
  );

  // Text on the left of the team grid, row by row.
  const text: RawMirrorRow[] = [];
  rows.forEach((row, r) => {
    const cells: string[] = [];
    let url: string | undefined;
    for (let c = 0; c < Math.min(row.length, teamCol); c++) {
      const value = cell(row, c);
      if (!value) continue;
      if (linkAt(r, c) && !web(r, c)) continue; // a quick-jump button
      if (QUICK_JUMP.test(value) || SURFACES[value] || CLASS_LABEL.test(value)) continue;
      cells.push(value);
      url ??= web(r, c);
    }
    if (cells.length) text.push({ row: r + 1, cells: url ? [...cells, url] : cells });
  });
  const lastTeamRow = Math.max(-1, ...entries.map((e) => e.r + 1));
  const before = text.filter((t) => t.row! <= lastTeamRow);
  const after = text.filter((t) => t.row! > lastTeamRow);
  const [title] = before;
  if (title && title.cells.length === 1) title.heading = true;
  return [...before, ...(team.length && teamTitle ? [teamTitle] : []), ...team, ...after];
}

/**
 * A class × surface tab or a news tab: the header row and every row after it, in order (the
 * cars marked 未知 and the continuation rows with more tuners included). The make cell keeps only
 * its English part; both tuner columns (调校师 and the untitled one after it) are tuner columns;
 * each car row carries the same car reference the meta parser builds. `titleRows` keeps the rows
 * above the header as headings (the news tabs' series and dates).
 */
function mirrorTuneTab(
  base: { id: string; name: string; url: string },
  rows: Table,
  header: { index: number; col: Record<'制造商' | '车辆型号' | '竞争力' | '调校师', number> },
  titleRows: boolean,
): RawMirrorTab {
  const { index, col } = header;
  const titleOf = (c: number) => cell(rows[index], c);
  const tab = mirrorTable({
    ...base,
    rows,
    headerIndex: index,
    tunerColumns: [titleOf(col['调校师'])],
    carColumn: titleOf(col['车辆型号']),
    mapCell: (text, c) => (c === col['制造商'] ? makeOf(text) || text : text),
    rowInfo: (row) => {
      const model = cell(row, col['车辆型号']);
      if (!model || !cell(row, col['竞争力'])) return undefined;
      return { car: { text: model, make: makeOf(cell(row, col['制造商'])) || undefined } };
    },
  });
  // The second tuner column has no title: it follows the first one when any row uses it.
  const second = col['调校师'] + 1;
  const [first] = tab.tunerColumns ?? [];
  if (
    first !== undefined &&
    !titleOf(second) &&
    rows.slice(index + 1).some((row) => cell(row, second) !== '')
  ) {
    tab.tunerColumns!.push(first + 1);
  }
  if (titleRows) {
    const headings = rows.slice(0, index).flatMap((row, r) => {
      const cells = row.map((_, c) => cell(row, c)).filter((t) => t !== '');
      return cells.length ? [{ row: r + 1, cells, heading: true }] : [];
    });
    tab.rows.unshift(...headings);
  }
  return tab;
}

/** One tab of the workbook, mirrored; undefined when its layout is not one the adapter knows. */
function mirrorSheet(
  sheet: QqBundle['sheets'][number],
  source: Pick<SourceDef, 'id' | 'url'>,
  warn: (message: string) => void,
): RawMirrorTab | undefined {
  const base = { id: sheet.id, name: sheet.name, url: qqTabUrl(source, sheet.id) };
  const context = { sourceId: source.id, tab: `mirror/${sheet.name}` };
  const rows = decodeCells(sheet.relatedSheet).rows;
  if (sheet.name.trim() === INTRO_TAB) {
    let links = new Map<string, string>();
    try {
      links = decodeCellLinks(sheet.relatedSheet);
    } catch (error) {
      warn(`mirror: links of tab "${sheet.name}" not read (${String(error)})`);
    }
    const textRows = mirrorNoaIntro(rows, (r, c) => links.get(`${r}:${c}`));
    return { ...base, kind: 'text', columns: [], rows: textRows };
  }
  if (sheet.name.startsWith('季节赛')) return { ...base, ...mirrorNoaSeason(rows) };
  if (UPDATE_TABS[sheet.name]) {
    const header = findHeader(rows, UPDATE_COLUMNS, context, { englishGloss: true });
    return mirrorTuneTab(base, rows, header, true);
  }
  if (parseMetaTabName(sheet.name)) {
    const header = findHeader(rows, COLUMNS, context, { englishGloss: true });
    return mirrorTuneTab(base, rows, header, false);
  }
  return undefined;
}

/**
 * The whole workbook as its mirror page shows it (ADR-0037): every tab, in the original's
 * order, with a link to it. A tab whose layout is not recognised is left out with a warning,
 * so the other outputs never depend on the mirror.
 */
export function mirrorNoaWorkbook(
  bundle: Pick<QqBundle, 'sheets'>,
  source: Pick<SourceDef, 'id' | 'url'>,
): { tabs: RawMirrorTab[]; warnings: string[] } {
  const tabs: RawMirrorTab[] = [];
  const warnings: string[] = [];
  for (const sheet of bundle.sheets) {
    try {
      const tab = mirrorSheet(sheet, source, (message) => warnings.push(message));
      if (tab) tabs.push(tab);
      else
        warnings.push(
          `mirror: tab "${sheet.name}" has a layout the adapter does not know; left out`,
        );
    } catch (error) {
      const reason = error instanceof Error ? error.message : String(error);
      warnings.push(`mirror: tab "${sheet.name}" left out (${reason})`);
    }
  }
  return { tabs, warnings };
}

/**
 * Noa Miyako's meta table (QQ Docs, ADR-0005). One tab per class × surface; each car takes one
 * row plus continuation rows listing more tuners. Columns: tier (竞争力), make (制造商), model
 * (车辆型号), drivetrain, difficulty, tyres, profile (定位), two tuner columns (调校师 + unnamed),
 * notes (备注, often a Shirakawa lap time) and how to obtain. No share codes: players search the
 * tuners' gamertags in game.
 */
export const noaMiyako: Adapter = {
  id: 'noa-miyako',
  parse(input) {
    const out = emptyOutput();
    const mirrorTabs: RawMirrorTab[] = [];
    for (const tab of input.source.tabs) {
      const bundle = requireTab(input, tab.id, 'json').data as QqBundle;
      if (!Array.isArray(bundle?.sheets)) throw new Error(`[${input.source.id}] not a QQ bundle`);
      let unreadable = 0;
      let unrated = 0;

      for (const sheet of bundle.sheets) {
        // The weekly playlist tab: a recommended car and tune per event (ADR-0020).
        if (sheet.name.startsWith('季节赛')) {
          out.eventPicks.push(
            ...parseNoaSeasonTab(decodeCells(sheet.relatedSheet).rows, `${tab.id}/weekly`),
          );
          continue;
        }
        const updateKind = UPDATE_TABS[sheet.name];
        if (updateKind) {
          out.metaUpdates.push(...parseUpdateTab(sheet, updateKind, input.source.id, tab.id));
          continue;
        }
        const meta = parseMetaTabName(sheet.name);
        if (!meta) continue;
        const grid = decodeCells(sheet.relatedSheet);
        const tabId = `${meta.carClass.toLowerCase()}-${meta.surface}`;
        const { index, col } = findHeader(
          grid.rows,
          COLUMNS,
          { sourceId: input.source.id, tab: `${tab.id}/${sheet.name}` },
          { englishGloss: true },
        );
        const tunerCols = [col['调校师'], col['调校师'] + 1];
        const unsupported = new Set(grid.unsupported.map((u) => `${u.row}:${u.col}`));
        let rank = 0;
        let current: (typeof out.meta)[number] | undefined;

        for (let r = index + 1; r < grid.rows.length; r++) {
          const row = grid.rows[r];
          const tier = cell(row, col['竞争力']);
          const tuners = tunerCols.map((c) => cell(row, c)).filter(Boolean);
          if (!tier) {
            // Continuation row: more tuners for the car above.
            if (current) current.tuners.push(...tuners);
            continue;
          }
          const make = makeOf(cell(row, col['制造商']));
          let model = cell(row, col['车辆型号']);
          if (!model && unsupported.has(`${r}:${col['车辆型号']}`)) {
            unreadable++;
            model = `${make} [rich cell]`;
          }
          rank++;
          current = {
            tab: tabId,
            row: r + 1,
            carClass: meta.carClass,
            surface: meta.surface,
            car: { text: model || make, make: make || undefined },
            tier,
            rank,
            drivetrain: cell(row, col['驱动']) || undefined,
            difficulty: cell(row, col['难度']) || undefined,
            tires: cell(row, col['轮胎']) || undefined,
            role: cell(row, col['定位']) || undefined,
            tuners,
            notes: cell(row, col['备注']) || undefined,
            raw: Object.fromEntries(COLUMNS.map((c) => [c, cell(row, col[c])])),
          };
          if (tier === '未知') unrated++;
          out.meta.push(current);
        }
      }
      if (unreadable)
        out.warnings.push(`${unreadable} car names in rich cells the API does not expose`);
      if (unrated) out.warnings.push(`${unrated} cars marked 未知 (not rated yet)`);

      const mirror = mirrorNoaWorkbook(bundle, input.source);
      mirrorTabs.push(...mirror.tabs);
      out.warnings.push(...mirror.warnings);
    }
    out.mirror = { language: 'zh', tabs: mirrorTabs };
    return out;
  },
};
