#!/usr/bin/env bash
# Scheduled data sync, run by .github/workflows/sync.yml (ARCHITECTURE §5).
#
# 1. A full sync of the public sources; data/ is committed and pushed when it changed.
# 2. While the next weekly playlist is due or late (`pnpm playlist:watch`), the run stays up:
#    it reads forza.net's playlist every 30 min and repeats the full sync every 2 h. GitHub
#    starts the hourly schedule only a few times a day (8 h apart on average, sometimes 20+ h),
#    which kept a new week off the site for a day (RUNBOOK §1b). Once the week is late, the
#    30-min passes also read the backups that fill it in provisionally (ADR-0027); the watch
#    goes on until forza.net's own table has the week.
# 3. Close to the job's time limit, if the week is still pending, it starts the next run itself.
# After every pass, `pnpm source-alerts` opens, updates or closes the GitHub issue of each source
# that has been degraded or failing for more than 24 h (ARCHITECTURE §6, RUNBOOK §2).
set -euo pipefail

BRANCH="${GITHUB_REF_NAME:-main}"
SOURCES="${SOURCES:-}"
# In seconds. The SYNC_* variables only exist to try the loop quickly (RUNBOOK §1b).
PLAYLIST_EVERY="${SYNC_PLAYLIST_EVERY:-$((30 * 60))}"
FULL_EVERY="${SYNC_FULL_EVERY:-$((2 * 60 * 60))}"
# sync.yml's timeout-minutes leaves room for the last pass after this.
BUDGET="${SYNC_BUDGET:-$((5 * 60 * 60))}"
started=$(date +%s)
failed=0

git config user.name "fh-hub-bot"
git config user.email "41898282+github-actions[bot]@users.noreply.github.com"

# Each pass starts from the newest commit: code or data may have been pushed meanwhile.
refresh() {
  git fetch -q --depth=1 origin "$BRANCH" || return 1
  git reset -q --hard FETCH_HEAD || return 1
  pnpm install --frozen-lockfile --prefer-offline > /dev/null || return 1
}

# Sync ('' = every source), validate, and push data/ when it changed. Every step is checked
# by hand: `set -e` does not apply inside a function called from `if`.
sync_once() {
  local args=(--public-only)
  [ -n "$1" ] && args+=(--source="$1")
  timeout 15m pnpm sync "${args[@]}" || return 1
  pnpm validate || return 1
  if [ -z "$(git status --porcelain data)" ]; then
    echo "No data changes."
    return 0
  fi
  git add data || return 1
  git commit -q -m "chore(data): sync $(date -u +'%Y-%m-%d %H:%M') UTC" || return 1
  git push -q origin "HEAD:$BRANCH" || return 1
}

# The alert issues follow sources-status.json as this pass left it. Only on main: a run on a
# test branch must not open issues. A failure here also ends the run red, so it is not missed.
alert() {
  [ "$BRANCH" = main ] || return 0
  if ! pnpm -s source-alerts; then
    echo "::warning::Could not update the source alert issues; the next pass tries again."
    failed=1
  fi
}

# A failed pass (a source down, a push that lost a race) is retried by the next one; the run
# still ends red so the failure shows in GitHub Actions.
pass() {
  echo "::group::Sync ${1:-all sources} ($(date -u +'%H:%M') UTC)"
  if ! { refresh && sync_once "$1"; }; then
    echo "::warning::Sync of ${1:-all sources} failed; the next pass tries again."
    failed=1
  fi
  alert
  echo "::endgroup::"
}

pass "$SOURCES"

# A manual run for chosen sources, or on another branch, does a single pass.
if [ -n "$SOURCES" ] || [ "$BRANCH" != main ]; then exit "$failed"; fi

# idle, watch or late (the reason goes to the log); a failure counts as idle.
watch_state() { pnpm -s playlist:watch || echo idle; }
# What a 30-min pass reads: the official table, plus the backups once the week is late.
WATCH_SOURCES=forza-playlist
LATE_SOURCES=forza-playlist,forza-series,logikj-playlist

last_full=$(date +%s)
state=$(watch_state)
while [ "$state" = watch ] || [ "$state" = late ]; do
  if (($(date +%s) - started + PLAYLIST_EVERY > BUDGET)); then
    echo "The next playlist week is still pending: starting the next run."
    gh workflow run sync.yml --repo "$GITHUB_REPOSITORY" --ref "$BRANCH"
    break
  fi
  sleep "$PLAYLIST_EVERY"
  # The week may have turned over while sleeping.
  state=$(watch_state)
  if (($(date +%s) - last_full >= FULL_EVERY)); then
    pass ''
    last_full=$(date +%s)
  elif [ "$state" = late ]; then
    pass "$LATE_SOURCES"
  elif [ "$state" = watch ]; then
    pass "$WATCH_SOURCES"
  fi
  state=$(watch_state)
done
exit "$failed"
