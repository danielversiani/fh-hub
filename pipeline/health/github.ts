import { z } from 'zod';
import type { AlertIssue } from './source-alerts';

/**
 * The few GitHub REST calls the source alerts need, with the workflow's own token (no other
 * secret). `fetch` is injected so the tests never touch the network.
 */
export interface IssueClient {
  /** Open issues (not pull requests) with this label. */
  listOpen(label: string): Promise<AlertIssue[]>;
  /** Creates the label when the repository does not have it yet. */
  ensureLabel(label: { name: string; color: string; description: string }): Promise<void>;
  create(issue: {
    title: string;
    body: string;
    labels: string[];
    assignees: string[];
  }): Promise<number>;
  update(issue: number, fields: { title: string; body: string }): Promise<void>;
  comment(issue: number, body: string): Promise<void>;
  close(issue: number): Promise<void>;
}

type Fetch = (url: string, init?: RequestInit) => Promise<Response>;

const ListedIssue = z.object({
  number: z.number().int().positive(),
  title: z.string(),
  body: z.string().nullable().optional(),
  /** Present on pull requests, which the issues API lists too. */
  pull_request: z.unknown().optional(),
});
const CreatedIssue = z.object({ number: z.number().int().positive() });

export class GitHubError extends Error {
  constructor(
    readonly status: number,
    method: string,
    path: string,
    detail: string,
  ) {
    super(`GitHub ${method} ${path}: HTTP ${status}${detail ? ` (${detail})` : ''}`);
    this.name = 'GitHubError';
  }
}

export function gitHubIssues(options: {
  /** `owner/name`. */
  repo: string;
  token: string;
  apiUrl?: string;
  fetch?: Fetch;
}): IssueClient {
  const api = (options.apiUrl ?? 'https://api.github.com').replace(/\/$/, '');
  const doFetch: Fetch = options.fetch ?? ((url, init) => fetch(url, init));
  const repoPath = `/repos/${options.repo}`;

  async function call(method: string, path: string, body?: unknown): Promise<unknown> {
    const response = await doFetch(`${api}${path}`, {
      method,
      headers: {
        accept: 'application/vnd.github+json',
        authorization: `Bearer ${options.token}`,
        'user-agent': 'fh-hub-sync',
        'x-github-api-version': '2022-11-28',
        ...(body === undefined ? {} : { 'content-type': 'application/json' }),
      },
      ...(body === undefined ? {} : { body: JSON.stringify(body) }),
    });
    if (!response.ok) {
      const detail = (await response.text().catch(() => '')).slice(0, 200);
      throw new GitHubError(response.status, method, path, detail);
    }
    return response.status === 204 ? undefined : response.json();
  }

  return {
    async listOpen(label) {
      // One page is enough: at most one alert issue per source (fewer than 100 sources).
      const query = new URLSearchParams({ state: 'open', labels: label, per_page: '100' });
      const items = z.array(ListedIssue).parse(await call('GET', `${repoPath}/issues?${query}`));
      return items
        .filter((i) => i.pull_request === undefined)
        .map((i) => ({ number: i.number, title: i.title, body: i.body ?? '' }));
    },
    async ensureLabel(label) {
      try {
        await call('GET', `${repoPath}/labels/${encodeURIComponent(label.name)}`);
      } catch (error) {
        if (!(error instanceof GitHubError && error.status === 404)) throw error;
        await call('POST', `${repoPath}/labels`, label);
      }
    },
    async create(issue) {
      return CreatedIssue.parse(await call('POST', `${repoPath}/issues`, issue)).number;
    },
    async update(issue, fields) {
      await call('PATCH', `${repoPath}/issues/${issue}`, fields);
    },
    async comment(issue, body) {
      await call('POST', `${repoPath}/issues/${issue}/comments`, { body });
    },
    async close(issue) {
      await call('PATCH', `${repoPath}/issues/${issue}`, {
        state: 'closed',
        state_reason: 'completed',
      });
    },
  };
}
