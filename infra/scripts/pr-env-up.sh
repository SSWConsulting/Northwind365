#!/usr/bin/env bash
# Creates or updates the preview of a PR: database northwind-pr-<n> and slot pr-<n> running the image.
# Then waits until the slot serves the expected version.
#   infra/scripts/pr-env-up.sh <pr-number> <image-ref> [expected-version]
# expected-version defaults to $HEAD_SHA. Prints the preview URL (and sets the step output "url").
#
# Needs: AZURE_RESOURCE_GROUP and the names from azure-context.sh.
# Optional: DEPLOY_TIMEOUT_SECONDS (default 900).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

[ $# -ge 2 ] && [ $# -le 3 ] || fail "Usage: pr-env-up.sh <pr-number> <image-ref> [expected-version]"
pr=$1
image=$2
expected=${3:-${HEAD_SHA:-}}
timeout=${DEPLOY_TIMEOUT_SECONDS:-900}
[[ "$pr" =~ ^[1-9][0-9]*$ ]] || fail "'$pr' is not a PR number."
[[ "$image" == */*:* ]] || fail "'$image' is not a full image reference (<registry>/<name>:<tag>)."
[ -n "$expected" ] || fail "No expected version: pass it, or set HEAD_SHA."
require_env AZURE_RESOURCE_GROUP ACR_NAME APP_SERVICE_NAME PREVIEW_SQL_SERVER_NAME PR_IDENTITY_NAME APP_INSIGHTS_NAME

slot="pr-$pr"
template="$(dirname "${BASH_SOURCE[0]}")/../create-pr-environment.bicep"

# The image the slot ran before, if it exists. If it is the same image, the deployment below
# changes nothing and does not restart the slot.
before=""
slots=$(pr_slots)
if printf '%s\n' "$slots" | grep -qx "$slot"; then
  before=$(slot_linux_fx_version "$slot")
fi

log "Deploying $slot (database northwind-pr-$pr) with $image"
# A release can be swapping or deploying the infrastructure of the same site: retry on a conflict.
host=$(retry_on_conflict az deployment group create \
  --resource-group "$AZURE_RESOURCE_GROUP" \
  --name "pr-$pr-preview" \
  --template-file "$template" \
  --parameters \
  prNumber="$pr" \
  imageTag="$image" \
  imageName="${IMAGE_NAME:-northwind365}" \
  acrName="$ACR_NAME" \
  appServiceName="$APP_SERVICE_NAME" \
  previewSqlServerName="$PREVIEW_SQL_SERVER_NAME" \
  prIdentityName="$PR_IDENTITY_NAME" \
  appInsightsName="$APP_INSIGHTS_NAME" \
  --query properties.outputs.slotHostName.value --output tsv --only-show-errors)
[ -n "$host" ] || fail "The deployment did not return the slot's host name."

# A new image restarts the slot by itself; never restart it then, or the migrations are cut short.
# Same image as before (a re-run) and not serving it: restart it once.
if [ "$before" = "DOCKER|$image" ]; then
  served=$(curl --silent --fail --max-time 20 "https://$host/version.txt" 2>/dev/null | tr -d '[:space:]' || true)
  if [ "$served" != "$expected" ]; then
    log "$slot already had $image but serves '${served:-nothing}'; restarting it."
    az_webapp "$slot" restart --only-show-errors --output none
  fi
fi

if ! wait_for_version "$host" "$expected" "$timeout"; then
  print_container_logs "$slot"
  fail "$slot did not start $expected within ${timeout}s."
fi

url="https://$host"
set_output url "$url"
printf '%s\n' "$url"
