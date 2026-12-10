#!/usr/bin/env bash
# Finds the Northwind 365 resources in the resource group and exports their names:
#   ACR_NAME, ACR_LOGIN_SERVER, APP_SERVICE_NAME, APP_SERVICE_HOST_NAME, APP_IDENTITY_NAME,
#   PR_IDENTITY_NAME, SQL_SERVER_NAME, PREVIEW_SQL_SERVER_NAME, APP_INSIGHTS_NAME
#
# It looks them up by type (and, where main.bicep makes two of a type, by the name main.bicep
# gives them), not from the outputs of the last deployment: a failed deployment has no outputs,
# and a release or a rollback must still work after one.
#
# In GitHub Actions (GITHUB_ENV set) they are appended to $GITHUB_ENV for the later steps.
# Locally, it prints export lines:  eval "$(infra/scripts/azure-context.sh)"
#
# Needs: AZURE_RESOURCE_GROUP. Optional: PROJECT_NAME (default northwind365, as in .github/.env).
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

require_env AZURE_RESOURCE_GROUP
project=${PROJECT_NAME:-northwind365}
[[ "$project" =~ ^[a-z0-9]+$ ]] || fail "PROJECT_NAME '$project' must be lowercase letters and digits."

# No 2>/dev/null: a login or authorisation error must show as itself.
resources=$(az resource list --resource-group "$AZURE_RESOURCE_GROUP" --query "[].[type, name]" --output tsv) \
  || fail "Could not list the resources in '$AZURE_RESOURCE_GROUP' (the az error is above)."

# The one resource of a type whose name matches an extended regex (anchored).
# Fails if there is none, or more than one.
find_one() {
  local type=$1 pattern=$2 matches count
  matches=$(printf '%s\n' "$resources" | awk -F '\t' -v t="$type" 'tolower($1) == tolower(t) { print $2 }' \
    | grep -E "^$pattern\$" || true)
  count=$(printf '%s' "$matches" | grep -c . || true)
  if [ "$count" -ne 1 ]; then
    fail "Expected one $type named like '$pattern' in '$AZURE_RESOURCE_GROUP', found $count${matches:+: $(printf '%s' "$matches" | tr '\n' ' ')}. Has the infrastructure been deployed? Run the main-infra workflow (or infra/scripts/deploy-infra.sh) first."
  fi
  printf '%s\n' "$matches"
}

# Names as main.bicep makes them, ending in its 4-character suffix.
suffix='[a-z0-9]{4}'
acr_name=$(find_one Microsoft.ContainerRegistry/registries "acr$project$suffix")
app_service_name=$(find_one Microsoft.Web/sites "app-$project-$suffix")
app_identity_name=$(find_one Microsoft.ManagedIdentity/userAssignedIdentities "id-$project-app-$suffix")
pr_identity_name=$(find_one Microsoft.ManagedIdentity/userAssignedIdentities "id-$project-pr-$suffix")
sql_server_name=$(find_one Microsoft.Sql/servers "sql-$project-$suffix")
preview_sql_server_name=$(find_one Microsoft.Sql/servers "sql-$project-preview-$suffix")
app_insights_name=$(find_one Microsoft.Insights/components "appi-$project-$suffix")

acr_login_server=$(az acr show --resource-group "$AZURE_RESOURCE_GROUP" --name "$acr_name" \
  --query loginServer --output tsv) \
  || fail "Could not read the login server of $acr_name (the az error is above)."
app_service_host_name=$(az webapp show --resource-group "$AZURE_RESOURCE_GROUP" --name "$app_service_name" \
  --query defaultHostName --output tsv) \
  || fail "Could not read the host name of $app_service_name (the az error is above)."

emit() {
  local name=$1 value=$2
  [ -n "$value" ] || fail "$name is empty."
  case "$value" in
    *[!A-Za-z0-9._:/@%+=-]*) fail "$name has an unexpected character in '$value'." ;;
  esac
  if [ -n "${GITHUB_ENV:-}" ]; then
    printf '%s=%s\n' "$name" "$value" >> "$GITHUB_ENV"
    log "$name=$value"
  else
    printf 'export %s=%q\n' "$name" "$value"
  fi
}

emit ACR_NAME "$acr_name"
emit ACR_LOGIN_SERVER "$acr_login_server"
emit APP_SERVICE_NAME "$app_service_name"
emit APP_SERVICE_HOST_NAME "$app_service_host_name"
emit APP_IDENTITY_NAME "$app_identity_name"
emit PR_IDENTITY_NAME "$pr_identity_name"
emit SQL_SERVER_NAME "$sql_server_name"
emit PREVIEW_SQL_SERVER_NAME "$preview_sql_server_name"
emit APP_INSIGHTS_NAME "$app_insights_name"
