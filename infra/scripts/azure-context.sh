#!/usr/bin/env bash
# Reads the outputs of the main infra deployment and exports them as environment variables,
# named in upper snake case: acrLoginServer -> ACR_LOGIN_SERVER, appServiceName -> APP_SERVICE_NAME.
#
# In GitHub Actions (GITHUB_ENV set) they are appended to $GITHUB_ENV for the later steps.
# Locally, it prints export lines:  eval "$(infra/scripts/azure-context.sh)"
#
# Needs: AZURE_RESOURCE_GROUP. Optional: DEPLOYMENT_NAME (default northwind365-main).
set -euo pipefail
# shellcheck source=infra/scripts/lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

require_env AZURE_RESOURCE_GROUP
deployment=${DEPLOYMENT_NAME:-northwind365-main}

outputs=$(az deployment group show --resource-group "$AZURE_RESOURCE_GROUP" --name "$deployment" \
  --query properties.outputs --output json 2>/dev/null) \
  || fail "No deployment '$deployment' in resource group '$AZURE_RESOURCE_GROUP'. Run the main-infra workflow (or infra/scripts/deploy-infra.sh) first."
[ "$outputs" != "null" ] || fail "Deployment '$deployment' has no outputs. Did it fail? Check it in the portal."

lines=$(printf '%s' "$outputs" | jq -r 'to_entries[] | "\(.key)=\(.value.value)"')
[ -n "$lines" ] || fail "Deployment '$deployment' has no outputs."

while IFS='=' read -r key value; do
  # camelCase -> UPPER_SNAKE_CASE
  name=$(printf '%s' "$key" | sed -E 's/([a-z0-9])([A-Z])/\1_\2/g' | tr '[:lower:]' '[:upper:]')
  case "$value" in
    *[!A-Za-z0-9._:/@%+=-]*) fail "Output $key has an unexpected character in '$value'." ;;
  esac
  if [ -n "${GITHUB_ENV:-}" ]; then
    printf '%s=%s\n' "$name" "$value" >> "$GITHUB_ENV"
    log "$name=$value"
  else
    printf 'export %s=%q\n' "$name" "$value"
  fi
done <<EOF
$lines
EOF
