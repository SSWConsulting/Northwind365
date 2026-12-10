#!/usr/bin/env bash
# Reads a PR again during a /deploy run, because the validate job's snapshot is minutes old by then.
#   infra/scripts/pr-recheck.sh <pr-number> <built-sha> <before-deploy|before-comment>
# Sets the step output "proceed" (true or false) and "reason" (open, closed or moved).
#
#   PR not open       removes its preview with pr-env-down.sh (the close workflow may already have
#                     run and found nothing, or GitHub may have cancelled it while it waited behind
#                     this run), then proceed=false. Exit 0: nothing failed.
#   head moved on     before-deploy: comments that <built-sha> is not deployed, then proceed=false,
#                     so an older /deploy never replaces a newer commit. before-comment: proceed=true;
#                     the preview is <built-sha> and the ready comment says so.
#   otherwise         proceed=true.
# Exits 1 if it cannot read the PR, comment, or remove the preview.
#
# Needs: gh with GH_TOKEN (pull-requests: write), GITHUB_REPOSITORY; for a closed PR also what
# pr-env-down.sh needs (azure-context.sh and .github/.env).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

[ $# -eq 3 ] && [[ "$1" =~ ^[1-9][0-9]*$ ]] && [[ "$2" =~ ^[0-9a-f]{40}$ ]] \
  || fail "Usage: pr-recheck.sh <pr-number> <built-sha (40 hex)> <before-deploy|before-comment>"
pr=$1
built=$2
when=$3
case "$when" in before-deploy | before-comment) ;; *) fail "Unknown stage '$when'." ;; esac
require_env GITHUB_REPOSITORY
here="$(dirname "${BASH_SOURCE[0]}")"

info=$(gh api "repos/$GITHUB_REPOSITORY/pulls/$pr" --jq '[.state, .head.sha] | @tsv') \
  || fail "Could not read PR #$pr again (the error is above)."
IFS=$'\t' read -r state head <<<"$info"
[[ "$head" =~ ^[0-9a-f]{40}$ ]] || fail "Unexpected head SHA '$head' for PR #$pr."

if [ "$state" != "open" ]; then
  log "PR #$pr is $state now; removing its preview."
  "$here/pr-env-down.sh" "$pr"
  set_output reason closed
  set_output proceed false
  exit 0
fi

if [ "$head" != "$built" ]; then
  if [ "$when" = before-deploy ]; then
    log "PR #$pr's head is now $head, not the built $built; not deploying."
    gh api "repos/$GITHUB_REPOSITORY/issues/$pr/comments" --silent \
      -f body="⏭️ Not deploying \`${built:0:7}\`: the PR head is now \`${head:0:7}\`. Comment \`/deploy\` again." \
      || fail "Could not comment on PR #$pr."
    set_output reason moved
    set_output proceed false
    exit 0
  fi
  log "PR #$pr's head moved on to $head while $built deployed; the preview runs $built."
fi

set_output reason open
set_output proceed true
log "PR #$pr is open; going ahead with $built."
