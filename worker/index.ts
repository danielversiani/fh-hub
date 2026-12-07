import { CLIPS_PREFIX, serveClip } from './clips';
import { handleCollab } from './collab';
import type { Env } from './types';

/**
 * The site's Worker. The site itself stays static (ADR-0002): every page is a file from ./dist,
 * served by Cloudflare without running this code (`run_worker_first` in wrangler.jsonc only sends
 * `/api/*` and `/app/clips/*` here). The exceptions: where collaborators' laps arrive (ADR-0021
 * step 5), and the app page's videos, which need byte ranges to play on Safari and iPhones
 * (ADR-0012, update of 2026-12-07).
 */
export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const { pathname } = new URL(request.url);
    if (pathname.startsWith('/api/collab/') || pathname === '/api/collab') {
      return handleCollab(request, env);
    }
    if (pathname.startsWith(CLIPS_PREFIX)) return serveClip(request, env);
    return env.ASSETS.fetch(request);
  },
};
