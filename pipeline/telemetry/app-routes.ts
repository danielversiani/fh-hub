import fs from 'node:fs';
import path from 'node:path';
import { ROOT } from '../paths';
import { loadRoutes, routeShapes } from './routes';

/**
 * The route shapes the Windows app uses to name a recorded lap by its shape (the owner, 2026-12-03:
 * "identificar qual o nome do circuito pelo formato e o que for de eventlab ele colocar uma tag
 * 'custom'"). The same shapes the pipeline recognises recordings with (ADR-0021): the route pictures
 * of the public race list, or the project's own measured path when a route has one. Each shape is
 * centred, scaled to a unit spread and thinned, so the file is small.
 *
 * Writes app/src/ForzaPaddock.App/Data/routes.json (`pnpm app:routes`). Build output: never edit it
 * by hand.
 */
const OUT = path.join(ROOT, 'app', 'src', 'ForzaPaddock.App', 'Data', 'routes.json');

const routes = await loadRoutes();
const shapes = routeShapes(routes, path.join(ROOT, 'data', 'tracks'), 160);
fs.mkdirSync(path.dirname(OUT), { recursive: true });
fs.writeFileSync(
  OUT,
  JSON.stringify(
    shapes.map((r) => ({
      id: r.id,
      name: r.name,
      kind: r.kind,
      shape: r.shape.map(([x, y]) => [Math.round(x * 1000) / 1000, Math.round(y * 1000) / 1000]),
    })),
  ) + '\n',
);
console.log(`${shapes.length} route shapes → ${path.relative(ROOT, OUT)}`);
