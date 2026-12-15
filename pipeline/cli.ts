import { updateFixtures } from './commands/fixtures';
import { checkPlaylistWatch } from './commands/playlist-watch';
import { readPublicStatuses, runSourceAlerts } from './commands/source-alerts';
import { gitHubIssues } from './health/github';
import { sync, type InputMode } from './commands/sync';
import { validate } from './commands/validate';

const HELP = `Usage: pnpm <command> [options]

  sync             Read the sources and regenerate data/ (public) and .cache/preview/
    --source=a,b     only these sources (the others reuse their last good snapshot)
    --offline        reuse files in .cache/raw instead of downloading
    --fixtures       run on test fixtures (implies --dry-run)
    --dry-run        do not write anything
    --accept-drop    accept a large drop in rows (intentional clean-up by the tuner)
    --public-only    skip sources without publication permission (scheduled workflow)
  fixtures:update  Download fresh samples into pipeline/__fixtures__ [--source=a,b]
  validate         Validate sources.yaml, manual data, generated data and i18n keys
  playlist:watch   Print "watch" while the next playlist week is due, "late" while it is over
                   due or only provisional (ADR-0027), else "idle"; the reason goes to stderr
                   (used by the sync workflow)
    --now=<iso>      pretend it is this time, e.g. --now=2026-12-03T15:00:00Z
  source-alerts    Open, update or close the GitHub issue of each public source that has been
                   degraded or failing for more than 24 h (used by the sync workflow; needs
                   GH_TOKEN and GITHUB_REPOSITORY, which GitHub Actions provides)
    --dry-run        only print what would change (lists the open issues when a token is set)
    --now=<iso>      pretend it is this time
`;

/** Where the issue links point when GITHUB_REPOSITORY is not set (a local dry run). */
const DEFAULT_REPO = 'danielversiani/fh-hub';

function nowFrom(value: string | undefined): Date {
  const now = value ? new Date(value) : new Date();
  if (Number.isNaN(now.getTime())) throw new Error(`--now: not a date: ${value}`);
  return now;
}

function parseFlags(args: string[]) {
  const flags = new Map<string, string | true>();
  for (const arg of args) {
    const [key = '', value] = arg.replace(/^--/, '').split('=');
    flags.set(key, value ?? true);
  }
  const source = flags.get('source');
  return {
    // PowerShell turns "a,b" into "a b", so accept both separators.
    sourceIds: typeof source === 'string' ? source.split(/[,\s]+/).filter(Boolean) : undefined,
    has: (name: string) => flags.has(name),
    value: (name: string) => {
      const value = flags.get(name);
      return typeof value === 'string' ? value : undefined;
    },
  };
}

async function main(): Promise<number> {
  const [command, ...args] = process.argv.slice(2);
  const flags = parseFlags(args);

  switch (command) {
    case 'sync': {
      const mode: InputMode = flags.has('fixtures')
        ? 'fixtures'
        : flags.has('offline')
          ? 'offline'
          : 'live';
      const { ok } = await sync({
        sourceIds: flags.sourceIds,
        mode,
        dryRun: flags.has('dry-run'),
        acceptDrop: flags.has('accept-drop'),
        publicOnly: flags.has('public-only'),
      });
      return ok ? 0 : 1;
    }
    case 'fixtures':
      await updateFixtures(flags.sourceIds);
      return 0;
    case 'validate': {
      const errors = validate();
      for (const e of errors) console.error(`✗ ${e}`);
      console.log(errors.length ? `\n${errors.length} problem(s) found` : '✓ everything valid');
      return errors.length ? 1 : 0;
    }
    case 'playlist-watch': {
      const { state, reason } = checkPlaylistWatch(nowFrom(flags.value('now')));
      console.error(`playlist: ${reason}`);
      console.log(state);
      return 0;
    }
    case 'source-alerts': {
      const dryRun = flags.has('dry-run');
      const repo = process.env.GITHUB_REPOSITORY;
      const token = process.env.GH_TOKEN ?? process.env.GITHUB_TOKEN;
      if (!dryRun && !(repo && token)) {
        throw new Error('source-alerts needs GH_TOKEN and GITHUB_REPOSITORY (or --dry-run)');
      }
      await runSourceAlerts({
        statuses: readPublicStatuses(),
        client:
          repo && token
            ? gitHubIssues({ repo, token, apiUrl: process.env.GITHUB_API_URL })
            : undefined,
        repo: repo ?? DEFAULT_REPO,
        assignee: process.env.GITHUB_REPOSITORY_OWNER,
        now: nowFrom(flags.value('now')),
        dryRun,
      });
      return 0;
    }
    default:
      console.log(HELP);
      return command ? 1 : 0;
  }
}

main().then(
  (code) => {
    process.exitCode = code;
  },
  (error: unknown) => {
    console.error(error);
    process.exitCode = 1;
  },
);
