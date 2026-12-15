import fs from 'node:fs';
import path from 'node:path';
import type { IssueClient } from '../health/github';
import { ALERT_LABEL, planSourceAlerts, type AlertAction } from '../health/source-alerts';
import { generatedDir } from '../paths';
import { generatedFile, SourceStatus } from '../schema/entities';

/** The statuses of the last public sync (data/generated/sources-status.json). */
export function readPublicStatuses(): SourceStatus[] {
  const file = path.join(generatedDir('public'), 'sources-status.json');
  if (!fs.existsSync(file)) throw new Error(`${file} not found: run pnpm sync first`);
  const { items } = generatedFile(SourceStatus).parse(JSON.parse(fs.readFileSync(file, 'utf8')));
  // An empty list would close every alert: something is wrong with the file, not the sources.
  if (!items.length) throw new Error(`${file} lists no source`);
  return items;
}

function describe(action: AlertAction): string {
  switch (action.kind) {
    case 'open':
      return `open an issue for ${action.sourceId}`;
    case 'update':
      return `update #${action.issue} (${action.sourceId})`;
    case 'close':
      return `close #${action.issue} (${action.sourceId}): ${action.comment}`;
  }
}

/**
 * Opens, updates and closes the alert issues for the statuses of the last sync (RUNBOOK §2).
 * Without a client (a dry run with no token) no issue is known to be open.
 */
export async function runSourceAlerts(options: {
  statuses: readonly SourceStatus[];
  client?: IssueClient;
  /** `owner/name`, for the links in the issue text. */
  repo: string;
  /** Who the new issues are assigned to (GitHub notifies them). */
  assignee?: string;
  now: Date;
  dryRun: boolean;
  log?: (line: string) => void;
}): Promise<AlertAction[]> {
  const log = options.log ?? ((line: string) => console.log(line));
  const { client } = options;
  const issues = client ? await client.listOpen(ALERT_LABEL.name) : [];
  const unhealthy = options.statuses.filter((s) => s.status !== 'healthy');
  log(
    `source alerts: ${unhealthy.length} unhealthy source(s)` +
      (unhealthy.length ? ` (${unhealthy.map((s) => s.id).join(', ')})` : '') +
      `, ${issues.length} alert issue(s) open`,
  );
  const actions = planSourceAlerts(options.statuses, issues, options.now, options.repo);
  let labelReady = false;
  for (const action of actions) {
    log(`${options.dryRun ? 'would ' : ''}${describe(action)}`);
    if (options.dryRun || !client) {
      if (action.kind !== 'close') log(`\n# ${action.title}\n\n${action.body}`);
      continue;
    }
    switch (action.kind) {
      case 'open': {
        if (!labelReady) await client.ensureLabel(ALERT_LABEL);
        labelReady = true;
        const issue = await client.create({
          title: action.title,
          body: action.body,
          labels: [ALERT_LABEL.name],
          assignees: options.assignee ? [options.assignee] : [],
        });
        log(`  opened #${issue}`);
        break;
      }
      case 'update':
        await client.update(action.issue, { title: action.title, body: action.body });
        break;
      case 'close':
        await client.comment(action.issue, action.comment);
        await client.close(action.issue);
        break;
    }
  }
  if (!actions.length) log('source alerts: nothing to change');
  return actions;
}
