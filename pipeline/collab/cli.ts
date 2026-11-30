import fs from 'node:fs';
import path from 'node:path';
import { ROOT } from '../paths';
import { loadRoutes, recognise } from '../telemetry/routes';
import { drivenPoints, INBOX, inboxPath, lapTime, type InboxLap } from './inbox';

/**
 * The owner's side of the collaborators' laps (ADR-0021 step 5, ADR-0025 item 3).
 *
 *   pnpm collab invite "<name>"   a new invite code for one person (give it to them)
 *   pnpm collab invites           who has a code, and which were revoked
 *   pnpm collab revoke <id>       that code stops working
 *   pnpm collab pull              downloads the new laps into collab-inbox/<route>/
 *   pnpm collab delete <key>      removes one lap from the Worker's store (`all-pulled`: every lap
 *                                 already in collab-inbox/)
 *
 * The owner's key comes from COLLAB_ADMIN_KEY (in the shell or in .env, which Git ignores); the
 * same value is a secret of the Worker on Cloudflare. `--api=<url>` points at another address
 * (a local test server).
 */
const envFile = path.join(ROOT, '.env');
if (fs.existsSync(envFile)) process.loadEnvFile(envFile);

const [command, ...rest] = process.argv.slice(2).filter((a) => !a.startsWith('--'));
const flags = Object.fromEntries(
  process.argv
    .slice(2)
    .filter((a) => a.startsWith('--'))
    .map((a) => {
      const [k, v = 'true'] = a.slice(2).split('=');
      return [k, v];
    }),
);
const API = (flags.api ?? 'https://forzapaddock.racing').replace(/\/$/, '');
const KEY = process.env.COLLAB_ADMIN_KEY ?? '';

async function api<T>(method: string, route: string, body?: unknown): Promise<T> {
  const res = await fetch(`${API}/api/collab/${route}`, {
    method,
    headers: {
      authorization: `Bearer ${KEY}`,
      ...(body === undefined ? {} : { 'content-type': 'application/json' }),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await res.text();
  if (!res.ok) throw new Error(`${method} ${route}: HTTP ${res.status} ${text}`);
  return JSON.parse(text) as T;
}

function usage(): never {
  console.log(
    `pnpm collab invite "<name>" | invites | revoke <id> | pull | delete <key|all-pulled>   [--api=<url>]`,
  );
  process.exit(1);
}

if (!command) usage();
if (!KEY) {
  console.error('✗ COLLAB_ADMIN_KEY is not set (put it in .env; see docs/RUNBOOK.md)');
  process.exit(1);
}

if (command === 'invite') {
  const name = rest.join(' ').trim();
  if (!name) usage();
  const made = await api<{ id: string; name: string; code: string }>('POST', 'invites', { name });
  console.log(`✓ invite for ${made.name} (id ${made.id})`);
  console.log(`  code: ${made.code}`);
  console.log('');
  console.log('  Message to send (PT):');
  console.log(
    `  Seu código de colaborador do Forza Paddock é ${made.code}. Abra o app Forza Paddock Colaborador, vá em Voltas e cole o código. Ele é só seu: não passe para ninguém.`,
  );
  console.log('  Message to send (EN):');
  console.log(
    `  Your Forza Paddock collaborator code is ${made.code}. Open the Forza Paddock Collaborator app, go to Laps and paste the code. It is yours only: please do not share it.`,
  );
} else if (command === 'invites') {
  const { invites } = await api<{
    invites: { id: string; name: string; createdAt: string; revoked: boolean }[];
  }>('GET', 'invites');
  if (invites.length === 0) console.log('No invites yet.');
  for (const i of invites) {
    console.log(`${i.id}  ${i.createdAt.slice(0, 10)}  ${i.name}${i.revoked ? '  (revoked)' : ''}`);
  }
} else if (command === 'revoke') {
  const id = rest[0];
  if (!id) usage();
  await api('DELETE', `invites/${encodeURIComponent(id)}`);
  console.log(`✓ invite ${id} revoked`);
} else if (command === 'delete') {
  const which = rest[0];
  if (!which) usage();
  const indexFile = path.join(INBOX, 'index.json');
  const pulled: Record<string, string> = fs.existsSync(indexFile)
    ? (JSON.parse(fs.readFileSync(indexFile, 'utf8')) as Record<string, string>)
    : {};
  // Only laps already downloaded can go in bulk, so nothing is lost by mistake.
  const keys = which === 'all-pulled' ? Object.keys(pulled) : [which];
  for (const key of keys) {
    await api('DELETE', `laps/${encodeURIComponent(key)}`);
    console.log(
      `✓ ${key} removed from the server${pulled[key] ? ` (kept in collab-inbox/${pulled[key]})` : ''}`,
    );
  }
  if (keys.length === 0) console.log('Nothing pulled yet, so nothing to remove.');
} else if (command === 'pull') {
  fs.mkdirSync(INBOX, { recursive: true });
  // Which laps are already here (the Worker keeps its copy until the owner deletes it there).
  const indexFile = path.join(INBOX, 'index.json');
  const index: Record<string, string> = fs.existsSync(indexFile)
    ? (JSON.parse(fs.readFileSync(indexFile, 'utf8')) as Record<string, string>)
    : {};
  const { laps } = await api<{ laps: { key: string }[] }>('GET', 'laps');
  const fresh = laps.filter((l) => !index[l.key]);
  if (fresh.length === 0) {
    console.log(`No new laps (${laps.length} on the server, all in collab-inbox/).`);
    process.exit(0);
  }
  const routes = await loadRoutes();
  for (const { key } of fresh) {
    const item = await api<InboxLap>('GET', `laps/${encodeURIComponent(key)}`);
    const match = recognise(drivenPoints(item.lap), routes);
    const file = inboxPath(item, match.route?.id);
    fs.mkdirSync(path.join(INBOX, path.dirname(file)), { recursive: true });
    fs.writeFileSync(path.join(INBOX, file), JSON.stringify(item));
    index[key] = file;
    fs.writeFileSync(indexFile, JSON.stringify(index, null, 2));
    const where = match.route
      ? `${match.route.name} (shape ${match.score})`
      : `route not recognised (best ${match.runnerUp?.route.name ?? '?'} at ${match.score})`;
    console.log(
      `✓ ${item.from.name} · ${item.kind} · ${lapTime(item.lap.Time)} · car ${item.lap.CarOrdinal} · ${where}`,
    );
    if (item.note) console.log(`    note: ${item.note}`);
  }
  console.log(`${fresh.length} new lap(s) in collab-inbox/.`);
} else {
  usage();
}
