import { cleanText } from '../lib/text';
import { cell, withoutEnglishGloss, type Table } from '../lib/table';
import type { CarRef, EventPickKind, RawEventPick, RawMirrorRow } from './types';

/** Chinese car makes as Noa Miyako's weekly tab writes them (the class tabs use English). */
export const ZH_MAKES: Readonly<Record<string, string>> = {
  阿尔法罗密欧: 'Alfa Romeo',
  阿斯顿马丁: 'Aston Martin',
  阿斯顿·马丁: 'Aston Martin',
  奥迪: 'Audi',
  宝马: 'BMW',
  保时捷: 'Porsche',
  奔驰: 'Mercedes-Benz',
  本田: 'Honda',
  宾利: 'Bentley',
  标致: 'Peugeot',
  别克: 'Buick',
  布加迪: 'Bugatti',
  大众: 'Volkswagen',
  道奇: 'Dodge',
  法拉利: 'Ferrari',
  菲亚特: 'Fiat',
  丰田: 'Toyota',
  福特: 'Ford',
  悍马: 'Hummer',
  吉普: 'Jeep',
  捷豹: 'Jaguar',
  凯迪拉克: 'Cadillac',
  科尼赛格: 'Koenigsegg',
  柯尼塞格: 'Koenigsegg',
  克莱斯勒: 'Chrysler',
  兰博基尼: 'Lamborghini',
  劳斯莱斯: 'Rolls-Royce',
  雷克萨斯: 'Lexus',
  雷诺: 'Renault',
  莲花: 'Lotus',
  路特斯: 'Lotus',
  林肯: 'Lincoln',
  铃木: 'Suzuki',
  路虎: 'Land Rover',
  马自达: 'Mazda',
  玛莎拉蒂: 'Maserati',
  迈凯伦: 'McLaren',
  梅赛德斯: 'Mercedes-Benz',
  三菱: 'Mitsubishi',
  帕加尼: 'Pagani',
  庞蒂亚克: 'Pontiac',
  普利茅斯: 'Plymouth',
  日产: 'Nissan',
  斯巴鲁: 'Subaru',
  斯柯达: 'Skoda',
  沃尔沃: 'Volvo',
  现代: 'Hyundai',
  雪佛兰: 'Chevrolet',
  雪铁龙: 'Citroen',
  讴歌: 'Acura',
  英菲尼迪: 'Infiniti',
  大发: 'Daihatsu',
  五十铃: 'Isuzu',
  特斯拉: 'Tesla',
  起亚: 'Kia',
};

const SEASONS: Readonly<Record<string, RawEventPick['season']>> = {
  夏季: 'summer',
  秋季: 'autumn',
  冬季: 'winter',
  春季: 'spring',
};

/** Event types in column A (continuation rows of the same event leave it empty). */
const KINDS: Readonly<Record<string, EventPickKind>> = {
  季节锦标赛: 'championship',
  终极考验: 'trial',
  每周挑战: 'weekly-challenge',
  计时赛: 'time-attack',
  测速照相: 'speed-trap',
  测速区间: 'speed-zone',
  漂移区域: 'drift-zone',
  危险标志: 'danger-sign',
  直线车友赛: 'drag',
  拓荒者: 'trailblazer',
};

const COL = { type: 0, name: 2, car: 4, notes: 8 } as const;

/**
 * "2005 斯巴鲁 IMPREZA WRX STI", "丰田 Sera 1991", "拥有并驾驶 2554 AMG … Warthog CST" (own and
 * drive …) → a car reference with the make in English.
 */
export function parseZhCar(text: string): CarRef | undefined {
  let t = text.replace(/^(拥有并驾驶|驾驶)\s*/u, '').split(/\s在\s/u)[0]!;
  const year = /\b(\d{4})\b/.exec(t)?.[1];
  if (!year) return undefined;
  let make: string | undefined;
  for (const [zh, en] of Object.entries(ZH_MAKES)) {
    if (t.includes(zh)) {
      make = en;
      t = t.replace(zh, ` ${en} `);
    }
  }
  const rest = cleanText(t.replace(/\p{Script=Han}+/gu, ' ').replace(year, ' '));
  if (!rest) return undefined;
  return { text: `${year} ${rest}`, year: Number(year), make };
}

/**
 * Noa Miyako's weekly tab (季节赛 每周更新): blocks of one playlist week each ("系列赛7 城市生活
 * 秋季", series 7 autumn), one row per event: type, name, car, then "调校师: <tuner> 调校代码:
 * <code>" (tuner and share code). Only rows that recommend a car are kept.
 */
export function parseNoaSeasonTab(rows: Table, tab: string): RawEventPick[] {
  const out: RawEventPick[] = [];
  let week: { series: number; season: RawEventPick['season'] } | undefined;
  let kind: EventPickKind | undefined;
  let eventName = '';
  rows.forEach((row, r) => {
    const header = row
      .map((c) => /系列赛\s*(\d+)[^夏秋冬春]*(夏季|秋季|冬季|春季)/u.exec(c ?? ''))
      .find(Boolean);
    if (header) {
      week = { series: Number(header[1]), season: SEASONS[header[2]!]! };
      kind = undefined;
      return;
    }
    const type = cell(row, COL.type);
    if (type) {
      kind = KINDS[type];
      eventName = cell(row, COL.name);
    }
    if (!week || !kind) return;
    const notes = cell(row, COL.notes);
    const tune = /调校师\s*[:：]\s*(.+?)\s+调校代码\s*[:：]\s*(\d[\d\s]{8,})/u.exec(notes);
    const car = parseZhCar(cell(row, COL.car));
    if (!car || !tune) return;
    out.push({
      tab,
      row: r + 1,
      ...week,
      kind,
      eventName,
      car,
      tuner: cleanText(tune[1]!),
      shareCode: tune[2]!.replace(/\s/g, ''),
    });
  });
  return out;
}

// --- Mirror page (ADR-0037) -------------------------------------------------------------------

/**
 * Names the mirror writes in English: ZH_MAKES plus makes and name parts the weekly tab also
 * uses. The extra ones are not in ZH_MAKES yet because that would change the event picks (e.g.
 * "1992 · 155 Q4" would become "1992 Alfa Romeo 155 Q4"); moving them is a separate change.
 */
const MIRROR_MAKES: Readonly<Record<string, string>> = {
  ...ZH_MAKES,
  '梅赛德斯-AMG': 'Mercedes-AMG',
  '梅赛德斯-奔驰': 'Mercedes-Benz',
  '阿尔法·罗密欧': 'Alfa Romeo',
  达特桑: 'Datsun',
  赛麟: 'Saleen',
  里维安: 'Rivian',
  欧宝: 'Opel',
  北极星: 'Polaris',
  蓝旗亚: 'Lancia',
  名爵: 'MG',
  五菱: 'Wuling',
  漂移方程式: 'Formula Drift',
};
const escapeRegExp = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const MAKE_ALTERNATIVES = Object.keys(MIRROR_MAKES)
  .sort((a, b) => b.length - a.length)
  .map(escapeRegExp)
  .join('|');
/** A Chinese make standing on its own: after a space, a year or "#(" and before a space or Latin. */
const ZH_MAKE_TOKEN = new RegExp(
  `(?<=^|[\\s(（#/0-9])(?:${MAKE_ALTERNATIVES})(?=$|[\\s)）/\\-A-Za-z0-9#'"])`,
  'gu',
);
/** "Datsun(达特桑) 510": a Chinese make in brackets right after the English name. */
const ZH_MAKE_GLOSS = new RegExp(`(?<=[A-Za-z])\\s*[(（](?:${MAKE_ALTERNATIVES})[)）]`, 'gu');

/**
 * "2018 保时捷 Cayenne Turbo" → "2018 Porsche Cayenne Turbo": writes the Chinese makes of car
 * names in English, in any cell of the weekly tab (requirements, rewards, sentences such as
 * "拥有并驾驶 2024 日产 Z Nismo"). Only a make standing on its own is replaced, so event names
 * that pun on a make ("音速奔驰", "#斯巴鲁游乐") stay as written. "福特 Ford Focus RS" keeps one
 * "Ford", and "Datsun(达特桑) 510" becomes "Datsun 510".
 */
export function englishMakes(text: string): string {
  if (!/\p{Script=Han}/u.test(text)) return text;
  const source = text.replace(ZH_MAKE_GLOSS, '');
  const replaced = source.replace(ZH_MAKE_TOKEN, (zh: string, offset: number) => {
    const en = MIRROR_MAKES[zh]!;
    const after = source.slice(offset + zh.length);
    // The English make is already written next to the Chinese one.
    if (after.trimStart().toLowerCase().startsWith(en.toLowerCase())) return '';
    const before = /[0-9]$/.test(source.slice(0, offset)) ? ' ' : '';
    return `${before}${en}${/^[A-Za-z0-9#]/.test(after) ? ' ' : ''}`;
  });
  return cleanText(replaced);
}

/** Column titles of the weekly tab: its header row starts with this one. */
const SEASON_HEADER = '活动类型';
/** Title of the team list ("本调校表编辑与维护人员信息"), beside each week and in the intro. */
export const NOA_TEAM_TITLE = /维护人员/u;
const WEEK_TITLE = /系列赛\s*\d+/u;
/** "系列赛进度奖励" / "季节进度奖励": the cars a week's progress unlocks, at "60分", "120分"… */
const PROGRESS_REWARD = /进度奖励$/u;
const POINTS = /^\d[\d,]*\s*分$/u;

/**
 * The weekly tab as the mirror page shows it (ADR-0037): one table whose columns are the titles
 * of the header row (活动类型 … 任务奖励). Every week starts with a heading row (title and
 * dates); its progress rewards become rows with the points under 分数 and the car under 任务奖励;
 * repeated header rows and the team list on the right are left out. Other cells go to the column
 * whose title is above them (or to its left), joined with a space when two meet. Chinese makes
 * are written in English; a row whose requirement names a car the season parser reads
 * (`parseZhCar`) carries that car.
 */
export function mirrorNoaSeason(rows: Table): {
  columns: string[];
  carColumn?: number;
  rows: RawMirrorRow[];
} {
  const isTitle = (text: string, title: string) => withoutEnglishGloss(text) === title;
  const headerIndex = rows.findIndex((row) =>
    row.some((_, c) => isTitle(cell(row, c), SEASON_HEADER)),
  );
  if (headerIndex < 0) throw new Error(`header row (${SEASON_HEADER} …) not found`);
  const header = rows[headerIndex]!;
  const titled = header.flatMap((_, c) => (cell(header, c) ? [c] : []));
  const columns = titled.map((c) => cell(header, c));
  // Columns after the last title (the reward) hold the team list.
  const end = titled[titled.length - 1]! + 1;
  const columnOf = (c: number) => {
    let i = 0;
    while (i + 1 < titled.length && titled[i + 1]! <= c) i++;
    return i;
  };
  const columnTitled = (title: string) => columns.findIndex((t) => isTitle(t, title));
  const pointsColumn = columnTitled('分数');
  const rewardColumn = columnTitled('任务奖励');
  const carColumn = columnTitled('车辆/条件/要求');

  const out: RawMirrorRow[] = [];
  let limit = end;
  rows.forEach((row, r) => {
    // Older weeks put the team list closer (from its title's column on), above the header row.
    const teamAt = row.findIndex((text) => NOA_TEAM_TITLE.test(text ?? ''));
    if (teamAt >= 0) limit = Math.min(end, teamAt);
    const cells = row
      .slice(0, limit)
      .flatMap((_, c) => (cell(row, c) ? [{ c, text: englishMakes(cell(row, c)) }] : []));
    if (cells.some(({ text }) => isTitle(text, SEASON_HEADER))) {
      limit = end;
      return;
    }
    if (!cells.length) return;
    const at = r + 1;
    if (cells.some(({ text }) => WEEK_TITLE.test(text))) {
      out.push({ row: at, cells: cells.map(({ text }) => text), heading: true });
      return;
    }
    const blank = () => columns.map(() => '');
    if (PROGRESS_REWARD.test(cells[0]!.text) && pointsColumn >= 0 && rewardColumn >= 0) {
      // "系列赛进度奖励 | 60分 | <car> | 120分 | <car>" → one row per points → car pair.
      const pairs: string[][] = [];
      for (const { text } of cells.slice(1)) {
        const points = POINTS.test(text);
        if (points || !pairs.length) pairs.push(blank());
        const pair = pairs[pairs.length - 1]!;
        const target = points ? pointsColumn : rewardColumn;
        pair[target] = cleanText(`${pair[target]} ${text}`);
      }
      if (!pairs.length) pairs.push(blank());
      pairs[0]![0] = cells[0]!.text;
      for (const pair of pairs) out.push({ row: at, cells: pair });
      return;
    }
    const placed = blank();
    for (const { c, text } of cells) {
      const i = columnOf(c);
      placed[i] = cleanText(`${placed[i]} ${text}`);
    }
    // The car the season parser reads in the requirement ("拥有并驾驶 2024 日产 Z Nismo").
    const car = carColumn >= 0 ? parseZhCar(cell(row, titled[carColumn]!)) : undefined;
    out.push({ row: at, cells: placed, ...(car ? { car } : {}) });
  });
  return { columns, ...(carColumn >= 0 ? { carColumn } : {}), rows: out };
}
