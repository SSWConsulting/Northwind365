#!/usr/bin/env bash
# Deploys infra/main.bicep to the resource group as the deployment northwind365-main.
#   infra/scripts/deploy-infra.sh            create or update
#   infra/scripts/deploy-infra.sh --what-if  show what would change, change nothing
#
# The release pipeline owns the images the slots run. main.bicep has to send a linuxFxVersion,
# so this script reads the image each slot runs now and passes it back in: a redeploy never
# changes the running image, and what-if shows no image change. On the first deployment
# there is no site yet and main.bicep uses a placeholder image.
#
# Needs: AZURE_RESOURCE_GROUP. Optional: DEPLOYMENT_NAME (default northwind365-main).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

mode=create
case "${1:-}" in
  "") ;;
  --what-if) mode=what-if ;;
  -h | --help)
    sed -n '2,11p' "$0"
    exit 0
    ;;
  *) fail "Unknown argument '$1'. Usage: deploy-infra.sh [--what-if]" ;;
esac

require_env AZURE_RESOURCE_GROUP
deployment=${DEPLOYMENT_NAME:-northwind365-main}
template="$(dirname "${BASH_SOURCE[0]}")/../main.bicep"

# Find the web app from the resource group itself, not from the last deployment's outputs:
# a failed deployment has no outputs, and treating that as "no site" would reset the images.
apps=$(az webapp list --resource-group "$AZURE_RESOURCE_GROUP" --query "[].name" --output tsv)
app_count=$(printf '%s' "$apps" | grep -c . || true)
[ "$app_count" -le 1 ] || fail "Expected at most one web app in $AZURE_RESOURCE_GROUP, found: $apps"
APP_SERVICE_NAME=$apps

site_image=""
staging_image=""
if [ -n "$APP_SERVICE_NAME" ]; then
  site_image=$(slot_linux_fx_version production)
  # The staging slot may not exist if the first deployment failed half way.
  if az_webapp staging show --output none 2>/dev/null; then
    staging_image=$(slot_linux_fx_version staging)
  fi
  log "Keeping the running images: production '${site_image:-<placeholder>}', staging '${staging_image:-<placeholder>}'"
else
  log "No web app yet: the slots start on the placeholder image until the first release."
fi

# Only pass the images that exist; an empty one falls back to the Bicep default (placeholder).
# Positional parameters rather than an array, so an empty list is fine under bash 3.2 and set -u.
set -- --resource-group "$AZURE_RESOURCE_GROUP" --name "$deployment" --template-file "$template" --only-show-errors
if [ -n "$site_image" ]; then set -- "$@" --parameters siteLinuxFxVersion="$site_image"; fi
if [ -n "$staging_image" ]; then set -- "$@" --parameters stagingLinuxFxVersion="$staging_image"; fi

log "az deployment group $mode --name $deployment"
az deployment group "$mode" "$@"
