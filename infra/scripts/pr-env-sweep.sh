#!/usr/bin/env bash
# Daily clean-up of PR previews that the close workflow missed:
# 1. Every PR that still has a pr-<n> slot, a northwind-pr-<n> database or a pr-<n>-* image tag
#    is looked up on GitHub. If it is closed (or gone), pr-env-down.sh removes its preview.
# 2. For open PRs, image tags other than the one the slot runs are removed once they are a day old.
# 3. Manifests with no tag left are deleted once they are a day old.
# Anything it cannot check (a GitHub API error) is left alone. Safe to run at any time.
#   infra/scripts/pr-env-sweep.sh
#
# Needs: the names from azure-context.sh, IMAGE_NAME, gh with GH_TOKEN, and GITHUB_REPOSITORY (owner/name).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

require_env AZURE_RESOURCE_GROUP ACR_NAME APP_SERVICE_NAME PREVIEW_SQL_SERVER_NAME IMAGE_NAME GITHUB_REPOSITORY
here="$(dirname "${BASH_SOURCE[0]}")"
min_age_seconds=86400

slots=$(pr_slots)
databases=$(pr_databases)
tags=$(pr_image_tags)

numbers=$(
  {
    printf '%s\n' "$slots" | sed -nE 's/^pr-([0-9]+)$/\1/p'
    printf '%s\n' "$databases" | sed -nE 's/^northwind-pr-([0-9]+)$/\1/p'
    printf '%s\n' "$tags" | sed -nE 's/^pr-([0-9]+)-.*$/\1/p'
  } | sort -un
)

# PR state: open, closed, gone (404) or unknown (any other error).
pr_state() {
  local out
  if out=$(gh api "repos/$GITHUB_REPOSITORY/pulls/$1" --jq .state 2>&1); then
    printf '%s\n' "$out"
  elif printf '%s' "$out" | grep -q 'HTTP 404'; then
    echo gone
  else
    log "::warning::Could not read PR #$1: $out"
    echo unknown
  fi
}

open_prs=""
for pr in $numbers; do
  state=$(pr_state "$pr")
  case "$state" in
    open)
      log "PR #$pr is open; keeping its preview."
      open_prs="$open_prs $pr"
      ;;
    closed | gone)
      log "PR #$pr is $state; removing its preview."
      "$here/pr-env-down.sh" "$pr"
      ;;
    *) log "PR #$pr: state '$state'; leaving it alone." ;;
  esac
done

# Image clean-up works on the manifest list, with the tags and age of each manifest.
manifests=$(az acr manifest list-metadata --registry "$ACR_NAME" --name "$IMAGE_NAME" --output json 2>/dev/null || echo '[]')

# Ages are compared with jq; a time it cannot parse counts as new, so it is kept.
old_filter='def age: (.lastUpdateTime // "" | sub("\\.[0-9]+Z$"; "Z") | try (now - fromdateiso8601) catch 0);'

for pr in $open_prs; do
  deployed=$(slot_linux_fx_version "pr-$pr" 2>/dev/null | sed -n 's/^DOCKER|.*:\(pr-[0-9]*-[^:]*\)$/\1/p' || true)
  if [ -z "$deployed" ]; then
    log "PR #$pr has no running slot; keeping its image tags."
    continue
  fi
  stale=$(jq -r --arg prefix "pr-$pr-" --arg keep "$deployed" --argjson min "$min_age_seconds" \
    "$old_filter"' .[] | select(age > $min) | (.tags // [])[] | select(startswith($prefix) and . != $keep)' <<<"$manifests")
  for tag in $stale; do
    log "Removing old tag $IMAGE_NAME:$tag (PR #$pr runs $deployed)"
    az acr repository untag --name "$ACR_NAME" --image "$IMAGE_NAME:$tag" --only-show-errors --output none \
      || log "::warning::Could not remove the tag $IMAGE_NAME:$tag"
  done
done

# Untagged manifests. build-image.sh pushes single manifests, so an untagged one is a leftover.
# If an index ever shows up, its children are untagged too: then delete nothing.
if jq -e 'any(.[]; (.mediaType // "") | test("index|manifest\\.list"))' <<<"$manifests" >/dev/null; then
  log "::warning::$IMAGE_NAME has a multi-platform index; not deleting untagged manifests."
else
  # Re-read: the untags above left more manifests without a tag.
  manifests=$(az acr manifest list-metadata --registry "$ACR_NAME" --name "$IMAGE_NAME" --output json 2>/dev/null || echo '[]')
  untagged=$(jq -r --argjson min "$min_age_seconds" \
    "$old_filter"' .[] | select(((.tags // []) | length) == 0 and age > $min) | .digest' <<<"$manifests")
  for digest in $untagged; do
    log "Deleting untagged manifest $IMAGE_NAME@$digest"
    az acr manifest delete --registry "$ACR_NAME" --name "$IMAGE_NAME@$digest" --yes --only-show-errors --output none \
      || log "::warning::Could not delete $IMAGE_NAME@$digest"
  done
fi

log "Sweep done."
