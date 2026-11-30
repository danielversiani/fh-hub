import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { ROOT } from '../pipeline/paths';
import { handleCollab } from './collab';
import type { KvListResult, KvStore } from './types';

/**
 * The collaborators' receiving point running on this PC, to test the app and `pnpm collab`
 * without Cloudflare:
 *
 *   pnpm collab:local            http://127.0.0.1:8787, admin key "local-admin"
 *
 * The store is a JSON file in .cache/collab-local.json (git-ignored). Then:
 *   COLLAB_ADMIN_KEY=local-admin pnpm collab invite "Teste" --api=http://127.0.0.1:8787
 *   ForzaPaddockColaborador.exe --collab-api http://127.0.0.1:8787
 */
const PORT = Number(process.env.PORT ?? 8787);
const STORE = path.join(ROOT, '.cache', 'collab-local.json');

class FileKv implements KvStore {
  private data: Record<string, { value: string; metadata?: unknown }> = fs.existsSync(STORE)
    ? (JSON.parse(fs.readFileSync(STORE, 'utf8')) as Record<
        string,
        { value: string; metadata?: unknown }
      >)
    : {};
  private save() {
    fs.mkdirSync(path.dirname(STORE), { recursive: true });
    fs.writeFileSync(STORE, JSON.stringify(this.data));
  }
  async get(key: string) {
    return this.data[key]?.value ?? null;
  }
  async put(key: string, value: string, options?: { metadata?: unknown }) {
    this.data[key] = { value, metadata: options?.metadata };
    this.save();
  }
  async delete(key: string) {
    delete this.data[key];
    this.save();
  }
  async list(options?: { prefix?: string }): Promise<KvListResult> {
    const keys = Object.keys(this.data)
      .filter((k) => k.startsWith(options?.prefix ?? ''))
      .sort()
      .map((name) => ({ name, metadata: this.data[name]?.metadata }));
    return { keys, list_complete: true };
  }
}

const env = {
  ASSETS: { fetch: async () => new Response('local test server', { status: 404 }) },
  COLLAB: new FileKv(),
  COLLAB_ADMIN_KEY: process.env.COLLAB_ADMIN_KEY ?? 'local-admin',
};

http
  .createServer(async (req, res) => {
    const chunks: Buffer[] = [];
    for await (const chunk of req) chunks.push(chunk as Buffer);
    const body = Buffer.concat(chunks);
    const headers = new Headers();
    for (const [k, v] of Object.entries(req.headers)) if (typeof v === 'string') headers.set(k, v);
    const request = new Request(`http://127.0.0.1:${PORT}${req.url}`, {
      method: req.method,
      headers,
      body: req.method === 'GET' || req.method === 'HEAD' ? undefined : body,
    });
    const response = await handleCollab(request, env);
    const text = await response.text();
    console.log(`${req.method} ${req.url} → ${response.status} (${body.length} bytes in)`);
    res.writeHead(response.status, Object.fromEntries(response.headers.entries()));
    res.end(text);
  })
  .listen(PORT, '127.0.0.1', () => console.log(`collab test server on http://127.0.0.1:${PORT}`));
