import { handleCollab } from './collab';
import type { Env } from './types';

/**
 * The site's Worker. The site itself stays static (ADR-0002): every page is a file from ./dist,
 * served by Cloudflare without running this code (`run_worker_first` in wrangler.jsonc only sends
 * `/api/*` here). The one exception is where collaborators' laps arrive (ADR-0021 step 5).
 */
export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const { pathname } = new URL(request.url);
    if (pathname.startsWith('/api/collab/') || pathname === '/api/collab') {
      return handleCollab(request, env);
    }
    return env.ASSETS.fetch(request);
  },
};
