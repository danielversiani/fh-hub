import { googleTabUrl, mirrorTable } from '../lib/mirror';
import { cell } from '../lib/table';
import { parseClass } from '../normalize/fields';
import { styleOf } from './fhstats';
import { emptyOutput, requireTab, type Adapter, type CarRef, type RawMirrorTab } from './types';

const lines = (text: string) =>
  text
    .split(/\r?\n/)
    .map((x) => x.trim())
    .filter(Boolean);

/**
 * A cell as written, keeping its line breaks: a cell can hold several tunes, one per line, and
 * the lines of "MADE FOR", "CREATOR" and "Share Code" line up. Spaces inside a line collapse.
 */
const multiline = (text: string | undefined) =>
  (text ?? '')
    .split(/\r?\n/)
    .map((line) => line.replace(/\s+/g, ' ').trim())
    .join('\n')
    .trim();

/**
 * aTTaX Johnson's "Horizon 6" tab: per class, the cars he recommends with what the tune is
 * "MADE FOR" (Allround, Pure Handling, Acceleration-Speed, Dirt …), its creator and share code.
 * A cell can hold several tunes, one per line (made-for, creator and code line up).
 */
export const attaxJohnson: Adapter = {
  id: 'attax-johnson',
  parse(input) {
    const out = emptyOutput();
    const mirror: RawMirrorTab[] = [];
    for (const tab of input.source.tabs) {
      const { rows } = requireTab(input, tab.id, 'table');
      const head = rows.findIndex(
        (r) => cell(r, 0).toUpperCase() === 'CLASS' && /CAR/i.test(cell(r, 1)),
      );
      if (head < 0) throw new Error(`[${input.source.id}/${tab.id}] header "CLASS, CAR" not found`);
      /** Row index (0-based) → the car the row is about. */
      const cars = new Map<number, CarRef>();
      rows.slice(head + 1).forEach((row, offset) => {
        const carClass = parseClass(cell(row, 0).split(/[\s-]/)[0]);
        const name = cell(row, 1);
        if (!carClass || !name) return;
        // "Honda City E II '84" → year in front helps the car resolver.
        const yy = /\s'(\d{2})$/.exec(name);
        const text = yy
          ? `${Number(yy[1]) > 30 ? 19 : 20}${yy[1]} ${name.slice(0, yy.index)}`
          : name;
        cars.set(head + 1 + offset, { text });
        // "Allround Allround" (a word typed twice in the sheet) reads as "Allround".
        const made = lines(cell(row, 2)).map((p) => p.replace(/\b(\w+)(?:\s+\1\b)+/gi, '$1'));
        const creators = lines(cell(row, 3));
        const codes = lines(cell(row, 4));
        const rowNumber = head + offset + 2;
        const seen = new Set<string>();
        made.forEach((purpose, i) => {
          const surface = /^dirt/i.test(purpose) ? 'dirt' : 'road';
          const creator = creators[i] ?? creators[0] ?? '';
          if (!seen.has(surface)) {
            seen.add(surface);
            out.lists.push({
              tab: tab.id,
              row: rowNumber,
              car: { text },
              carClass,
              surface,
              level: 'pick',
              label: purpose,
              style:
                /speed|acceleration/i.test(purpose) && !/allround|handling/i.test(purpose)
                  ? 'power'
                  : styleOf(purpose),
              extreme:
                /pure handling/i.test(purpose) ||
                (/speed/i.test(purpose) && !/allround/i.test(purpose)) ||
                undefined,
              tuners: creator ? [creator] : [],
            });
          }
          const code = codes[i];
          if (code && creator) {
            out.tunes.push({
              tab: tab.id,
              row: rowNumber,
              car: { text },
              tuner: creator,
              name: `${carClass} ${purpose}`,
              carClass,
              surfaceText: surface,
              build: purpose,
              shareCode: code,
              raw: {},
            });
          }
        });
      });

      // Mirror (ADR-0037): the table as written, cells keeping their line breaks. Every row
      // names its class in column A; a row holding only a class name is a section title.
      try {
        // The adapter reads the car from column B and the creators from column D.
        const creators = cell(rows[head], 3);
        mirror.push(
          mirrorTable({
            id: tab.id,
            name: tab.label ?? 'Horizon 6',
            url: googleTabUrl(input.source, tab.gid),
            rows,
            headerIndex: head,
            tunerColumns: creators ? [creators] : [],
            // What each creator's tune is made for and its code, line by line with the creators:
            // an opted-out creator's line goes from these too.
            tuneColumns: [cell(rows[head], 2), cell(rows[head], 4)].filter(Boolean),
            carColumn: cell(rows[head], 1),
            isHeading: (row) =>
              cell(row, 0) !== '' && row.every((_, c) => c === 0 || !cell(row, c)),
            rowInfo: (_, i) => ({ car: cars.get(head + 1 + i) }),
            mapCell: (_, c, row) => multiline(row[c]),
          }),
        );
      } catch (error) {
        out.warnings.push(
          `[${input.source.id}/${tab.id}] mirror skipped: ${(error as Error).message}`,
        );
      }
    }
    if (mirror.length) out.mirror = { tabs: mirror };
    return out;
  },
};
