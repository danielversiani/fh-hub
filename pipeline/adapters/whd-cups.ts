import { cell, HeaderMismatchError, type Table } from '../lib/table';
import { slugify } from '../lib/text';
import { parseLapTime, parseShareCode } from '../normalize/fields';
import {
  emptyOutput,
  requireTab,
  type Adapter,
  type RawCustomEvent,
  type RawCustomEventEntry,
} from './types';

/** Column of the car (or cup) names, and of the tune codes beside it. */
const NAME = 2;
const CODE = 3;

/** Track names the team shortens in its column titles. */
const TRACKS: Readonly<Record<string, string>> = { LIC: 'Legend Island' };

/** "Car/Tune", "Car/Tune Code" or "Car": the title row under every cup's name. */
const isCupHeader = (row: readonly string[] | undefined) =>
  /^car(\s*\/\s*tune( code)?)?$/i.test(cell(row, NAME));

/** Lap times of a car: the columns the header names after a track ("Soni", "LIC Time"). */
function lapTimes(header: readonly string[], row: readonly string[]) {
  const times: { track: string; time: string }[] = [];
  for (let c = CODE + 1; c < header.length; c++) {
    const name = cell(header, c).replace(/ time$/i, '');
    // "15.682 @ 176" (time and speed at the end of a half mile): only the time.
    const time = /^[\d:.]+/.exec(cell(row, c))?.[0];
    if (!name || !time || !/^(\d+:)?\d{1,2}\.\d{3}$/.test(time)) continue;
    if (parseLapTime(time) !== undefined) times.push({ track: TRACKS[name] ?? name, time });
  }
  return times;
}

/**
 * Cups, one below the other, each with its name, a title row and one car per
 * row. The tab also holds cups still being built, so a cup only counts when it has at least two
 * cars and every one of them has a tune code: the others wait, and enter by themselves later.
 * Columns without a title are never read.
 */
export function readCups(rows: Table, organizer: string): RawCustomEvent[] {
  const heads = rows.flatMap((row, i) => (i > 0 && isCupHeader(row) ? [i] : []));
  return heads.flatMap((head, n) => {
    const header = rows[head]!;
    const name = cell(rows[head - 1], NAME);
    const end = (heads[n + 1] ?? rows.length + 1) - 1;
    const column = (title: RegExp) => header.findIndex((_, c) => title.test(cell(header, c)));
    const pi = column(/^pi$/i);
    const tires = column(/^tires?( compound)?$/i);
    const entries: RawCustomEventEntry[] = [];
    for (let r = head + 1; r < end; r++) {
      const row = rows[r]!;
      const text = cell(row, NAME);
      if (!text || /^stage \d+$/i.test(text)) continue;
      entries.push({
        row: r + 1,
        kind: 'car',
        label: '',
        car: { text },
        tuneCode: cell(row, CODE) || undefined,
        pi: pi < 0 ? undefined : cell(row, pi) || undefined,
        tires: tires < 0 ? undefined : cell(row, tires) || undefined,
        times: lapTimes(header, row),
      });
    }
    const ready = entries.length > 1 && entries.every((e) => parseShareCode(e.tuneCode));
    return name && ready
      ? [{ id: slugify(name), organizer, name, groups: [{ name: '', entries }] }]
      : [];
  });
}

/**
 * Custom tracks: four blocks side by side, each with a title ("Road Tracks - under 15min
 * region") above the columns "Track | Share Code | Location".
 */
export function readTracks(rows: Table): RawCustomEvent['groups'] {
  const head = rows.findIndex((row) => row.some((_, c) => /^share code$/i.test(cell(row, c))));
  if (head < 1) return [];
  const header = rows[head]!;
  return header.flatMap((_, c) => {
    if (!/^track$/i.test(cell(header, c))) return [];
    const entries = rows.slice(head + 1).flatMap((row, i): RawCustomEventEntry[] => {
      const written = cell(row, c);
      const code = cell(row, c + 1);
      if (!written || !parseShareCode(code)) return [];
      // "Tokyo Park Circuit (5lp)", "Sunset Rally (64km)": the length goes to its own field.
      const size = /\s*\((\d+)\s*(lp|km)\)$/i.exec(written);
      return [
        {
          row: head + i + 2,
          kind: 'route',
          label: '',
          car: { text: size ? written.slice(0, size.index) : written },
          tuneCode: code,
          laps: size && /lp/i.test(size[2]!) ? size[1] : undefined,
          km: size && /km/i.test(size[2]!) ? size[1] : undefined,
        },
      ];
    });
    return entries.length ? [{ name: cell(rows[head - 1], c), entries }] : [];
  });
}

/**
 * Wrong Hand Drive's cup sheet (ADR-0044): the cups that are ready to race and the custom tracks
 * his events use. His sheet is private: see `private` in pipeline/schema/source.ts.
 */
export const whdCups: Adapter = {
  id: 'whd-cups',
  parse(input) {
    const out = emptyOutput();
    const organizer = input.source.ownerTuner ?? 'Wrong Hand Drive';
    const cups = requireTab(input, 'cups', 'table').rows;
    if (!cups.some(isCupHeader)) {
      throw new HeaderMismatchError(input.source.id, 'cups', ['Car/Tune']);
    }
    out.customEvents.push(...readCups(cups, organizer));
    const groups = readTracks(requireTab(input, 'custom-tracks', 'table').rows);
    if (!groups.length) {
      throw new HeaderMismatchError(input.source.id, 'custom-tracks', ['Track', 'Share Code']);
    }
    out.customEvents.push({
      id: 'whd-custom-tracks',
      kind: 'tracks',
      organizer,
      name: 'Custom tracks',
      groups,
    });
    return out;
  },
};
