#!/usr/bin/env bash
# Fails if a new PR preview would go over MAX_PR_SLOTS. A PR that already has a slot may always
# redeploy to it.
#   infra/scripts/pr-slot-cap.sh <pr-number>
#
# Sets the step output "full=true" (and "slots") only when the cap is really reached, so the
# workflow can say "no free slot" for that and report any other failure (an az error, a missing
# MAX_PR_SLOTS) as a failure with the run link.
#
# Needs: AZURE_RESOURCE_GROUP, APP_SERVICE_NAME (azure-context.sh), MAX_PR_SLOTS (.github/.env).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

[ $# -eq 1 ] && [[ "$1" =~ ^[1-9][0-9]*$ ]] || fail "Usage: pr-slot-cap.sh <pr-number>"
pr=$1
require_env AZURE_RESOURCE_GROUP APP_SERVICE_NAME MAX_PR_SLOTS
[[ "$MAX_PR_SLOTS" =~ ^[0-9]+$ ]] || fail "MAX_PR_SLOTS must be a number, not '$MAX_PR_SLOTS'."

# On its own line, so set -e stops on an az error instead of counting it as no slots.
slots=$(pr_slots)
if printf '%s\n' "$slots" | grep -qx "pr-$pr"; then
  log "pr-$pr already has a slot; redeploying to it."
  exit 0
fi

count=$(printf '%s' "$slots" | grep -c . || true)
if [ "$count" -ge "$MAX_PR_SLOTS" ]; then
  log "There are already $count PR previews (the limit is $MAX_PR_SLOTS):"
  printf '%s\n' "$slots" | sed 's/^/  /' >&2
  set_output full true
  set_output slots "$(printf '%s' "$slots" | tr '\n' ' ')"
  fail "No free PR preview slot. Close a PR with a preview (or run pr-close-delete-env for it), then try again."
fi
log "$count of $MAX_PR_SLOTS PR preview slots in use; pr-$pr gets a new one."
