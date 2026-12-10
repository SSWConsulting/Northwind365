#!/usr/bin/env bash
# Swaps staging and production back after a release whose production smoke test failed, then
# checks that production serves the previous release: /version.txt is <previous-version> and
# /health answers 200. Fails if the swap or either check fails. It only swaps once and starts
# nothing else, so a rollback release that fails its smoke test cannot loop.
#   infra/scripts/swap-back.sh <previous-version>
#
# Needs: AZURE_RESOURCE_GROUP, APP_SERVICE_NAME, APP_SERVICE_HOST_NAME (azure-context.sh).
# Optional: DEPLOY_TIMEOUT_SECONDS (default 600) for the version check.
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

[ $# -eq 1 ] && [[ "$1" =~ ^[0-9a-f]{40}$ ]] || fail "Usage: swap-back.sh <previous-version (40-character commit sha)>"
previous=$1
timeout=${DEPLOY_TIMEOUT_SECONDS:-600}
require_env AZURE_RESOURCE_GROUP APP_SERVICE_NAME APP_SERVICE_HOST_NAME

# Before a retry after a conflict: a swap is not safe to run twice (the second undoes the first), so
# swap again only when the failed attempt left the slots as they were. Prints done when production
# already runs <previous> (the swap back went through), retry when production does not and staging
# does (nothing was swapped), and nothing, exiting 1, otherwise.
swap_back_retry_check() {
  local production staging
  production=$(slot_release_version production) || {
    log "Could not read the image of production (the az error is above)."
    return 1
  }
  if [ "$production" = "$previous" ]; then
    log "Production already runs $previous: the swap back went through."
    echo "done"
    return 0
  fi
  staging=$(slot_release_version staging) || {
    log "Could not read the image of the staging slot (the az error is above)."
    return 1
  }
  if [ "$staging" = "$previous" ]; then
    log "Staging still runs $previous and production '${production:-no release}': nothing was swapped."
    echo retry
    return 0
  fi
  log "::error::Not swapping again: production runs '${production:-no release}' and staging '${staging:-no release}'; neither is $previous. Something else changed the slots."
  return 1
}

log "Swapping staging and production back, so production runs $previous again"
retry_on_conflict --before-retry swap_back_retry_check -- \
  az webapp deployment slot swap --resource-group "$AZURE_RESOURCE_GROUP" --name "$APP_SERVICE_NAME" \
  --slot staging --target-slot production --only-show-errors \
  || fail "The swap back failed. Production may still run the failed release: swap by hand (infra/README.md, Rollback)."

wait_for_version "$APP_SERVICE_HOST_NAME" "$previous" "$timeout" \
  || fail "Swapped back, but production does not serve $previous. Check it now (infra/README.md, Rollback)."

health=""
for attempt in 1 2 3 4 5; do
  health=$(curl --silent --output /dev/null --max-time 20 --write-out '%{http_code}' \
    "https://$APP_SERVICE_HOST_NAME/health" || true)
  [ "$health" = 200 ] && break
  log "  /health answered '${health:-nothing}' (attempt $attempt of 5)"
  [ "$attempt" -eq 5 ] || sleep 15
done
[ "$health" = 200 ] \
  || fail "Swapped back to $previous, but https://$APP_SERVICE_HOST_NAME/health answers '${health:-nothing}', not 200."

log "Production is back on $previous: /version.txt matches and /health answers 200."
