import { describe, expect, it } from 'vitest';
import { parseRange, serveClip } from './clips';
import worker from './index';
import type { Env } from './types';

const SIZE = 1000;
/** A predictable "video": byte i is i % 251. */
const FILE = Uint8Array.from({ length: SIZE }, (_, i) => i % 251);

/** The file as a stream in 64-byte chunks, like a real body arriving in pieces. */
function chunked(bytes: Uint8Array): ReadableStream<Uint8Array> {
  let at = 0;
  return new ReadableStream<Uint8Array>({
    pull(controller) {
      if (at >= bytes.length) return controller.close();
      controller.enqueue(bytes.slice(at, at + 64));
      at += 64;
    },
  });
}

/** Static assets that serve FILE in full (they ignore Range, as Cloudflare's did) and keep what they were asked. */
function assets(options: { status?: number; length?: boolean } = {}) {
  const seen: Request[] = [];
  const env = {
    ASSETS: {
      async fetch(request: Request) {
        seen.push(request);
        if (options.status && options.status !== 200) {
          return new Response('not here', { status: options.status });
        }
        const headers = new Headers({ 'Content-Type': 'video/mp4', ETag: '"v1"' });
        if (options.length !== false) headers.set('Content-Length', String(SIZE));
        return new Response(chunked(FILE), { status: 200, headers });
      },
    },
  } as unknown as Env;
  return { env, seen };
}

const clip = (headers: Record<string, string> = {}, method = 'GET') =>
  new Request('https://forzapaddock.racing/app/clips/delta.mp4', { method, headers });

const bytesOf = async (response: Response) => new Uint8Array(await response.arrayBuffer());

describe('parseRange', () => {
  it('reads a closed range', () => {
    expect(parseRange('bytes=0-1', SIZE)).toEqual({ start: 0, end: 1 });
  });
  it('reads an open range to the end', () => {
    expect(parseRange('bytes=100-', SIZE)).toEqual({ start: 100, end: 999 });
  });
  it('reads the last n bytes', () => {
    expect(parseRange('bytes=-10', SIZE)).toEqual({ start: 990, end: 999 });
    expect(parseRange('bytes=-5000', SIZE)).toEqual({ start: 0, end: 999 });
  });
  it('stops an end past the file at its last byte', () => {
    expect(parseRange('bytes=900-5000', SIZE)).toEqual({ start: 900, end: 999 });
  });
  it('calls a range past the end unsatisfiable', () => {
    expect(parseRange('bytes=1000-', SIZE)).toBe('unsatisfiable');
    expect(parseRange('bytes=-0', SIZE)).toBe('unsatisfiable');
  });
  it('ignores what it does not handle: no header, other units, several ranges, nonsense', () => {
    expect(parseRange(null, SIZE)).toBeNull();
    expect(parseRange('items=0-1', SIZE)).toBeNull();
    expect(parseRange('bytes=0-1,5-6', SIZE)).toBeNull();
    expect(parseRange('bytes=5-2', SIZE)).toBeNull();
    expect(parseRange('bytes=-', SIZE)).toBeNull();
  });
});

describe('serveClip', () => {
  it('sends the whole file without a Range, saying it takes ranges', async () => {
    const { env } = assets();
    const response = await serveClip(clip(), env);
    expect(response.status).toBe(200);
    expect(response.headers.get('Accept-Ranges')).toBe('bytes');
    expect(await bytesOf(response)).toEqual(FILE);
  });

  it("answers Safari's first probe with the two bytes asked for", async () => {
    const { env, seen } = assets();
    const response = await serveClip(clip({ Range: 'bytes=0-1' }), env);
    expect(response.status).toBe(206);
    expect(response.headers.get('Content-Range')).toBe('bytes 0-1/1000');
    expect(response.headers.get('Content-Length')).toBe('2');
    expect(response.headers.get('Content-Type')).toBe('video/mp4');
    expect(await bytesOf(response)).toEqual(FILE.slice(0, 2));
    // The static file is asked for in full; the piece is cut by the Worker.
    expect(seen[0]?.headers.get('Range')).toBeNull();
  });

  it('cuts a range that crosses several chunks', async () => {
    const { env } = assets();
    const response = await serveClip(clip({ Range: 'bytes=100-299' }), env);
    expect(response.status).toBe(206);
    expect(response.headers.get('Content-Range')).toBe('bytes 100-299/1000');
    expect(await bytesOf(response)).toEqual(FILE.slice(100, 300));
  });

  it('sends the end of the file for a suffix range', async () => {
    const { env } = assets();
    const response = await serveClip(clip({ Range: 'bytes=-10' }), env);
    expect(response.headers.get('Content-Range')).toBe('bytes 990-999/1000');
    expect(await bytesOf(response)).toEqual(FILE.slice(990));
  });

  it('works out the size when the file comes without Content-Length', async () => {
    const { env } = assets({ length: false });
    const response = await serveClip(clip({ Range: 'bytes=500-' }), env);
    expect(response.status).toBe(206);
    expect(response.headers.get('Content-Range')).toBe('bytes 500-999/1000');
    expect(await bytesOf(response)).toEqual(FILE.slice(500));
  });

  it('answers 416 for a range past the end', async () => {
    const { env } = assets();
    const response = await serveClip(clip({ Range: 'bytes=2000-' }), env);
    expect(response.status).toBe(416);
    expect(response.headers.get('Content-Range')).toBe('bytes */1000');
  });

  it('sends only the headers for HEAD', async () => {
    const { env } = assets();
    const response = await serveClip(clip({ Range: 'bytes=0-99' }, 'HEAD'), env);
    expect(response.status).toBe(206);
    expect(response.headers.get('Content-Length')).toBe('100');
    expect(response.body).toBeNull();
  });

  it('sends the whole file when If-Range names another version', async () => {
    const { env } = assets();
    const response = await serveClip(clip({ Range: 'bytes=0-1', 'If-Range': '"old"' }), env);
    expect(response.status).toBe(200);
    expect(await bytesOf(response)).toEqual(FILE);
  });

  it('passes a missing file through', async () => {
    const { env } = assets({ status: 404 });
    const response = await serveClip(clip({ Range: 'bytes=0-1' }), env);
    expect(response.status).toBe(404);
  });
});

describe('the Worker', () => {
  it('sends the clips through serveClip and the rest straight to the static files', async () => {
    const { env, seen } = assets();
    const video = await worker.fetch(clip({ Range: 'bytes=0-1' }), env);
    expect(video.status).toBe(206);
    const page = await worker.fetch(
      new Request('https://forzapaddock.racing/app/', { headers: { Range: 'bytes=0-1' } }),
      env,
    );
    // A page is not cut: the static answer goes out as it came.
    expect(page.status).toBe(200);
    expect(seen.at(-1)?.headers.get('Range')).toBe('bytes=0-1');
  });
});
