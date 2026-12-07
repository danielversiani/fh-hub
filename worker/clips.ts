import type { Env } from './types';

/**
 * The app page's clips (public/app/clips/*.mp4) pass through the Worker only to answer byte ranges.
 * Safari and iPhones ask for a video in pieces ("Range: bytes=0-1", then more) and do not play it
 * when the server answers with the whole file, which is what the static assets did (checked
 * 2026-12-07: 200 and the full body for a Range request). The file served is still the static one
 * from ./dist; the Worker only cuts the piece that was asked for.
 */
export const CLIPS_PREFIX = '/app/clips/';

/** A byte range, both ends included. */
export interface ByteRange {
  start: number;
  end: number;
}

/**
 * Reads a Range header for a file of `size` bytes. Returns the range, 'unsatisfiable' when it starts
 * past the end, or null to send the whole file: no header, another unit, several ranges or a range
 * that makes no sense (RFC 9110 lets a server ignore those).
 */
export function parseRange(
  header: string | null,
  size: number,
): ByteRange | 'unsatisfiable' | null {
  if (!header) return null;
  const match = /^bytes=(\d*)-(\d*)$/.exec(header.trim());
  if (!match) return null;
  const [, first = '', last = ''] = match;
  if (first === '' && last === '') return null;
  if (first === '') {
    const suffix = Number(last);
    if (suffix === 0 || size === 0) return 'unsatisfiable';
    return { start: Math.max(0, size - suffix), end: size - 1 };
  }
  const start = Number(first);
  if (start >= size) return 'unsatisfiable';
  const end = last === '' ? size - 1 : Math.min(Number(last), size - 1);
  if (end < start) return null;
  return { start, end };
}

/** The bytes start..end (both included) of a stream, read only as far as needed. */
export function sliceStream(
  body: ReadableStream<Uint8Array>,
  start: number,
  end: number,
): ReadableStream<Uint8Array> {
  const reader = body.getReader();
  let position = 0;
  return new ReadableStream<Uint8Array>({
    async pull(controller) {
      for (;;) {
        const { done, value } = await reader.read();
        if (done) {
          controller.close();
          return;
        }
        const from = position;
        position += value.length;
        if (position <= start) continue;
        const a = Math.max(0, start - from);
        const b = Math.min(value.length, end + 1 - from);
        if (b > a) controller.enqueue(value.subarray(a, b));
        if (position > end) {
          controller.close();
          await reader.cancel();
        }
        return;
      }
    },
    cancel(reason) {
      return reader.cancel(reason);
    },
  });
}

/** Serves a clip, answering a Range header with 206 and the piece asked for. */
export async function serveClip(request: Request, env: Env): Promise<Response> {
  if (request.method !== 'GET' && request.method !== 'HEAD') return env.ASSETS.fetch(request);
  // The static file in full; the piece is cut here.
  const forwarded = new Headers(request.headers);
  forwarded.delete('Range');
  forwarded.delete('If-Range');
  const asset = await env.ASSETS.fetch(
    new Request(request.url, { method: 'GET', headers: forwarded }),
  );
  if (asset.status !== 200 || !asset.body) return asset;

  const head = request.method === 'HEAD';
  const headers = new Headers(asset.headers);
  headers.set('Accept-Ranges', 'bytes');
  const wanted = request.headers.get('Range');
  const ifRange = request.headers.get('If-Range');
  if (!wanted || (ifRange !== null && ifRange !== asset.headers.get('ETag'))) {
    return new Response(head ? null : asset.body, { status: 200, headers });
  }

  // The size: from Content-Length, or by reading the file when the header is missing.
  let body: ReadableStream<Uint8Array> = asset.body;
  let size = Number(asset.headers.get('Content-Length') ?? NaN);
  if (!Number.isFinite(size)) {
    const bytes = new Uint8Array(await asset.arrayBuffer());
    size = bytes.length;
    body = new Response(bytes).body as ReadableStream<Uint8Array>;
  }

  const range = parseRange(wanted, size);
  if (range === null) {
    return new Response(head ? null : body, { status: 200, headers });
  }
  if (range === 'unsatisfiable') {
    await body.cancel();
    headers.set('Content-Range', `bytes */${size}`);
    headers.delete('Content-Length');
    return new Response(null, { status: 416, headers });
  }
  headers.set('Content-Range', `bytes ${range.start}-${range.end}/${size}`);
  headers.set('Content-Length', String(range.end - range.start + 1));
  if (head) {
    await body.cancel();
    return new Response(null, { status: 206, headers });
  }
  return new Response(
    withLength(sliceStream(body, range.start, range.end), range.end - range.start + 1),
    { status: 206, headers },
  );
}

type FixedLength = new (length: number) => TransformStream<Uint8Array, Uint8Array>;

/**
 * On Cloudflare, a streamed body goes out without its Content-Length unless it passes through a
 * FixedLengthStream (a Workers global). Elsewhere (tests, the local server) the stream is used as is.
 */
function withLength(
  stream: ReadableStream<Uint8Array>,
  length: number,
): ReadableStream<Uint8Array> {
  const Fixed = (globalThis as { FixedLengthStream?: FixedLength }).FixedLengthStream;
  if (!Fixed) return stream;
  const fixed = new Fixed(length);
  void stream.pipeTo(fixed.writable).catch(() => undefined);
  return fixed.readable;
}
