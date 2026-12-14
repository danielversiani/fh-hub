import { googleTabUrl, mirrorTable } from '../lib/mirror';
import { cell, findHeader } from '../lib/table';
import { emptyOutput, requireTab, type Adapter, type CarRef, type RawMirrorTab } from './types';

const COLUMNS = [
  'Year',
  'Make',
  'Model',
  'Tune Name',
  'Class',
  'Drivetrain',
  'Engine',
  'Build',
  'Tires',
  'Road Surface',
  'Share Code',
] as const;

/** K1Z Gray's "FH6 Tunes" tab: a clean one-row-per-tune table; every tune is by the owner. */
export const k1zGray: Adapter = {
  id: 'k1z-gray',
  parse(input) {
    const out = emptyOutput();
    const mirror: RawMirrorTab[] = [];
    const tuner = input.source.ownerTuner ?? 'K1Z Gray';
    for (const tab of input.source.tabs) {
      const { rows } = requireTab(input, tab.id, 'table');
      const { index, col } = findHeader(rows, COLUMNS, { sourceId: input.source.id, tab: tab.id });
      /** Row index (0-based) → the car the row is about. */
      const cars = new Map<number, CarRef>();

      rows.slice(index + 1).forEach((row, offset) => {
        const year = cell(row, col.Year);
        const make = cell(row, col.Make);
        const model = cell(row, col.Model);
        const name = cell(row, col['Tune Name']);
        if (!make || !model || !name) return;
        const car = {
          text: `${year} ${make} ${model}`.trim(),
          year: /^\d{4}$/.test(year) ? Number(year) : undefined,
          make,
          model,
        };
        cars.set(index + 1 + offset, car);
        out.tunes.push({
          tab: tab.id,
          row: index + offset + 2,
          car,
          tuner,
          name,
          classText: cell(row, col.Class),
          surfaceText: cell(row, col['Road Surface']),
          drivetrain: cell(row, col.Drivetrain),
          tires: cell(row, col.Tires),
          engine: cell(row, col.Engine) || undefined,
          build: cell(row, col.Build) || undefined,
          shareCode: cell(row, col['Share Code']),
          raw: Object.fromEntries(COLUMNS.map((c) => [c, cell(row, col[c])])),
        });
      });

      // Mirror (ADR-0037): the table as written. Every tune is by the sheet's owner, so no
      // column holds tuner names.
      try {
        mirror.push(
          mirrorTable({
            id: tab.id,
            name: tab.label ?? 'FH6 Tunes',
            url: googleTabUrl(input.source, tab.gid),
            rows,
            headerIndex: index,
            carColumn: 'Model',
            rowPerTune: true,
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
