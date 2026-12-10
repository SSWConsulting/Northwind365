#!/usr/bin/env bash
# Deletes the preview of a PR: slot pr-<n>, database northwind-pr-<n> and the image tags pr-<n>-*.
# Safe to run again, or for a PR that never had a preview.
#   infra/scripts/pr-env-down.sh <pr-number>
#
# Needs: AZURE_RESOURCE_GROUP and the names from azure-context.sh, IMAGE_NAME (.github/.env).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

[ $# -eq 1 ] && [[ "$1" =~ ^[1-9][0-9]*$ ]] || fail "Usage: pr-env-down.sh <pr-number>"
pr=$1
require_env AZURE_RESOURCE_GROUP ACR_NAME APP_SERVICE_NAME PREVIEW_SQL_SERVER_NAME IMAGE_NAME

slot="pr-$pr"
database="northwind-pr-$pr"

# Each listing on its own line, so set -e stops on an az error: an error is not "nothing there".
slots=$(pr_slots)
databases=$(pr_databases)
all_tags=$(pr_image_tags)

# The slot first, so nothing is connected to the database when it goes.
if printf '%s\n' "$slots" | grep -qx "$slot"; then
  log "Deleting slot $slot"
  retry_on_conflict az webapp deployment slot delete --resource-group "$AZURE_RESOURCE_GROUP" --name "$APP_SERVICE_NAME" \
    --slot "$slot" --only-show-errors --output none
else
  log "No slot $slot"
fi

if printf '%s\n' "$databases" | grep -qx "$database"; then
  log "Deleting database $database"
  az sql db delete --resource-group "$AZURE_RESOURCE_GROUP" --server "$PREVIEW_SQL_SERVER_NAME" \
    --name "$database" --yes --only-show-errors --output none
else
  log "No database $database"
fi

tags=$(printf '%s\n' "$all_tags" | grep -E "^pr-$pr-" || true)
if [ -z "$tags" ]; then
  log "No image tags pr-$pr-*"
fi
while IFS= read -r tag; do
  [ -n "$tag" ] || continue
  log "Removing tag $IMAGE_NAME:$tag"
  # Untag rather than delete the manifest, in case another tag shares it. The daily
  # clean-up (pr-env-sweep.sh) deletes manifests left with no tag.
  az acr repository untag --name "$ACR_NAME" --image "$IMAGE_NAME:$tag" --only-show-errors --output none \
    || log "::warning::Could not remove the tag $IMAGE_NAME:$tag"
done <<EOF
$tags
EOF

log "Preview of PR #$pr removed."
