import path from 'node:path';
import { slugify } from '../lib/text';
import { ROOT } from '../paths';

/**
 * Collaborators' laps on the owner's PC (ADR-0021 step 5). `pnpm collab pull` downloads them
 * here. The folder is git-ignored: the laps carry the collaborator's name, which stays internal
 * (owner, 2026-11-30), and only the lines the owner compiles from them reach the site.
 */
export const INBOX = path.join(ROOT, 'collab-inbox');

/** The lap fields this side reads (the whole file is kept as sent). */
export interface InboxLap {
  id: string;
  from: { id: string; name: string };
  kind: 'lap' | 'benchmark';
  note: string;
  receivedAt: string;
  lap: {
    CarOrdinal: number;
    CarClass: number;
    PerformanceIndex: number;
    IsLap: boolean;
    Time: number;
    Metres?: number;
    /** A rewind took the car back during the lap (laps since 2026-12-13; absent in older ones). */
    Rewound?: boolean;
    Channels: string[];
    Samples: number[][];
  };
}

/** The driven line, in the game's map plane. */
export function drivenPoints(lap: InboxLap['lap']): { x: number; z: number }[] {
  const x = lap.Channels.indexOf('x');
  const z = lap.Channels.indexOf('z');
  if (x < 0 || z < 0) return [];
  return lap.Samples.map((row) => ({ x: row[x]!, z: row[z]! }));
}

/** "1:32.48" for a lap time in seconds. */
export function lapTime(seconds: number): string {
  const m = Math.floor(seconds / 60);
  const s = seconds - m * 60;
  return `${m}:${s.toFixed(2).padStart(5, '0')}`;
}

/**
 * Where a lap goes: one folder per route (`unknown` when the shape matched nothing), named so the
 * files sort by date and say whose and which kind each is:
 * `<route>/20261130-120000_joao_benchmark_1173-3_1-32.48.json`.
 */
export function inboxPath(item: InboxLap, routeId: string | undefined): string {
  const at = item.receivedAt.replace(/[-:]/g, '').replace('T', '-').slice(0, 15);
  const who = slugify(item.from.name) || item.from.id;
  const time = lapTime(item.lap.Time).replace(':', '-');
  const name = `${at}_${who}_${item.kind}_${item.lap.CarOrdinal}-${item.lap.CarClass}_${time}.json`;
  return path.join(routeId ?? 'unknown', name);
}
