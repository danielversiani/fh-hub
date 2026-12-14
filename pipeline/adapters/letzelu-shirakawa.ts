import { googleTabUrl, mirrorTable } from '../lib/mirror';
import { cell, findHeader, type Table } from '../lib/table';
import { emptyOutput, requireTab, type Adapter, type CarRef, type RawMirrorTab } from './types';

const COLUMNS = [
  'Tier',
  'Car',
  'Laptime',
  'Driver',
  'Tune',
  'Build',
  'Difficulty',
  'Tires',
  'Drivetrain',
  'Engine',
  'Aero',
  'Tune Name',
  'Notes',
] as const;

const TRACK = 'Shirakawa';

/** The tab's title written above its header ("A700 Laps & Tunes"): the nearest one-cell row. */
function titleAbove(rows: Table, index: number): string | undefined {
  for (let r = index - 1; r >= 0; r--) {
    const filled = (rows[r] ?? []).map((_, c) => cell(rows[r], c)).filter(Boolean);
    if (filled.length === 1) return filled[0];
  }
  return undefined;
}

/**
 * LetzeLU's hotlap sheet: one tab per class, lap times at Shirakawa. The "Tier" cell is merged
 * over several rows, so it is carried down. Rows also describe a tune (no share code).
 */
export const letzeluShirakawa: Adapter = {
  id: 'letzelu-shirakawa',
  parse(input) {
    const out = emptyOutput();
    const mirror: RawMirrorTab[] = [];
    for (const tab of input.source.tabs) {
      const carClass = tab.carClass;
      if (!carClass) throw new Error(`[${input.source.id}/${tab.id}] tab needs carClass`);
      const { rows } = requireTab(input, tab.id, 'table');
      const { index, col } = findHeader(rows, COLUMNS, { sourceId: input.source.id, tab: tab.id });
      /** Row index (0-based) → the car the row is about. */
      const cars = new Map<number, CarRef>();
      let tier = '';

      rows.slice(index + 1).forEach((row, offset) => {
        tier = cell(row, col.Tier) || tier;
        const carText = cell(row, col.Car);
        const time = cell(row, col.Laptime);
        if (!carText || !time) return;
        cars.set(index + 1 + offset, { text: carText });
        const rowNumber = index + offset + 2;
        const tuner = cell(row, col.Tune);
        const tuneName = cell(row, col['Tune Name']);
        const raw = Object.fromEntries(COLUMNS.map((c) => [c, cell(row, col[c])]));
        raw.Tier = tier;

        out.lapTimes.push({
          tab: tab.id,
          row: rowNumber,
          car: { text: carText },
          track: TRACK,
          carClass,
          time,
          driver: cell(row, col.Driver),
          tuner: tuner || undefined,
          tuneName: tuneName || undefined,
          tierLabel: tier || undefined,
          build: cell(row, col.Build) || undefined,
          difficulty: cell(row, col.Difficulty) || undefined,
          tires: cell(row, col.Tires) || undefined,
          drivetrain: cell(row, col.Drivetrain) || undefined,
          engine: cell(row, col.Engine) || undefined,
          aero: cell(row, col.Aero) || undefined,
          notes: cell(row, col.Notes) || undefined,
        });

        if (tuner && tuneName) {
          out.tunes.push({
            tab: tab.id,
            row: rowNumber,
            car: { text: carText },
            tuner,
            name: tuneName,
            carClass,
            surfaceText: 'road',
            drivetrain: cell(row, col.Drivetrain),
            tires: cell(row, col.Tires),
            engine: cell(row, col.Engine) || undefined,
            build: cell(row, col.Build) || undefined,
            notes: cell(row, col.Notes) || undefined,
            raw,
          });
        }
      });

      // Mirror (ADR-0037): the table as written. The merged "Tier" cell shows on the first row
      // of its tier only, as in the original; tiers without cars keep their label row. Each row
      // is one lap with one tune: the driver and the tune's author are gamertags.
      try {
        mirror.push(
          mirrorTable({
            id: tab.id,
            name: tab.label ?? titleAbove(rows, index) ?? tab.id,
            url: googleTabUrl(input.source, tab.gid),
            rows,
            headerIndex: index,
            tunerColumns: ['Driver', 'Tune'],
            carColumn: 'Car',
            rowPerTune: true,
            // The tier is merged over its rows and shown on the first one only.
            blockColumns: ['Tier'],
            rowInfo: (_, i) => ({ car: cars.get(index + 1 + i) }),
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
