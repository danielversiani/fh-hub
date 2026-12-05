import fs from 'node:fs';
import path from 'node:path';
import { parse } from 'yaml';
import { z } from 'zod';
import { ROOT } from '../paths';
import { RouteLine } from '../schema/entities';
import { lapLine } from './routes';

/**
 * The line of a route the public race list has no picture of, from one lap the Windows app
 * recorded on it (ADR-0021). The route must already be in data/manual/routes.yaml.
 *
 *   pnpm telemetry:lap-line -- <lap file> <route id>
 *
 * Writes data/manual/route-lines/<route id>.json; `pnpm app:routes` then gives the app its shape.
 * Only the lap's x and z are kept (no car, time or player).
 */
const [file, id] = process.argv.slice(2).filter((a) => a !== '--');
if (!file || !id) {
  console.error('usage: pnpm telemetry:lap-line -- <lap file> <route id>');
  process.exit(1);
}
const manual = (parse(fs.readFileSync(path.join(ROOT, 'data', 'manual', 'routes.yaml'), 'utf8')) ??
  {}) as Record<string, unknown>;
if (!(id in manual)) {
  console.error(`✗ "${id}" is not in data/manual/routes.yaml: add the route there first`);
  process.exit(1);
}
// The app's lap file (RecordedLap.cs): the columns and one row per sample.
const lap = z
  .object({
    RecordedAt: z.string(),
    IsLap: z.boolean(),
    Channels: z.array(z.string()),
    Samples: z.array(z.array(z.number())),
  })
  .parse(JSON.parse(fs.readFileSync(file, 'utf8')));
if (!lap.IsLap) {
  console.error('✗ this file is a sprint run, not a lap: pick a lap of the circuit');
  process.exit(1);
}
const { line, lengthM } = lapLine(lap.Channels, lap.Samples);
const out = RouteLine.parse({ id, recordedAt: lap.RecordedAt, lengthM, line });
const target = path.join(ROOT, 'data', 'manual', 'route-lines', `${id}.json`);
fs.mkdirSync(path.dirname(target), { recursive: true });
fs.writeFileSync(target, `${JSON.stringify(out, null, 1)}\n`);
console.log(
  `${id}: ${line.length} points, ${(lengthM / 1000).toFixed(2)} km → ${path.relative(ROOT, target)}`,
);
