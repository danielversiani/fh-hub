import { describe, expect, it } from 'vitest';
import { DAILY_LAPS, handleCollab, newCode, normaliseCode, type StoredLap } from './collab';
import type { Env, KvListResult, KvStore } from './types';

/** An in-memory KV with the same answers as Cloudflare's (no expiry). */
class MemoryKv implements KvStore {
  readonly data = new Map<string, { value: string; metadata?: unknown }>();
  async get(key: string) {
    return this.data.get(key)?.value ?? null;
  }
  async put(key: string, value: string, options?: { metadata?: unknown }) {
    this.data.set(key, { value, metadata: options?.metadata });
  }
  async delete(key: string) {
    this.data.delete(key);
  }
  async list(options?: {
    prefix?: string;
    cursor?: string;
    limit?: number;
  }): Promise<KvListResult> {
    const names = [...this.data.keys()].filter((k) => k.startsWith(options?.prefix ?? '')).sort();
    const start = options?.cursor ? Number(options.cursor) : 0;
    const limit = options?.limit ?? 2;
    const page = names.slice(start, start + limit);
    const done = start + limit >= names.length;
    return {
      keys: page.map((name) => ({ name, metadata: this.data.get(name)?.metadata })),
      list_complete: done,
      cursor: done ? undefined : String(start + limit),
    };
  }
}

const ADMIN = 'owner-secret';
let counter = 0;
/** Predictable bytes, different on every call. */
const random = (n: number) =>
  Uint8Array.from({ length: n }, (_, i) => (counter++ * 7 + i * 13) % 248);
const now = () => new Date('2026-11-30T12:00:00.000Z');

function env(kv = new MemoryKv(), admin: string | null = ADMIN): Env {
  return {
    ASSETS: { fetch: async () => new Response('page') },
    COLLAB: kv,
    COLLAB_ADMIN_KEY: admin ?? undefined,
  };
}

function call(e: Env, method: string, path: string, key?: string, body?: unknown) {
  const request = new Request(`https://forzapaddock.racing${path}`, {
    method,
    headers: key ? { authorization: `Bearer ${key}` } : {},
    body: body === undefined ? undefined : typeof body === 'string' ? body : JSON.stringify(body),
  });
  return handleCollab(request, e, now, random);
}

function lap(rows = 20) {
  const channels = ['d', 't', 'x', 'y', 'z', 'speed'];
  return {
    Version: 1,
    RecordedAt: '2026-11-30T11:00:00Z',
    CarOrdinal: 1173,
    CarClass: 3,
    PerformanceIndex: 800,
    Drivetrain: 2,
    IsLap: true,
    LapNumber: 2,
    Time: 92.5,
    Distance: 5950,
    IsBest: false,
    Channels: channels,
    Samples: Array.from({ length: rows }, (_, i) => [i * 2, i * 0.1, i, 0, -i, 120]),
    Metres: 3200,
  };
}

async function invite(e: Env, name = 'João') {
  const res = await call(e, 'POST', '/api/collab/invites', ADMIN, { name });
  expect(res.status).toBe(201);
  return (await res.json()) as { id: string; code: string; name: string };
}

describe('invite codes', () => {
  it('are 12 unambiguous letters in groups of four', () => {
    const code = newCode(random);
    expect(code).toMatch(/^[A-HJKMNP-Z2-9]{4}-[A-HJKMNP-Z2-9]{4}-[A-HJKMNP-Z2-9]{4}$/);
  });

  it('are read as typed, in any case and with or without dashes', () => {
    expect(normaliseCode(' abcd-efgh ijkm ')).toBe('ABCDEFGHIJKM');
  });

  it('let the app check the name, and stop working when revoked', async () => {
    const e = env();
    const { id, code } = await invite(e, 'Maria');
    const me = await call(e, 'GET', '/api/collab/me', code.toLowerCase().replace(/-/g, ' '));
    expect(me.status).toBe(200);
    expect(await me.json()).toEqual({ name: 'Maria' });
    expect((await call(e, 'DELETE', `/api/collab/invites/${id}`, ADMIN)).status).toBe(200);
    expect((await call(e, 'GET', '/api/collab/me', code)).status).toBe(401);
  });

  it('are stored only as a hash', async () => {
    const kv = new MemoryKv();
    const { code } = await invite(env(kv));
    const stored = [...kv.data.entries()].map(([k, v]) => k + v.value).join(' ');
    expect(stored).not.toContain(normaliseCode(code));
  });

  it('are listed for the owner, with the revoked ones marked', async () => {
    const e = env();
    await invite(e, 'A');
    const b = await invite(e, 'B');
    await invite(e, 'C');
    await call(e, 'DELETE', `/api/collab/invites/${b.id}`, ADMIN);
    const res = await call(e, 'GET', '/api/collab/invites', ADMIN);
    const { invites } = (await res.json()) as { invites: { name: string; revoked: boolean }[] };
    expect(invites.map((i) => `${i.name}${i.revoked ? ' (revoked)' : ''}`).sort()).toEqual([
      'A',
      'B (revoked)',
      'C',
    ]);
  });
});

describe('sending a lap', () => {
  it('keeps the lap with who sent it and what it is', async () => {
    const e = env();
    const { code } = await invite(e, 'João');
    const res = await call(e, 'POST', '/api/collab/laps', code, {
      kind: 'benchmark',
      note: 'game line, autodrive',
      app: '0.5.0',
      lap: lap(),
    });
    expect(res.status).toBe(201);
    const { id } = (await res.json()) as { id: string };
    expect(id).toMatch(/^lap:20261130T120000Z-[0-9a-f]{8}$/);

    const list = await call(e, 'GET', '/api/collab/laps', ADMIN);
    const { laps } = (await list.json()) as { laps: { key: string; from: string; kind: string }[] };
    expect(laps).toEqual([expect.objectContaining({ key: id, from: 'João', kind: 'benchmark' })]);

    const one = await call(e, 'GET', `/api/collab/laps/${encodeURIComponent(id)}`, ADMIN);
    const stored = (await one.json()) as StoredLap;
    expect(stored.from.name).toBe('João');
    expect(stored.note).toBe('game line, autodrive');
    expect(stored.lap.Samples).toHaveLength(20);

    expect(
      (await call(e, 'DELETE', `/api/collab/laps/${encodeURIComponent(id)}`, ADMIN)).status,
    ).toBe(200);
    const after = (await (await call(e, 'GET', '/api/collab/laps', ADMIN)).json()) as {
      laps: unknown[];
    };
    expect(after.laps).toHaveLength(0);
  });

  it('keeps the rewind mark of the laps that have one', async () => {
    const e = env();
    const { code } = await invite(e);
    const stored = async (body: object) => {
      const res = await call(e, 'POST', '/api/collab/laps', code, body);
      expect(res.status).toBe(201);
      const { id } = (await res.json()) as { id: string };
      const one = await call(e, 'GET', `/api/collab/laps/${encodeURIComponent(id)}`, ADMIN);
      return ((await one.json()) as StoredLap).lap;
    };
    expect((await stored({ kind: 'benchmark', lap: { ...lap(), Rewound: true } })).Rewound).toBe(
      true,
    );
    expect((await stored({ kind: 'lap', lap: { ...lap(), Rewound: false } })).Rewound).toBe(false);
    // Laps from before the mark do not have it.
    expect((await stored({ kind: 'lap', lap: lap() })).Rewound).toBeUndefined();
    expect(
      (
        await call(e, 'POST', '/api/collab/laps', code, {
          kind: 'lap',
          lap: { ...lap(), Rewound: 'yes' },
        })
      ).status,
    ).toBe(400);
  });

  it('needs a valid invite', async () => {
    const e = env();
    const body = { kind: 'lap', lap: lap() };
    expect((await call(e, 'POST', '/api/collab/laps', undefined, body)).status).toBe(401);
    expect((await call(e, 'POST', '/api/collab/laps', 'AAAA-BBBB-CCCC', body)).status).toBe(401);
  });

  it('turns away what is not a lap', async () => {
    const e = env();
    const { code } = await invite(e);
    const bad = { ...lap(), Samples: [[1, 2, 3]] };
    expect((await call(e, 'POST', '/api/collab/laps', code, 'not json')).status).toBe(400);
    expect(
      (await call(e, 'POST', '/api/collab/laps', code, { kind: 'lap', lap: bad })).status,
    ).toBe(400);
    expect(
      (await call(e, 'POST', '/api/collab/laps', code, { kind: 'other', lap: lap() })).status,
    ).toBe(400);
    const noPositions = { ...lap(), Channels: ['d', 't', 'a', 'b', 'c', 'speed'] };
    expect(
      (await call(e, 'POST', '/api/collab/laps', code, { kind: 'lap', lap: noPositions })).status,
    ).toBe(400);
  });

  it('turns away a body that is too big', async () => {
    const e = env();
    const { code } = await invite(e);
    const huge = 'x'.repeat(4 * 1024 * 1024 + 1);
    expect((await call(e, 'POST', '/api/collab/laps', code, huge)).status).toBe(413);
  });

  it('stops at the daily limit', async () => {
    const kv = new MemoryKv();
    const e = env(kv);
    const { id, code } = await invite(e);
    await kv.put(`quota:${id}:20261130`, String(DAILY_LAPS));
    const res = await call(e, 'POST', '/api/collab/laps', code, { kind: 'lap', lap: lap() });
    expect(res.status).toBe(429);
  });
});

describe('status', () => {
  it('says what is set up, without any value', async () => {
    const e = { ...env(), COLLAB_ADMIN_KEY_TYPO: 'x' } as Env;
    const res = await call(e, 'GET', '/api/collab/status');
    const text = await res.text();
    expect(JSON.parse(text)).toEqual({
      store: true,
      adminKey: true,
      similarNames: ['COLLAB_ADMIN_KEY_TYPO'],
    });
    expect(text).not.toContain(ADMIN);
    const off = await call(env(new MemoryKv(), null), 'GET', '/api/collab/status');
    expect(((await off.json()) as { adminKey: boolean }).adminKey).toBe(false);
  });
});

describe('admin calls', () => {
  it('need the owner key', async () => {
    const e = env();
    expect((await call(e, 'GET', '/api/collab/laps')).status).toBe(401);
    expect((await call(e, 'GET', '/api/collab/laps', 'wrong')).status).toBe(401);
    expect((await call(e, 'POST', '/api/collab/invites', 'wrong', { name: 'X' })).status).toBe(401);
  });

  it('also work with only the hash of the key in the config', async () => {
    const hash = [
      ...new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(ADMIN))),
    ]
      .map((b) => b.toString(16).padStart(2, '0'))
      .join('');
    const e = { ...env(new MemoryKv(), null), COLLAB_ADMIN_KEY_SHA256: hash } as Env;
    expect((await call(e, 'GET', '/api/collab/invites', ADMIN)).status).toBe(200);
    expect((await call(e, 'GET', '/api/collab/invites', 'wrong')).status).toBe(401);
    expect((await call(e, 'GET', '/api/collab/invites', hash)).status).toBe(401);
  });

  it('are off until the key is set on the Worker', async () => {
    const e = env(new MemoryKv(), null);
    expect((await call(e, 'GET', '/api/collab/laps', ADMIN)).status).toBe(503);
  });

  it('cannot make a code that sends laps from the collaborator side', async () => {
    // A collaborator's code is not an admin key.
    const e = env();
    const { code } = await invite(e);
    expect((await call(e, 'GET', '/api/collab/laps', code)).status).toBe(401);
  });
});
