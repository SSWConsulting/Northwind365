#!/usr/bin/env bash
# Smoke test for a rollback: the smoke test of the commit it rolls back to, not today's.
# Today's smoke-test.sh checks what today's code does; an older release can rightly fail it.
#
#   infra/scripts/rollback-smoke-test.sh check <commit>
#     Fails unless <commit> is in the default branch's history (so its code was reviewed and
#     merged, and may run here with Azure credentials).
#   infra/scripts/rollback-smoke-test.sh run <commit> <base-url>
#     The check above, then infra/scripts/smoke-test.sh as it was at <commit>, against <base-url>,
#     expecting version <commit>. If that commit has no smoke-test.sh, it only waits for
#     /version.txt to be <commit> and /health to answer 200, with a warning.
#
# Run it from the repository's checkout. It needs the history of the default branch: the release
# workflow checks out with fetch-depth 0 on a rollback; otherwise it tries to fetch it from origin.
# Needs: DEFAULT_BRANCH (for example main). Optional: SMOKE_TIMEOUT_SECONDS (default 600),
# RUNNER_TEMP (where the old infra/scripts folder is extracted).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

usage="Usage: rollback-smoke-test.sh check <commit> | rollback-smoke-test.sh run <commit> <base-url>"
[ $# -ge 2 ] || fail "$usage"
mode=$1
commit=$2
[[ "$commit" =~ ^[0-9a-f]{40}$ ]] || fail "'$commit' is not a 40-character commit SHA."
require_env DEFAULT_BRANCH
branch_ref="refs/remotes/origin/$DEFAULT_BRANCH"

# Fails unless the commit is the default branch's head or one of its ancestors.
check_on_default_branch() {
  if ! git cat-file -e "$commit^{commit}" 2>/dev/null || ! git rev-parse --verify --quiet "$branch_ref" >/dev/null; then
    log "Fetching $DEFAULT_BRANCH from origin to find $commit"
    if [ "$(git rev-parse --is-shallow-repository)" = true ]; then
      git fetch --no-tags --quiet --unshallow origin "+refs/heads/$DEFAULT_BRANCH:$branch_ref" \
        || fail "Could not fetch the history of $DEFAULT_BRANCH (the git error is above)."
    else
      git fetch --no-tags --quiet origin "+refs/heads/$DEFAULT_BRANCH:$branch_ref" \
        || fail "Could not fetch $DEFAULT_BRANCH (the git error is above)."
    fi
  fi
  git cat-file -e "$commit^{commit}" 2>/dev/null \
    || fail "Refusing the rollback: $commit is not a commit in this repository's $DEFAULT_BRANCH history."
  local status=0
  git merge-base --is-ancestor "$commit" "$branch_ref" || status=$?
  case "$status" in
    0) log "$commit is in the history of $DEFAULT_BRANCH." ;;
    1) fail "Refusing the rollback: $commit is not in the history of $DEFAULT_BRANCH. Only a release of $DEFAULT_BRANCH can be rolled back to." ;;
    *) fail "Refusing the rollback: could not tell whether $commit is in the history of $DEFAULT_BRANCH (git merge-base exit $status)." ;;
  esac
}

case "$mode" in
  check)
    [ $# -eq 2 ] || fail "$usage"
    check_on_default_branch
    ;;
  run)
    [ $# -eq 3 ] || fail "$usage"
    url=${3%/}
    check_on_default_branch
    if git cat-file -e "$commit:infra/scripts/smoke-test.sh" 2>/dev/null; then
      # The whole infra/scripts folder as it was then, so the old smoke test finds any file next to
      # it that it sources or runs.
      dir=$(mktemp -d "${RUNNER_TEMP:-${TMPDIR:-/tmp}}/rollback-smoke.XXXXXX")
      trap 'rm -rf "$dir"' EXIT
      git archive "$commit" infra/scripts | tar -x -C "$dir" \
        || fail "Could not extract infra/scripts as it was at $commit (the error is above)."
      log "Running the smoke test of $commit (infra/scripts/smoke-test.sh as it was then)"
      status=0
      bash "$dir/infra/scripts/smoke-test.sh" "$url" "$commit" || status=$?
      exit "$status"
    fi
    log "::warning::$commit has no infra/scripts/smoke-test.sh, so only /version.txt and /health are checked."
    host=${url#https://}
    host=${host%%/*}
    timeout=${SMOKE_TIMEOUT_SECONDS:-600}
    wait_for_version "$host" "$commit" "$timeout" || fail "$url does not serve $commit."
    deadline=$((SECONDS + timeout))
    while :; do
      health=$(curl --silent --output /dev/null --max-time 20 --write-out '%{http_code}' "$url/health" || true)
      [ "$health" = 200 ] && break
      [ "$SECONDS" -lt "$deadline" ] || fail "$url/health answers '${health:-nothing}', not 200."
      log "  /health answered '${health:-nothing}'; retrying in 15s"
      sleep 15
    done
    log "$url serves $commit and /health answers 200."
    ;;
  *) fail "$usage" ;;
esac
