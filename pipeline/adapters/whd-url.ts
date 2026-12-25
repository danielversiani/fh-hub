import { googleTabUrl, mirrorTable } from '../lib/mirror';
import { cell, findHeader, type Table } from '../lib/table';
import { parseShareCode } from '../normalize/fields';
import {
  emptyOutput,
  requireTab,
  type Adapter,
  type CarRef,
  type RawCustomEvent,
  type RawCustomEventEntry,
  type RawMirrorTab,
} from './types';

const isLink = (text: string) => /^(https?:\/\/|www\.)\S+$/i.test(text);

const filled = (row: readonly string[] | undefined) =>
  (row ?? []).map((_, c) => cell(row, c)).filter(Boolean);

/** The sheet's title written above its tables: the nearest one-cell row above `index`. */
function titleAbove(rows: Table, index: number): string | undefined {
  for (let r = index - 1; r >= 0; r--) {
    const cells = filled(rows[r]);
    if (cells.length === 1) return cells[0];
  }
  return undefined;
}

/**
 * Mirror of the league sheet (ADR-0037). The column titles come from two rows: the merged
 * "Car / Tune code / Livery code" above the first pack, split over its three columns, and the
 * pack's own labels "PI | Adj. Aero | Drivetrain | Tuned By". Each pack title becomes a heading
 * (without the labels it repeats), and so does the title row of the event routes. The links at
 * the bottom (the league's Discord and Twitch) are left out.
 */
function mirrorPacks(
  rows: Table,
  index: number,
  aero: number,
  cars: ReadonlyMap<number, CarRef>,
  tab: { id: string; name: string; url: string },
): RawMirrorTab {
  const pack = rows[index] ?? [];
  const above = rows[index - 1] ?? [];
  const car = aero - 4;
  const merged = cell(above, car);
  const parts = merged.split('/').map((p) => p.trim());
  const width = Math.max(0, ...rows.map((r) => r.length));
  const header = Array.from({ length: width }, (_, c) => {
    if (c < car || c > car + 2) return cell(pack, c);
    if (parts.length === 3) return parts[c - car]!;
    return c === car ? merged : '';
  });

  let end = index + 1;
  for (let r = index; r < rows.length; r++) {
    if (filled(rows[r]).some((t) => !isLink(t))) end = r + 1;
  }
  const isPackTitle = (row: readonly string[]) => cell(row, aero) === 'Adj. Aero';
  const isSectionTitle = (row: readonly string[]) => {
    const cells = filled(row);
    return (
      !cells.some((t) => parseShareCode(t)) && cells.some((t) => /(share|tune) codes?$/i.test(t))
    );
  };

  const mirrored = mirrorTable({
    ...tab,
    rows: [header, ...rows.slice(index, end)],
    headerIndex: 0,
    tunerColumns: ['Tuned By'],
    carColumn: header[car] || undefined,
    rowPerTune: true,
    isHeading: (row) => isPackTitle(row) || isSectionTitle(row),
    rowInfo: (_, i) => ({ car: cars.get(index + i) }),
    mapCell: (text, c, row) => (isPackTitle(row) && text === header[c] ? '' : text),
  });
  // The table above starts at the header: give each row its number in the sheet again.
  return {
    ...mirrored,
    rows: mirrored.rows.map((r) => ({ ...r, row: index - 1 + (r.row ?? 0) })),
  };
}

/** The police cars, in a small block of their own beside the event routes: name and tune code. */
export function copCars(rows: Table): RawCustomEventEntry[] {
  const head = rows.findIndex((row) => row.some((_, c) => /^cop car/i.test(cell(row, c))));
  if (head < 0) return [];
  const col = rows[head]!.findIndex((text) => /^\s*cop car/i.test(text));
  return rows.slice(head + 1).flatMap((row, i) => {
    const text = cell(row, col);
    const tuneCode = row.slice(col + 1).find((c) => parseShareCode(c));
    if (!text || !tuneCode) return [];
    return [
      {
        row: head + i + 2,
        kind: 'car' as const,
        role: 'cop' as const,
        label: '',
        car: { text },
        tuneCode,
      },
    ];
  });
}

/**
 * Underground Racing League by Wrong Hand Drive. The sheet is split into "car packs": each pack
 * starts with a row holding its title plus the labels "Adj. Aero | Drivetrain | Tuned By".
 * Data columns sit at fixed offsets to the left of "Adj. Aero":
 * label (-5), car (-4), tune code (-3), livery code (-2), PI (-1).
 * The last pack also lists event routes (name + event share code + creator in the PI column) and,
 * beside them, the police cars.
 */
export const whdUrl: Adapter = {
  id: 'whd-url',
  parse(input) {
    const out = emptyOutput();
    const mirror: RawMirrorTab[] = [];
    const event: RawCustomEvent = {
      id: 'underground-racing-league',
      organizer: input.source.ownerTuner ?? 'Wrong Hand Drive',
      name: 'Underground Racing League',
      groups: [],
    };
    for (const tab of input.source.tabs) {
      const { rows } = requireTab(input, tab.id, 'table');
      const { index, col } = findHeader(rows, ['Adj. Aero', 'Drivetrain', 'Tuned By'], {
        sourceId: input.source.id,
        tab: tab.id,
      });
      const aero = col['Adj. Aero'];
      /** Row index (0-based) → the car the row is about (routes are not cars). */
      const cars = new Map<number, CarRef>();

      rows.slice(index).forEach((row, offset) => {
        if (cell(row, aero) === 'Adj. Aero') {
          event.groups.push({ name: cell(row, aero - 4), entries: [] });
          return;
        }
        const tuneCode = cell(row, aero - 3);
        const group = event.groups.at(-1);
        if (!group || !parseShareCode(tuneCode)) return;
        const label = cell(row, aero - 5);
        const pi = cell(row, aero - 1);
        // Event routes (tracks shared by code) have no label, and the PI column holds the
        // route's creator instead of a number.
        const isRoute = !label && !/^\d{3}$/.test(pi);
        const car = { text: cell(row, aero - 4) };
        if (!isRoute) cars.set(index + offset, car);
        group.entries.push({
          row: index + offset + 1,
          kind: isRoute ? 'route' : 'car',
          label,
          car,
          tuneCode,
          livery: isRoute ? undefined : cell(row, aero - 2) || undefined,
          pi: isRoute ? undefined : pi || undefined,
          adjustableAero: isRoute ? undefined : cell(row, aero) || undefined,
          drivetrain: isRoute ? undefined : cell(row, col.Drivetrain) || undefined,
          tunedBy: (isRoute ? pi : cell(row, col['Tuned By'])) || undefined,
        });
      });

      event.groups.at(-1)?.entries.push(...copCars(rows));

      try {
        mirror.push(
          mirrorPacks(rows, index, aero, cars, {
            id: tab.id,
            name: tab.label ?? titleAbove(rows, index) ?? tab.id,
            url: googleTabUrl(input.source, tab.gid),
          }),
        );
      } catch (error) {
        out.warnings.push(
          `[${input.source.id}/${tab.id}] mirror skipped: ${(error as Error).message}`,
        );
      }
    }
    event.groups = event.groups.filter((g) => g.entries.length > 0);
    out.customEvents.push(event);
    if (mirror.length) out.mirror = { tabs: mirror };
    return out;
  },
};
