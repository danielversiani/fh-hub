import { describe, expect, it } from 'vitest';
import { runSourceAlerts } from '../commands/source-alerts';
import type { SourceStatus } from '../schema/entities';
import { gitHubIssues, type IssueClient } from './github';
import {
  ALERT_AFTER_MS,
  ALERT_LABEL,
  alertBody,
  alertSourceOf,
  brasiliaTime,
  planSourceAlerts,
  unhealthySince,
  type AlertIssue,
} from './source-alerts';

const REPO = 'owner/repo';

const status = (over: Partial<SourceStatus> = {}): SourceStatus => ({
  id: 'noa-miyako',
  name: 'Noa Miyako (QQ Docs)',
  url: 'https://docs.qq.com/sheet/DYWZVRWR0dnh3aHhZ',
  permission: 'granted',
  public: true,
  status: 'healthy',
  records: 1353,
  usedSnapshot: false,
  ...over,
});

/** The real 2026-12-07 outage: bilingual column titles broke the header match. */
const noaDown = status({
  status: 'degraded',
  usedSnapshot: true,
  unhealthySince: '2026-12-07T08:34:50.000Z',
  error:
    '[noa-miyako/workbook/新车调校速递] header row not found; expected columns: 制造商, 车辆型号, 等级, 赛事, 竞争力, 调校师',
});

const at = (iso: string) => new Date(iso);
const issueFor = (s: SourceStatus, number = 7): AlertIssue => ({
  number,
  title: `Fonte com problema: ${s.name}`,
  body: alertBody(s, REPO),
});

describe('unhealthySince', () => {
  const now = '2026-12-08T10:00:00.000Z';
  it('starts now when the source was healthy or unknown', () => {
    expect(unhealthySince(undefined, now)).toBe(now);
    expect(unhealthySince(status({ status: 'healthy' }), now)).toBe(now);
  });
  it('is carried while the source stays unhealthy, even from degraded to failing', () => {
    expect(unhealthySince(noaDown, now)).toBe(noaDown.unhealthySince);
    expect(unhealthySince({ ...noaDown, status: 'failing' }, now)).toBe(noaDown.unhealthySince);
  });
  it('counts from now for a status written before the field existed', () => {
    expect(unhealthySince({ ...noaDown, unhealthySince: undefined }, now)).toBe(now);
  });
});

describe('planSourceAlerts', () => {
  it('waits 24 h before opening an issue', () => {
    const since = Date.parse(noaDown.unhealthySince!);
    expect(planSourceAlerts([noaDown], [], new Date(since + ALERT_AFTER_MS), REPO)).toEqual([]);
    const actions = planSourceAlerts([noaDown], [], new Date(since + ALERT_AFTER_MS + 1), REPO);
    expect(actions).toEqual([
      {
        kind: 'open',
        sourceId: 'noa-miyako',
        title: 'Fonte com problema: Noa Miyako (QQ Docs)',
        body: alertBody(noaDown, REPO),
      },
    ]);
  });

  it('would have flagged the Noa Miyako outage on its second day', () => {
    const [open] = planSourceAlerts([noaDown], [], at('2026-12-08T09:00:00Z'), REPO);
    expect(open?.kind).toBe('open');
    const body = open?.kind === 'open' ? open.body : '';
    expect(alertSourceOf(body)).toBe('noa-miyako');
    expect(body).toContain('desde 07/12/2026 às 05:34 (horário de Brasília)');
    expect(body).toContain('(`degraded`)');
    expect(body).toContain('últimos dados bons dela (1353 registros)');
    expect(body).toContain('```text\n[noa-miyako/workbook/新车调校速递] header row not found');
    expect(body).toContain('https://github.com/owner/repo/blob/main/docs/RUNBOOK.md#2-alerta');
  });

  it('never alerts a healthy source, nor one whose start is unknown', () => {
    const now = at('2026-12-20T00:00:00Z');
    expect(planSourceAlerts([status()], [], now, REPO)).toEqual([]);
    expect(planSourceAlerts([{ ...noaDown, unhealthySince: undefined }], [], now, REPO)).toEqual(
      [],
    );
  });

  it('leaves an up-to-date issue alone and edits it when the problem changes', () => {
    const now = at('2026-12-09T00:00:00Z');
    expect(planSourceAlerts([noaDown], [issueFor(noaDown)], now, REPO)).toEqual([]);
    const failing = { ...noaDown, status: 'failing' as const, error: 'HTTP 503 for https://…' };
    const [update] = planSourceAlerts([failing], [issueFor(noaDown)], now, REPO);
    expect(update).toMatchObject({ kind: 'update', issue: 7, sourceId: 'noa-miyako' });
    expect(update?.kind === 'update' && update.body).toContain('(`failing`)');
  });

  it('closes the issue once the source is healthy again', () => {
    const actions = planSourceAlerts(
      [status()],
      [issueFor(noaDown)],
      at('2026-12-14T23:57:00Z'),
      REPO,
    );
    expect(actions).toEqual([
      {
        kind: 'close',
        sourceId: 'noa-miyako',
        issue: 7,
        comment:
          'A fonte voltou ao normal (sync de 14/12/2026 às 20:57 (horário de Brasília)). Fechando esta issue.',
      },
    ]);
  });

  it('closes issues of sources no longer synced and duplicates, but not hand-made ones', () => {
    const gone = status({ id: 'old-sheet', name: 'Old sheet', status: 'failing' });
    const actions = planSourceAlerts(
      [noaDown],
      [
        issueFor(noaDown, 9),
        issueFor(noaDown, 7),
        issueFor(gone, 3),
        { number: 1, title: 'Hand-made', body: 'no marker' },
      ],
      at('2026-12-09T00:00:00Z'),
      REPO,
    );
    expect(actions.map((a) => [a.kind, a.sourceId, a.kind === 'open' ? 0 : a.issue])).toEqual([
      ['close', 'noa-miyako', 9],
      ['close', 'old-sheet', 3],
    ]);
    expect(actions[0]).toMatchObject({ comment: 'Duplicada de #7.' });
  });

  it('keeps an open issue for a source that broke again between two checks', () => {
    const recent = { ...noaDown, unhealthySince: '2026-12-08T23:00:00.000Z' };
    const actions = planSourceAlerts(
      [recent],
      [issueFor(noaDown)],
      at('2026-12-09T00:00:00Z'),
      REPO,
    );
    expect(actions).toMatchObject([{ kind: 'update', issue: 7 }]);
  });

  it('keeps text from the source inert inside a longer code fence', () => {
    const hostile = { ...noaDown, error: 'columns: ```\n@someone #12 [x](https://evil) ````' };
    const body = alertBody(hostile, REPO);
    expect(body).toContain('`````text\ncolumns: ```\n@someone #12 [x](https://evil) ````\n`````');
    expect(alertBody({ ...noaDown, error: 'x'.repeat(5000) }, REPO).length).toBeLessThan(2600);
  });

  it('says when a source has no data on the site', () => {
    const fresh = status({ status: 'failing', usedSnapshot: false, records: 0, error: 'boom' });
    expect(alertBody(fresh, REPO)).toContain('está fora do site');
  });
});

describe('brasiliaTime', () => {
  it('is UTC−3 all year (no daylight saving time since 2019)', () => {
    expect(brasiliaTime('2026-01-01T02:05:00Z')).toBe('31/12/2025 às 23:05 (horário de Brasília)');
    expect(brasiliaTime('2026-07-01T12:00:00Z')).toBe('01/07/2026 às 09:00 (horário de Brasília)');
  });
});

/** An in-memory repository: just enough of GitHub's issues for runSourceAlerts. */
function fakeIssues() {
  const issues: (AlertIssue & { open: boolean; labels: string[]; assignees: string[] })[] = [];
  const comments: [number, string][] = [];
  const labels: string[] = [];
  const client: IssueClient = {
    listOpen: async (label) =>
      issues
        .filter((i) => i.open && i.labels.includes(label))
        .map(({ number, title, body }) => ({ number, title, body })),
    ensureLabel: async (label) => {
      if (!labels.includes(label.name)) labels.push(label.name);
    },
    create: async (issue) => {
      const number = issues.length + 1;
      issues.push({ number, open: true, ...issue });
      return number;
    },
    update: async (number, fields) => {
      Object.assign(
        issues.find((i) => i.number === number)!,
        fields,
      );
    },
    comment: async (number, body) => {
      comments.push([number, body]);
    },
    close: async (number) => {
      issues.find((i) => i.number === number)!.open = false;
    },
  };
  return { client, issues, comments, labels };
}

describe('runSourceAlerts', () => {
  const run = (statuses: SourceStatus[], client: IssueClient, now: string, dryRun = false) =>
    runSourceAlerts({
      statuses,
      client,
      repo: REPO,
      assignee: 'owner',
      now: at(now),
      dryRun,
      log: () => {},
    });

  it('opens one issue, stays quiet while nothing changes, and closes it on recovery', async () => {
    const gh = fakeIssues();
    await run([noaDown], gh.client, '2026-12-08T09:00:00Z');
    expect(gh.labels).toEqual([ALERT_LABEL.name]);
    expect(gh.issues).toMatchObject([
      { number: 1, open: true, labels: [ALERT_LABEL.name], assignees: ['owner'] },
    ]);

    expect(await run([noaDown], gh.client, '2026-12-08T17:00:00Z')).toEqual([]);
    expect(gh.issues).toHaveLength(1);

    await run([status()], gh.client, '2026-12-14T23:57:00Z');
    expect(gh.issues[0]?.open).toBe(false);
    expect(gh.comments).toHaveLength(1);
  });

  it('changes nothing in a dry run', async () => {
    const gh = fakeIssues();
    const actions = await run([noaDown], gh.client, '2026-12-08T09:00:00Z', true);
    expect(actions.map((a) => a.kind)).toEqual(['open']);
    expect(gh.issues).toEqual([]);
  });
});

describe('gitHubIssues', () => {
  type Call = { url: string; method: string; body?: unknown; auth: string | null };
  const fakeFetch = (replies: Record<string, [number, unknown]>) => {
    const calls: Call[] = [];
    const fetch = async (url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET';
      const headers = new Headers(init?.headers);
      calls.push({
        url,
        method,
        auth: headers.get('authorization'),
        ...(init?.body ? { body: JSON.parse(String(init.body)) } : {}),
      });
      const key = `${method} ${url.replace('https://api.github.com', '')}`;
      const [code, json] = replies[key] ?? [200, {}];
      return new Response(code === 204 ? null : JSON.stringify(json), { status: code });
    };
    return { calls, fetch };
  };

  it('lists open issues of the label, without pull requests', async () => {
    const { calls, fetch } = fakeFetch({
      'GET /repos/owner/repo/issues?state=open&labels=alerta+de+fonte&per_page=100': [
        200,
        [
          { number: 4, title: 'A', body: 'x' },
          { number: 5, title: 'B', body: null },
          { number: 6, title: 'PR', body: '', pull_request: {} },
        ],
      ],
    });
    const gh = gitHubIssues({ repo: REPO, token: 't0k', fetch });
    expect(await gh.listOpen(ALERT_LABEL.name)).toEqual([
      { number: 4, title: 'A', body: 'x' },
      { number: 5, title: 'B', body: '' },
    ]);
    expect(calls[0]?.auth).toBe('Bearer t0k');
  });

  it('creates the label only when the repository lacks it', async () => {
    const { calls, fetch } = fakeFetch({
      'GET /repos/owner/repo/labels/alerta%20de%20fonte': [404, { message: 'Not Found' }],
      'POST /repos/owner/repo/labels': [201, {}],
    });
    await gitHubIssues({ repo: REPO, token: 't', fetch }).ensureLabel(ALERT_LABEL);
    expect(calls.map((c) => c.method)).toEqual(['GET', 'POST']);
    expect(calls[1]?.body).toEqual(ALERT_LABEL);
  });

  it('creates, edits, comments on and closes issues', async () => {
    const { calls, fetch } = fakeFetch({
      'POST /repos/owner/repo/issues': [201, { number: 12 }],
    });
    const gh = gitHubIssues({ repo: REPO, token: 't', fetch });
    const issue = { title: 'T', body: 'B', labels: ['l'], assignees: ['owner'] };
    expect(await gh.create(issue)).toBe(12);
    await gh.update(12, { title: 'T2', body: 'B2' });
    await gh.comment(12, 'C');
    await gh.close(12);
    expect(
      calls.map((c) => [c.method, c.url.replace('https://api.github.com', ''), c.body]),
    ).toEqual([
      ['POST', '/repos/owner/repo/issues', issue],
      ['PATCH', '/repos/owner/repo/issues/12', { title: 'T2', body: 'B2' }],
      ['POST', '/repos/owner/repo/issues/12/comments', { body: 'C' }],
      ['PATCH', '/repos/owner/repo/issues/12', { state: 'closed', state_reason: 'completed' }],
    ]);
  });

  it('fails loudly on an HTTP error', async () => {
    const { fetch } = fakeFetch({
      'POST /repos/owner/repo/issues': [403, { message: 'Resource not accessible by integration' }],
    });
    await expect(
      gitHubIssues({ repo: REPO, token: 't', fetch }).create({
        title: 'T',
        body: 'B',
        labels: [],
        assignees: [],
      }),
    ).rejects.toThrow(/HTTP 403.*not accessible/);
  });
});
