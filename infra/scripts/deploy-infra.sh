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
# After a deployment it reads both images again and fails if either is not what it read before.
#
# Needs: AZURE_RESOURCE_GROUP. Optional: DEPLOYMENT_NAME (default northwind365-main), PROJECT_NAME (main.bicep's projectName).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

mode=create
case "${1:-}" in
  "") ;;
  --what-if) mode=what-if ;;
  -h | --help)
    sed -n '2,13p' "$0"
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

# Sets img_production and img_staging to the images the slots run now. img_staging is empty when
# the slot does not exist (the first deployment may have failed half way). Called in this shell,
# not in $(...), so set -e stops the script on an az error: reading "nothing" by mistake would
# reset a slot to the placeholder.
read_images() {
  local slots
  img_production=$(slot_linux_fx_version production)
  slots=$(az webapp deployment slot list --resource-group "$AZURE_RESOURCE_GROUP" --name "$APP_SERVICE_NAME" \
    --query "[].name" --output tsv)
  img_staging=""
  if printf '%s\n' "$slots" | sed 's|.*/||' | grep -qx staging; then
    img_staging=$(slot_linux_fx_version staging)
  fi
}

site_image=""
staging_image=""
if [ -n "$APP_SERVICE_NAME" ]; then
  read_images
  site_image=$img_production
  staging_image=$img_staging
  log "Keeping the running images: production '${site_image:-<placeholder>}', staging '${staging_image:-<placeholder>}'"
else
  log "No web app yet: the slots start on the placeholder image until the first release."
fi

# Only pass the images that exist; an empty one falls back to the Bicep default (placeholder).
# Positional parameters rather than an array, so an empty list is fine under bash 3.2 and set -u.
set -- --resource-group "$AZURE_RESOURCE_GROUP" --name "$deployment" --template-file "$template" --only-show-errors
if [ -n "$site_image" ]; then set -- "$@" --parameters siteLinuxFxVersion="$site_image"; fi
if [ -n "$staging_image" ]; then set -- "$@" --parameters stagingLinuxFxVersion="$staging_image"; fi
# The names azure-context.sh looks for are built from PROJECT_NAME (.github/.env), so main.bicep
# must build them from the same value. Unset: main.bicep's default (northwind365).
if [ -n "${PROJECT_NAME:-}" ]; then set -- "$@" --parameters projectName="$PROJECT_NAME"; fi

log "az deployment group $mode --name $deployment"
az deployment group "$mode" "$@"

# The release workflow runs this in the same concurrency group as every release, so nothing should
# have changed an image meanwhile. Check anyway: an image that changed while the deployment ran
# (a release from a terminal, a manual change) may have been put back to the old one by this
# deployment, or may now differ from what the release tested. Either way someone must look.
if [ "$mode" = create ] && [ -n "$APP_SERVICE_NAME" ]; then
  read_images
  site_after=$img_production
  staging_after=$img_staging
  changed=false
  if [ -n "$site_image" ] && [ "$site_after" != "$site_image" ]; then
    log "::error::Production's image changed during the deployment: it was '$site_image' and is now '$site_after'."
    changed=true
  fi
  if [ -n "$staging_image" ] && [ "$staging_after" != "$staging_image" ]; then
    log "::error::Staging's image changed during the deployment: it was '$staging_image' and is now '$staging_after'."
    changed=true
  fi
  if [ "$changed" = true ]; then
    fail "Something changed a slot's image while the infrastructure deployed. Check which image each slot should run, then re-run main-build-and-deploy (or swap back; see infra/README.md, Rollback)."
  fi
  log "The slots still run the images they ran before the deployment."
fi
