import { z } from 'zod';
import type { Env, KvStore } from './types';

/**
 * Where collaborators' laps arrive (ADR-0021 step 5, ADR-0025 item 3): the collaborator edition of
 * the app sends a lap the player chose, and it waits here until the owner downloads and reviews it
 * (`pnpm collab pull`). Nothing sent here is published by itself.
 *
 * Who may send: people the owner invited. Each invite is a code the owner makes
 * (`pnpm collab invite <name>`) and gives to that person; only the code's hash is kept, so a
 * stolen copy of the store does not reveal the codes. The name stays internal: it says whose line
 * each lap is (owner, 2026-11-30), and is never shown on the site.
 *
 * Calls (JSON):
 * - `GET /api/collab/status`: whether the store and the owner's key are set up, and the names (never
 *   the values) of other settings that look like the key, to find a misnamed or misplaced one;
 * - `GET /api/collab/me`: the invite's name (the app checks a code with it);
 * - `POST /api/collab/laps`: one lap, with its kind (`lap` or `benchmark`: driven right on the
 *   game's suggested line, the owner's reference) and an optional note;
 * - admin, with the owner's key: `GET|POST /api/collab/invites`, `DELETE /api/collab/invites/<id>`,
 *   `GET /api/collab/laps`, `GET|DELETE /api/collab/laps/<key>`.
 */

/** Biggest body accepted (a recorded lap is about 220 KB; a long sprint a few times that). */
export const MAX_BODY = 4 * 1024 * 1024;
/** Laps one invite can send per day (UTC), against mistakes and abuse. */
export const DAILY_LAPS = 60;
/** Letters that cannot be mistaken for one another (no 0/O, 1/I/L). */
const CODE_LETTERS = 'ABCDEFGHJKMNPQRSTUVWXYZ23456789';
const CODE_LENGTH = 12;

/** A recorded lap, as the app writes it (app/src/ForzaPaddock.Core/Telemetry/RecordedLap.cs). */
export const RecordedLapSchema = z
  .object({
    Version: z.number().int(),
    RecordedAt: z.string().max(40),
    CarOrdinal: z.number().int(),
    CarClass: z.number().int().min(0).max(10),
    PerformanceIndex: z.number().int().min(0).max(2000),
    Drivetrain: z.number().int().min(0).max(5),
    IsLap: z.boolean(),
    LapNumber: z.number().int(),
    Time: z.number().nonnegative(),
    Distance: z.number(),
    IsBest: z.boolean().optional(),
    Channels: z.array(z.string().max(24)).min(5).max(40),
    Samples: z.array(z.array(z.number())).min(10).max(20_000),
    Metres: z.number().nonnegative().optional(),
    /** Whether a rewind took the car back during the lap (laps since 2026-12-13; absent in older ones). */
    Rewound: z.boolean().optional(),
    /** The track's condition (laps since 2026-12-22, ADR-0042): "Summer", "Clear", and "Dry", "Wet" or "Snow". */
    Season: z.string().max(20).optional(),
    Weather: z.string().max(20).optional(),
    Surface: z.string().max(20).optional(),
  })
  .refine((lap) => lap.Samples.every((row) => row.length === lap.Channels.length), {
    message: 'every row needs one value per channel',
  })
  .refine((lap) => ['x', 'y', 'z'].every((c) => lap.Channels.includes(c)), {
    message: 'the lap needs its positions (x, y, z)',
  });

export const UploadSchema = z.object({
  kind: z.enum(['lap', 'benchmark']),
  note: z.string().max(1000).default(''),
  /** The app's version, to read older files right later. */
  app: z.string().max(40).default(''),
  lap: RecordedLapSchema,
});
export type Upload = z.infer<typeof UploadSchema>;

const InviteSchema = z.object({
  id: z.string(),
  name: z.string(),
  createdAt: z.string(),
  revoked: z.boolean().default(false),
});
export type Invite = z.infer<typeof InviteSchema>;

/** What the list of laps shows without opening each one. */
export interface LapMeta {
  from: string;
  fromId: string;
  kind: Upload['kind'];
  car: number;
  carClass: number;
  pi: number;
  isLap: boolean;
  time: number;
  metres: number;
  receivedAt: string;
}

/** A stored lap: who sent it, what it is, and the lap itself. */
export interface StoredLap {
  id: string;
  from: { id: string; name: string };
  kind: Upload['kind'];
  note: string;
  app: string;
  receivedAt: string;
  lap: Upload['lap'];
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json; charset=utf-8', 'cache-control': 'no-store' },
  });
const fail = (status: number, error: string) => json({ error }, status);

async function sha256(text: string): Promise<string> {
  const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return [...new Uint8Array(digest)].map((b) => b.toString(16).padStart(2, '0')).join('');
}

/** A code as typed: capitals only, without spaces or dashes. */
export function normaliseCode(code: string): string {
  return code.toUpperCase().replace(/[^A-Z0-9]/g, '');
}

/** A new invite code, shown as XXXX-XXXX-XXXX. */
export function newCode(random: (n: number) => Uint8Array = randomBytes): string {
  let code = '';
  // Rejection sampling keeps every letter equally likely.
  const limit = 256 - (256 % CODE_LETTERS.length);
  while (code.length < CODE_LENGTH) {
    for (const b of random(CODE_LENGTH * 2)) {
      if (code.length === CODE_LENGTH) break;
      if (b < limit) code += CODE_LETTERS[b % CODE_LETTERS.length];
    }
  }
  return code.match(/.{4}/g)!.join('-');
}

function randomBytes(n: number): Uint8Array {
  return crypto.getRandomValues(new Uint8Array(n));
}

function bearer(request: Request): string {
  const header = request.headers.get('authorization') ?? '';
  return header.startsWith('Bearer ') ? header.slice(7).trim() : '';
}

/** The owner's key is set up, as a secret or as its hash. */
const hasAdminKey = (env: Env) => Boolean(env.COLLAB_ADMIN_KEY || env.COLLAB_ADMIN_KEY_SHA256);

/** Compares through hashes, so the time taken says nothing about the key. */
async function isAdmin(given: string, env: Env): Promise<boolean> {
  if (!given) return false;
  const hash = await sha256(given);
  if (env.COLLAB_ADMIN_KEY && hash === (await sha256(env.COLLAB_ADMIN_KEY))) return true;
  return (
    Boolean(env.COLLAB_ADMIN_KEY_SHA256) && hash === env.COLLAB_ADMIN_KEY_SHA256!.toLowerCase()
  );
}

async function inviteFor(kv: KvStore, code: string): Promise<Invite | null> {
  const clean = normaliseCode(code);
  if (clean.length !== CODE_LENGTH) return null;
  const raw = await kv.get(`invite:${await sha256(clean)}`);
  if (!raw) return null;
  const invite = InviteSchema.safeParse(JSON.parse(raw));
  return invite.success && !invite.data.revoked ? invite.data : null;
}

async function listAll(kv: KvStore, prefix: string) {
  const keys: { name: string; metadata?: unknown }[] = [];
  let cursor: string | undefined;
  do {
    const page = await kv.list({ prefix, cursor });
    keys.push(...page.keys);
    cursor = page.list_complete ? undefined : page.cursor;
  } while (cursor);
  return keys;
}

async function readBody(request: Request): Promise<string | null> {
  const declared = Number(request.headers.get('content-length') ?? '0');
  if (declared > MAX_BODY) return null;
  const text = await request.text();
  return text.length > MAX_BODY ? null : text;
}

/** Handles `/api/collab/*`; `now` and `random` are injectable for the tests. */
export async function handleCollab(
  request: Request,
  env: Env,
  now: () => Date = () => new Date(),
  random: (n: number) => Uint8Array = randomBytes,
): Promise<Response> {
  const url = new URL(request.url);
  const parts = url.pathname
    .replace(/^\/api\/collab\/?/, '')
    .split('/')
    .filter(Boolean);
  const [what, id] = parts;
  const kv = env.COLLAB;

  // Collaborator calls: the invite code is the key.
  if (what === 'me' && request.method === 'GET') {
    const invite = await inviteFor(kv, bearer(request));
    return invite ? json({ name: invite.name }) : fail(401, 'unknown or revoked invite code');
  }
  if (what === 'laps' && !id && request.method === 'POST') {
    const invite = await inviteFor(kv, bearer(request));
    if (!invite) return fail(401, 'unknown or revoked invite code');
    const body = await readBody(request);
    if (body === null) return fail(413, `too big (over ${MAX_BODY} bytes)`);
    let parsed: unknown;
    try {
      parsed = JSON.parse(body);
    } catch {
      return fail(400, 'not JSON');
    }
    const upload = UploadSchema.safeParse(parsed);
    if (!upload.success) return fail(400, upload.error.issues.map((i) => i.message).join('; '));
    const at = now();
    const day = at.toISOString().slice(0, 10).replace(/-/g, '');
    const quotaKey = `quota:${invite.id}:${day}`;
    const sent = Number((await kv.get(quotaKey)) ?? '0');
    if (sent >= DAILY_LAPS) return fail(429, `daily limit reached (${DAILY_LAPS} laps)`);
    const stamp = at
      .toISOString()
      .replace(/[-:]/g, '')
      .replace(/\.\d+Z$/, 'Z');
    const key = `lap:${stamp}-${[...random(4)].map((b) => b.toString(16).padStart(2, '0')).join('')}`;
    const { kind, note, app, lap } = upload.data;
    const stored: StoredLap = {
      id: key,
      from: { id: invite.id, name: invite.name },
      kind,
      note,
      app,
      receivedAt: at.toISOString(),
      lap,
    };
    const meta: LapMeta = {
      from: invite.name,
      fromId: invite.id,
      kind,
      car: lap.CarOrdinal,
      carClass: lap.CarClass,
      pi: lap.PerformanceIndex,
      isLap: lap.IsLap,
      time: lap.Time,
      metres: lap.Metres ?? 0,
      receivedAt: stored.receivedAt,
    };
    await kv.put(key, JSON.stringify(stored), { metadata: meta });
    await kv.put(quotaKey, String(sent + 1), { expirationTtl: 2 * 24 * 3600 });
    return json({ id: key }, 201);
  }

  // Setup check, open to anyone: names and yes/no only, never a value.
  if (what === 'status' && request.method === 'GET') {
    const names = Object.keys(env).filter(
      (k) =>
        !['COLLAB_ADMIN_KEY', 'COLLAB_ADMIN_KEY_SHA256', 'COLLAB'].includes(k) &&
        /admin|collab|key/i.test(k),
    );
    return json({
      store: typeof env.COLLAB?.get === 'function',
      adminKey: hasAdminKey(env),
      similarNames: names,
    });
  }

  // Admin calls: the owner's key.
  if (!hasAdminKey(env)) return fail(503, 'admin key not set on the Worker');
  if (!(await isAdmin(bearer(request), env))) return fail(401, 'admin only');

  if (what === 'invites' && !id && request.method === 'POST') {
    let name: string;
    try {
      name = z
        .object({ name: z.string().trim().min(1).max(60) })
        .parse(JSON.parse(await request.text())).name;
    } catch {
      return fail(400, 'a name is needed (1 to 60 letters)');
    }
    const code = newCode(random);
    const invite: Invite = {
      id: [...random(4)].map((b) => b.toString(16).padStart(2, '0')).join(''),
      name,
      createdAt: now().toISOString(),
      revoked: false,
    };
    await kv.put(`invite:${await sha256(normaliseCode(code))}`, JSON.stringify(invite));
    return json({ ...invite, code }, 201);
  }
  if (what === 'invites' && !id && request.method === 'GET') {
    const invites: Invite[] = [];
    for (const key of await listAll(kv, 'invite:')) {
      const raw = await kv.get(key.name);
      const invite = raw ? InviteSchema.safeParse(JSON.parse(raw)) : null;
      if (invite?.success) invites.push(invite.data);
    }
    return json({ invites: invites.sort((a, b) => a.createdAt.localeCompare(b.createdAt)) });
  }
  if (what === 'invites' && id && request.method === 'DELETE') {
    for (const key of await listAll(kv, 'invite:')) {
      const raw = await kv.get(key.name);
      const invite = raw ? InviteSchema.safeParse(JSON.parse(raw)) : null;
      if (invite?.success && invite.data.id === id) {
        await kv.put(key.name, JSON.stringify({ ...invite.data, revoked: true }));
        return json({ revoked: id });
      }
    }
    return fail(404, 'no such invite');
  }
  if (what === 'laps' && !id && request.method === 'GET') {
    const laps = (await listAll(kv, 'lap:')).map((k) => ({
      key: k.name,
      ...(k.metadata as LapMeta),
    }));
    return json({ laps });
  }
  if (what === 'laps' && id && request.method === 'GET') {
    const raw = await kv.get(decodeURIComponent(id));
    return raw
      ? new Response(raw, { headers: { 'content-type': 'application/json; charset=utf-8' } })
      : fail(404, 'no such lap');
  }
  if (what === 'laps' && id && request.method === 'DELETE') {
    await kv.delete(decodeURIComponent(id));
    return json({ deleted: decodeURIComponent(id) });
  }
  return fail(404, 'no such call');
}
