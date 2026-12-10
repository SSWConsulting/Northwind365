#!/usr/bin/env bash
# Guards a release, so it never goes backwards and never swaps in something it did not deploy.
#
#   infra/scripts/release-guard.sh forward <commit>
#     Fails unless the commit production runs now (its image tag sha-<commit>) is <commit> or an
#     ancestor of it, by the GitHub compare API. Production on the placeholder (or on any image
#     that is not a release) passes. An API error fails: when in doubt, nothing is released.
#     The release workflow runs it at the start of every job that deploys (infrastructure,
#     staging, the swap), so a re-run of an old run after a newer release stops there.
#
#   infra/scripts/release-guard.sh staging-image <image-ref>
#     Fails unless the staging slot is configured with exactly <image-ref>: the image this run
#     deployed to staging. A swap re-run after another release would otherwise swap in whatever
#     staging holds by then.
#
# Needs: AZURE_RESOURCE_GROUP. forward: gh with GH_TOKEN and GITHUB_REPOSITORY (owner/name), and
# APP_SERVICE_NAME, or it finds the one web app in the resource group (none yet: it passes).
# staging-image: APP_SERVICE_NAME (azure-context.sh).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

usage="Usage: release-guard.sh forward <commit> | release-guard.sh staging-image <image-ref>"
[ $# -eq 2 ] || fail "$usage"
mode=$1
require_env AZURE_RESOURCE_GROUP

case "$mode" in
  forward)
    commit=$2
    [[ "$commit" =~ ^[0-9a-f]{40}$ ]] || fail "'$commit' is not a 40-character commit SHA."
    require_env GITHUB_REPOSITORY
    if [ -z "${APP_SERVICE_NAME:-}" ]; then
      # The infrastructure job runs before azure-context.sh can (the resources may not all exist).
      apps=$(az webapp list --resource-group "$AZURE_RESOURCE_GROUP" --query "[].name" --output tsv) \
        || fail "Could not list the web apps in '$AZURE_RESOURCE_GROUP' (the az error is above)."
      count=$(printf '%s' "$apps" | grep -c . || true)
      if [ "$count" -eq 0 ]; then
        log "No web app in $AZURE_RESOURCE_GROUP yet, so nothing runs in production: releasing $commit."
        exit 0
      fi
      [ "$count" -eq 1 ] || fail "Expected at most one web app in $AZURE_RESOURCE_GROUP, found: $(printf '%s' "$apps" | tr '\n' ' ')"
      APP_SERVICE_NAME=$apps
    fi
    previous=$(slot_release_version production) \
      || fail "Could not read the image production runs (the az error is above)."
    if [ -z "$previous" ]; then
      log "Production runs no release yet (the placeholder): releasing $commit."
      exit 0
    fi
    if [ "$previous" = "$commit" ]; then
      log "Production already runs $commit: releasing it again."
      exit 0
    fi
    # base...head: "ahead" means head has commits base lacks and base is an ancestor of head.
    if ! status=$(gh api "repos/$GITHUB_REPOSITORY/compare/$previous...$commit" --jq .status); then
      fail "Could not compare production's release $previous with $commit on GitHub (the error is above), so not releasing: it cannot tell whether this goes backwards. Re-run the job when the GitHub API answers."
    fi
    case "$status" in
      ahead | identical)
        log "Production runs $previous, an ancestor of $commit ($status): releasing $commit."
        ;;
      *)
        fail "Not releasing $commit: production runs $previous, which is not an ancestor of it (GitHub compare: '$status'; 'behind' means production is newer). A release never goes backwards. If going back is intended, run main-build-and-deploy by hand with the image_tag input set to sha-<commit> (infra/README.md, Rollback)."
        ;;
    esac
    ;;
  staging-image)
    image=$2
    [[ "$image" == */*:* ]] || fail "'$image' is not a full image reference (<registry>/<name>:<tag>)."
    require_env APP_SERVICE_NAME
    actual=$(slot_linux_fx_version staging) \
      || fail "Could not read the image of the staging slot (the az error is above)."
    if [ "$actual" != "DOCKER|$image" ]; then
      fail "Not swapping: staging is configured with '${actual:-nothing}', not '$image', which this run deployed and tested. Another release has changed staging since. Start a new release (or a rollback with image_tag) instead of re-running this swap."
    fi
    log "Staging runs $image, the image this run deployed: swapping it in."
    ;;
  *) fail "$usage" ;;
esac
