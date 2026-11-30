/**
 * The few Cloudflare Workers pieces the site's Worker uses, typed here so the project needs no
 * extra type package. They match the runtime's KV and static-assets bindings.
 */

export interface KvListResult {
  keys: { name: string; metadata?: unknown }[];
  list_complete: boolean;
  cursor?: string;
}

/** Cloudflare Workers KV (a subset). */
export interface KvStore {
  get(key: string): Promise<string | null>;
  put(
    key: string,
    value: string,
    options?: { metadata?: unknown; expirationTtl?: number },
  ): Promise<void>;
  delete(key: string): Promise<void>;
  list(options?: { prefix?: string; cursor?: string; limit?: number }): Promise<KvListResult>;
}

export interface Env {
  /** The built site (./dist), served as static files. */
  ASSETS: { fetch(request: Request): Promise<Response> };
  /** Collaborators' invites and the laps they send (ADR-0021, ADR-0025). */
  COLLAB: KvStore;
  /** The owner's key for the admin calls (a Worker secret; never in the repository). */
  COLLAB_ADMIN_KEY?: string;
  /**
   * Or the SHA-256 of that key, in hex (wrangler.jsonc `vars`). Safe to publish: the key is 256
   * random bits, so its hash cannot be turned back into it, and no dashboard secret is needed.
   */
  COLLAB_ADMIN_KEY_SHA256?: string;
}
