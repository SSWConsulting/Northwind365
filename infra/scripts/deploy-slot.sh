#!/usr/bin/env bash
# Points a slot at an image and waits until it serves the expected version.
#   infra/scripts/deploy-slot.sh <slot|production> <image-ref> <expected-version>
# Prints the slot URL on stdout (and sets the step output "url").
#
# Changing the image restarts the slot; the container's entrypoint migrates the database,
# then starts the app. If the image is already the one configured, the slot is restarted
# instead, unless it already serves the expected version.
# On timeout it prints the tail of the container logs and fails.
#
# Needs: AZURE_RESOURCE_GROUP, APP_SERVICE_NAME (azure-context.sh).
# Optional: DEPLOY_TIMEOUT_SECONDS (default 900).
set -euo pipefail
# shellcheck source=infra/scripts/lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

[ $# -eq 3 ] || fail "Usage: deploy-slot.sh <slot|production> <image-ref> <expected-version>"
slot=$1
image=$2
expected=$3
timeout=${DEPLOY_TIMEOUT_SECONDS:-900}
require_env AZURE_RESOURCE_GROUP APP_SERVICE_NAME
[[ "$image" == */*:* ]] || fail "'$image' is not a full image reference (<registry>/<name>:<tag>)."

host=$(slot_host "$slot")
[ -n "$host" ] || fail "Could not find the host name of $slot."
url="https://$host"

current=$(slot_linux_fx_version "$slot")
if [ "$current" != "DOCKER|$image" ]; then
  log "Setting $slot to $image (was ${current:-nothing})"
  az_webapp "$slot" config container set --container-image-name "$image" --only-show-errors --output none
else
  served=$(curl --silent --fail --max-time 20 "$url/version.txt" 2>/dev/null | tr -d '[:space:]' || true)
  if [ "$served" = "$expected" ]; then
    log "$slot already runs $image and serves $expected."
  else
    log "$slot already has $image configured but serves '${served:-nothing}'; restarting it."
    az_webapp "$slot" restart --only-show-errors --output none
  fi
fi

if ! wait_for_version "$host" "$expected" "$timeout"; then
  print_container_logs "$slot"
  fail "$slot did not start $expected within ${timeout}s."
fi

set_output url "$url"
printf '%s\n' "$url"
