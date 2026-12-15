import type { SourceStatus } from '../schema/entities';

/**
 * Source alerts (ARCHITECTURE §6, RUNBOOK §2): once a source has been `degraded` or `failing`
 * for more than a day, the scheduled sync opens a GitHub issue for it, assigned to the repository
 * owner, keeps it up to date while the problem lasts and closes it when the source is healthy
 * again. Everything here is pure; pipeline/health/github.ts talks to GitHub.
 *
 * The issue text is for the owner, so it is in PT-BR (ADR-0011 covers docs and code, not alerts).
 */

/** PRODUCT §9: no source failing for more than 24 h. */
export const ALERT_AFTER_MS = 24 * 60 * 60 * 1000;

export const ALERT_LABEL = {
  name: 'alerta de fonte',
  color: 'd73a4a',
  description: 'Aberta pelo sync: uma fonte está com problema há mais de 24 h. Fecha sozinha.',
};

const SITE_STATUS_URL = 'https://forzapaddock.racing/status/';
const RUNBOOK_ANCHOR = 'docs/RUNBOOK.md#2-alerta-fonte-x-falhando';
/** Source errors can quote whole header rows; the issue only needs the start. */
const MAX_ERROR_CHARS = 1500;

/** Each alert issue carries its source id in a hidden marker, so a renamed issue still matches. */
const marker = (sourceId: string) => `<!-- fh-hub:source-alert:${sourceId} -->`;
const MARKER_RE = /<!-- fh-hub:source-alert:([a-z0-9][a-z0-9-]*) -->/;

export const alertSourceOf = (body: string): string | undefined => MARKER_RE.exec(body)?.[1];

/**
 * The `unhealthySince` of a source that is unhealthy in this sync: carried over while it stays
 * unhealthy, else this sync's time. A status written before the field existed counts from now.
 */
export function unhealthySince(previous: SourceStatus | undefined, now: string): string {
  return previous && previous.status !== 'healthy' && previous.unhealthySince
    ? previous.unhealthySince
    : now;
}

/** An open issue of the alert label, as GitHub lists it. */
export interface AlertIssue {
  number: number;
  title: string;
  body: string;
}

export type AlertAction =
  | { kind: 'open'; sourceId: string; title: string; body: string }
  | { kind: 'update'; sourceId: string; issue: number; title: string; body: string }
  | { kind: 'close'; sourceId: string; issue: number; comment: string };

/** Brazil has had no daylight saving time since 2019: Brasília is always UTC−3. */
const BRASILIA_OFFSET_MS = -3 * 60 * 60 * 1000;

/** `07/12/2026 às 05:34 (horário de Brasília)`. */
export function brasiliaTime(iso: string): string {
  const d = new Date(Date.parse(iso) + BRASILIA_OFFSET_MS);
  const two = (n: number) => String(n).padStart(2, '0');
  return (
    `${two(d.getUTCDate())}/${two(d.getUTCMonth() + 1)}/${d.getUTCFullYear()} às ` +
    `${two(d.getUTCHours())}:${two(d.getUTCMinutes())} (horário de Brasília)`
  );
}

/**
 * The error inside a code block: it is text from the source (a tuner's column titles), so no
 * mention, link or formatting in it may come alive in the issue. The fence is longer than any
 * run of backticks in the text.
 */
function codeBlock(text: string): string {
  const clipped =
    text.length > MAX_ERROR_CHARS ? `${text.slice(0, MAX_ERROR_CHARS)}…` : text || '(sem mensagem)';
  const longest = Math.max(0, ...(clipped.match(/`+/g) ?? []).map((run) => run.length));
  const fence = '`'.repeat(Math.max(3, longest + 1));
  return `${fence}text\n${clipped}\n${fence}`;
}

export const alertTitle = (status: SourceStatus) => `Fonte com problema: ${status.name}`;

/**
 * The issue body. It holds no "last checked" time, so it only changes when the problem changes
 * and the issue is not edited at every sync.
 */
export function alertBody(status: SourceStatus, repo: string): string {
  const what =
    status.status === 'degraded'
      ? 'ela abriu, mas mudou de formato ou perdeu muitas linhas de uma vez (`degraded`).'
      : 'ela não abriu ou não pôde ser lida (`failing`).';
  const site = status.usedSnapshot
    ? `O site continua mostrando os últimos dados bons dela (${status.records} registros), sem as mudanças feitas na fonte desde então.`
    : 'Ela não tem dados bons guardados, então está fora do site.';
  const since = status.unhealthySince
    ? `desde ${brasiliaTime(status.unhealthySince)}`
    : 'há mais de 24 h';
  return [
    marker(status.id),
    `A fonte **${status.name}** está com problema ${since}: ${what}`,
    '',
    site,
    '',
    `- Fonte: ${status.url}`,
    `- Situação de todas as fontes: ${SITE_STATUS_URL}`,
    '',
    'Erro no último sync:',
    '',
    codeBlock(status.error ?? ''),
    '',
    `**O que fazer:** peça ao Claude (ou a quem cuida do código) para consertar, citando esta issue. O passo a passo está no [RUNBOOK §2](https://github.com/${repo}/blob/main/${RUNBOOK_ANCHOR}).`,
    '',
    'Esta issue acompanha a fonte a cada sync e fecha sozinha quando ela voltar ao normal.',
    '',
  ].join('\n');
}

/**
 * What to do with the alert issues, given the statuses of the last sync and the open issues of
 * the alert label. Stable order (duplicates by issue number, then by source id), so a run is
 * repeatable. An unhealthy source with an open issue keeps it even when its `unhealthySince` is
 * recent (it came back and broke again between two checks).
 */
export function planSourceAlerts(
  statuses: readonly SourceStatus[],
  openIssues: readonly AlertIssue[],
  now: Date,
  repo: string,
): AlertAction[] {
  const actions: AlertAction[] = [];
  const bySource = new Map<string, AlertIssue>();
  for (const issue of [...openIssues].sort((a, b) => a.number - b.number)) {
    const sourceId = alertSourceOf(issue.body);
    if (!sourceId) continue; // labelled by hand: not ours to close
    const kept = bySource.get(sourceId);
    if (kept) {
      actions.push({
        kind: 'close',
        sourceId,
        issue: issue.number,
        comment: `Duplicada de #${kept.number}.`,
      });
    } else bySource.set(sourceId, issue);
  }

  const nowIso = now.toISOString();
  const statusIds = new Set(statuses.map((s) => s.id));
  for (const status of [...statuses].sort((a, b) => a.id.localeCompare(b.id))) {
    const issue = bySource.get(status.id);
    if (status.status === 'healthy') {
      if (issue) {
        actions.push({
          kind: 'close',
          sourceId: status.id,
          issue: issue.number,
          comment: `A fonte voltou ao normal (sync de ${brasiliaTime(nowIso)}). Fechando esta issue.`,
        });
      }
      continue;
    }
    const title = alertTitle(status);
    const body = alertBody(status, repo);
    if (issue) {
      // Already alerted: keep the text current (an edit does not notify anyone).
      if (issue.title !== title || issue.body !== body) {
        actions.push({ kind: 'update', sourceId: status.id, issue: issue.number, title, body });
      }
    } else if (
      status.unhealthySince &&
      now.getTime() - Date.parse(status.unhealthySince) > ALERT_AFTER_MS
    ) {
      actions.push({ kind: 'open', sourceId: status.id, title, body });
    }
  }

  for (const [sourceId, issue] of [...bySource].sort(([a], [b]) => a.localeCompare(b))) {
    if (statusIds.has(sourceId)) continue;
    actions.push({
      kind: 'close',
      sourceId,
      issue: issue.number,
      comment:
        'A fonte saiu do sync (foi desligada ou removida em `data/sources.yaml`). Fechando esta issue.',
    });
  }
  return actions;
}
