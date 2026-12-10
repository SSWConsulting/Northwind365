#!/usr/bin/env bash
# Decides whether a release must deploy the infrastructure first. Prints "true" or "false" on stdout
# (and sets the step output "changed").
#   infra/scripts/infra-changed.sh <commit>
#
# It compares <commit> with the commit of the last successful release from a push to main, not with
# the previous commit: GitHub cancels a release that is still waiting when a newer one queues, and
# a release can fail after its infrastructure job, so the previous commit's changes may never have
# been deployed. When it cannot tell (no successful release yet, an API or git error), it says
# "true": deploy-infra.sh is idempotent, so an extra deployment costs only time.
#
# Infrastructure inputs: everything under infra/ except Markdown, .github/.env, and the release
# workflow itself (it runs the infrastructure job).
#
# Needs: gh with GH_TOKEN (actions: read), GITHUB_REPOSITORY, and a git checkout with an "origin" remote.
# Optional: RELEASE_WORKFLOW (default main-build-and-deploy.yml), RELEASE_BRANCH (default main).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

[ $# -eq 1 ] && [[ "$1" =~ ^[0-9a-f]{40}$ ]] || fail "Usage: infra-changed.sh <40-character commit sha>"
head=$1
require_env GITHUB_REPOSITORY
workflow=${RELEASE_WORKFLOW:-main-build-and-deploy.yml}
branch=${RELEASE_BRANCH:-main}

answer() {
  log "$2"
  set_output changed "$1"
  printf '%s\n' "$1"
  exit 0
}

if ! base=$(gh api "repos/$GITHUB_REPOSITORY/actions/workflows/$workflow/runs?branch=$branch&event=push&status=success&per_page=1" \
  --jq '.workflow_runs[0].head_sha // ""'); then
  answer true "::warning::Could not read the last successful release (the error is above); deploying the infrastructure to be safe."
fi
if [ -z "$base" ]; then
  answer true "No successful release from a push to $branch yet; deploying the infrastructure."
fi
[[ "$base" =~ ^[0-9a-f]{40}$ ]] || answer true "::warning::Unexpected commit '$base' from the API; deploying the infrastructure to be safe."
if [ "$base" = "$head" ]; then
  answer false "The last successful release was this commit; the infrastructure is up to date."
fi

# Fetching one commit by its sha is enough: git diff compares the two trees.
if ! git cat-file -e "$base^{commit}" 2>/dev/null && ! git fetch --quiet --no-tags --depth=1 origin "$base"; then
  answer true "::warning::Could not fetch $base, the last released commit; deploying the infrastructure to be safe."
fi
if ! files=$(git diff --name-only "$base" "$head"); then
  answer true "::warning::Could not compare $base with $head; deploying the infrastructure to be safe."
fi

changed=$(printf '%s\n' "$files" | grep -E '^(infra/|\.github/\.env$|\.github/workflows/main-build-and-deploy\.yml$)' \
  | grep -vE '\.md$' || true)
if [ -n "$changed" ]; then
  log "Infrastructure inputs changed since the last release (${base:0:7}):"
  printf '%s\n' "$changed" | sed 's/^/  /' >&2
  answer true "Deploying the infrastructure first."
fi
answer false "No infrastructure input changed since the last release (${base:0:7}); skipping the infrastructure deployment."
