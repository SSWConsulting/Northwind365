#!/usr/bin/env bash
# Daily clean-up of PR previews that the close workflow missed:
# 1. Every PR that still has a pr-<n> slot, a northwind-pr-<n> database or a pr-<n>-* image tag
#    is looked up on GitHub. If it is closed (or gone), pr-env-down.sh removes its preview.
# 2. For open PRs, image tags other than the one the slot runs are removed once they are a day old.
# 3. Manifests with no tag left are deleted once they are a day old, but only when the listing shows
#    at least one release tag (sha-*): if the CLI ever stopped returning tags, every release image
#    would look untagged, so in doubt nothing is deleted.
# 4. Every database on the preview server other than master and northwind-pr-<n> is reported as an
#    error and left alone: previews share one identity that is admin of that server, so a preview
#    could create one, and nothing else would ever remove it.
# Anything it cannot check (a GitHub API error) is left alone. One PR that fails to clean up does not
# stop the others: the sweep carries on, then exits 1 if anything failed or a stray database exists.
#   infra/scripts/pr-env-sweep.sh
#
# Needs: the names from azure-context.sh, IMAGE_NAME, gh with GH_TOKEN, and GITHUB_REPOSITORY (owner/name).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

require_env AZURE_RESOURCE_GROUP ACR_NAME APP_SERVICE_NAME PREVIEW_SQL_SERVER_NAME IMAGE_NAME GITHUB_REPOSITORY
here="$(dirname "${BASH_SOURCE[0]}")"
min_age_seconds=86400
problems=0

# Each listing on its own line, so set -e stops on an az error: an error is not "nothing there".
slots=$(pr_slots)
all_databases=$(preview_databases)
tags=$(pr_image_tags)

databases=$(printf '%s\n' "$all_databases" | grep -E '^northwind-pr-[1-9][0-9]*$' || true)
stray=$(printf '%s\n' "$all_databases" | grep -vE '^(master|northwind-pr-[1-9][0-9]*)$' | grep . || true)
for name in $stray; do
  log "::error::The preview SQL server $PREVIEW_SQL_SERVER_NAME has a database '$name' that is not a PR preview's. Nothing removes it, and it may cost money. Find out who made it, then delete it by hand (az sql db delete -g $AZURE_RESOURCE_GROUP -s $PREVIEW_SQL_SERVER_NAME -n '$name')."
  problems=$((problems + 1))
done

numbers=$(
  {
    printf '%s\n' "$slots" | sed -nE 's/^pr-([1-9][0-9]*)$/\1/p'
    printf '%s\n' "$databases" | sed -nE 's/^northwind-pr-([1-9][0-9]*)$/\1/p'
    printf '%s\n' "$tags" | sed -nE 's/^pr-([1-9][0-9]*)-.*$/\1/p'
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
      if ! "$here/pr-env-down.sh" "$pr"; then
        log "::warning::Could not remove the preview of PR #$pr; carrying on with the others."
        problems=$((problems + 1))
      fi
      ;;
    *) log "PR #$pr: state '$state'; leaving it alone." ;;
  esac
done

# Image clean-up works on the manifest list, with the tags and age of each manifest.
list_manifests() {
  az acr manifest list-metadata --registry "$ACR_NAME" --name "$IMAGE_NAME" --output json
}
if ! manifests=$(list_manifests); then
  log "::warning::Could not list the manifests of $IMAGE_NAME; skipping the image clean-up."
  problems=$((problems + 1))
  manifests=""
fi

# Ages are compared with jq; a time it cannot parse counts as new, so it is kept.
old_filter='def age: (.lastUpdateTime // "" | sub("\\.[0-9]+Z$"; "Z") | try (now - fromdateiso8601) catch 0);'

if [ -n "$manifests" ]; then
  for pr in $open_prs; do
    if ! printf '%s\n' "$slots" | grep -qx "pr-$pr"; then
      log "PR #$pr has no slot; keeping its image tags."
      continue
    fi
    if ! fx=$(slot_linux_fx_version "pr-$pr"); then
      log "::warning::Could not read the image of slot pr-$pr; keeping its image tags."
      problems=$((problems + 1))
      continue
    fi
    deployed=$(printf '%s\n' "$fx" | sed -n 's/^DOCKER|.*:\(pr-[1-9][0-9]*-[^:]*\)$/\1/p')
    if [ -z "$deployed" ]; then
      log "Slot pr-$pr does not run a PR image ('$fx'); keeping its image tags."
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
  # If an index ever shows up, its children are untagged too: then delete nothing. The same if any
  # manifest has no mediaType, because then an index cannot be ruled out.
  # Re-read: the untags above left more manifests without a tag.
  if ! manifests=$(list_manifests); then
    log "::warning::Could not list the manifests of $IMAGE_NAME again; not deleting untagged manifests."
    problems=$((problems + 1))
  elif ! jq -e 'all(.[]; (.mediaType // "") != "")' <<<"$manifests" >/dev/null; then
    log "::warning::Some manifests of $IMAGE_NAME have no mediaType, so an index cannot be ruled out; not deleting untagged manifests."
  elif jq -e 'any(.[]; .mediaType | test("index|manifest\\.list"))' <<<"$manifests" >/dev/null; then
    log "::warning::$IMAGE_NAME has a multi-platform index; not deleting untagged manifests."
  elif ! jq -e 'any(.[]; (.tags // []) | any(.[]; startswith("sha-")))' <<<"$manifests" >/dev/null; then
    # Before the first release this skips the clean-up every night; that costs a little storage.
    log "::warning::No manifest of $IMAGE_NAME shows a release tag (sha-*): either nothing has been released yet, or the listing no longer returns tags and every image would look untagged. Not deleting untagged manifests."
  else
    untagged=$(jq -r --argjson min "$min_age_seconds" \
      "$old_filter"' .[] | select(((.tags // []) | length) == 0 and age > $min) | .digest' <<<"$manifests")
    for digest in $untagged; do
      log "Deleting untagged manifest $IMAGE_NAME@$digest"
      az acr manifest delete --registry "$ACR_NAME" --name "$IMAGE_NAME@$digest" --yes --only-show-errors --output none \
        || log "::warning::Could not delete $IMAGE_NAME@$digest"
    done
  fi
fi

if [ "$problems" -gt 0 ]; then
  fail "Sweep done with $problems problem(s); see the errors and warnings above."
fi
log "Sweep done."
