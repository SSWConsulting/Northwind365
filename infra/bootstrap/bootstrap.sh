#!/usr/bin/env bash
# One-time (and re-runnable) setup that lets GitHub Actions deploy Northwind 365 to Azure.
# See infra/README.md for the whole runbook.
#
# Usage: infra/bootstrap/bootstrap.sh [options]
#   --location <region>        Azure region (default: australiaeast)
#   --resource-group <name>    Resource group (default: Northwind365)
#   --repo <owner/name>        GitHub repository (default: SSWConsulting/Northwind365)
#   --app-name <name>          Entra app registration name (default: github-actions-northwind365)
#   --yes                      Do not ask for confirmation
#   -h, --help                 Show this help
#
# Uses the subscription currently selected in the Azure CLI (az account set -s <id> to change it).
# Needs: az (logged in), gh (logged in), jq.
# Permissions: Owner (or User Access Administrator + Contributor) on the subscription, the right to
# create app registrations in Entra ID, and admin on the GitHub repository.
#
# What it does, each step skipped or updated if already done:
#   1. Registers the resource providers, checks P0v3 Linux is offered in the region, creates the resource group.
#   2. Creates the app registration and service principal GitHub Actions logs in as, with federated
#      credentials for the GitHub environments staging, production and pr-preview (no client secret).
#   3. Gives the service principal, on the resource group only: Contributor, AcrPush, AcrDelete, and
#      Role Based Access Control Administrator limited by a condition to assigning AcrPull to service principals.
#   4. Creates the GitHub environments that do not exist yet (deployments from main only) and leaves
#      existing ones as they are, apart from adding the main branch policy. Sets the secrets
#      AZURE_CLIENT_ID, AZURE_TENANT_ID, AZURE_SUBSCRIPTION_ID and the variables AZURE_RESOURCE_GROUP,
#      AZURE_LOCATION. Creates AZURE_DEPLOY_ENABLED=false only if it does not exist: deployments stay
#      off until you have reviewed and deployed the infrastructure (infra/README.md), and a re-run
#      never changes the value you set.
set -euo pipefail

location=australiaeast
resource_group=Northwind365
repo=SSWConsulting/Northwind365
app_name=github-actions-northwind365
assume_yes=false

environments="staging production pr-preview"
providers="Microsoft.Web Microsoft.Sql Microsoft.ContainerRegistry Microsoft.ManagedIdentity Microsoft.OperationalInsights Microsoft.Insights"
issuer=https://token.actions.githubusercontent.com
audience=api://AzureADTokenExchange
acr_pull_role_id=7f951dda-4ed3-4680-a7ca-43fe172d538d

# Microsoft's "Constrain roles and principal types" template, for AcrPull and service principals
# (managed identities are service principals):
# https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples#example-constrain-acr-management
rbac_condition="((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {$acr_pull_role_id} AND @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {$acr_pull_role_id} AND @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}))"

usage() { sed -n '2,29p' "$0" | sed 's/^# \{0,1\}//'; }
log() { printf '%s\n' "$*" >&2; }
step() { printf '\n==> %s\n' "$*" >&2; }
fail() {
  printf 'ERROR: %s\n' "$*" >&2
  exit 1
}

while [ $# -gt 0 ]; do
  case "$1" in
    --location) location=${2:?--location needs a value}; shift 2 ;;
    --resource-group) resource_group=${2:?--resource-group needs a value}; shift 2 ;;
    --repo) repo=${2:?--repo needs a value}; shift 2 ;;
    --app-name) app_name=${2:?--app-name needs a value}; shift 2 ;;
    --yes) assume_yes=true; shift ;;
    -h | --help) usage; exit 0 ;;
    *) usage; fail "Unknown option: $1" ;;
  esac
done

for tool in az gh jq; do
  command -v "$tool" >/dev/null || fail "$tool is not installed."
done

# Run a command a few times: a new service principal takes a while to be visible to Azure RBAC.
retry() {
  local attempt=1
  until "$@"; do
    [ "$attempt" -lt 6 ] || return 1
    log "  not yet; retrying in $((attempt * 10))s"
    sleep $((attempt * 10))
    attempt=$((attempt + 1))
  done
}

# ---------------------------------------------------------------------------
step "Checking who you are"
account=$(az account show --output json) || fail "Run 'az login' first."
subscription_id=$(jq -r .id <<<"$account")
subscription_name=$(jq -r .name <<<"$account")
tenant_id=$(jq -r .tenantId <<<"$account")
az_user=$(jq -r .user.name <<<"$account")
gh auth status >/dev/null 2>&1 || fail "Run 'gh auth login' first."
gh_user=$(gh api user --jq .login)
is_admin=$(gh api "repos/$repo" --jq .permissions.admin 2>/dev/null || echo false)
[ "$is_admin" = "true" ] || fail "$gh_user is not an admin of $repo (needed to create environments, secrets and variables)."

cat >&2 <<EOF

Subscription:   $subscription_name ($subscription_id)
Tenant:         $tenant_id
Azure user:     $az_user
Resource group: $resource_group in $location
App reg.:       $app_name
GitHub repo:    $repo (as $gh_user)

EOF
if [ "$assume_yes" != true ]; then
  read -r -p "Set up this subscription and repository? [y/N] " answer
  case "$answer" in
    y | Y | yes | YES) ;;
    *) fail "Stopped. Nothing was changed." ;;
  esac
fi

# ---------------------------------------------------------------------------
step "1. Resource providers, region and resource group"
for ns in $providers; do
  state=$(az provider show --namespace "$ns" --query registrationState --output tsv 2>/dev/null || echo NotRegistered)
  if [ "$state" = "Registered" ]; then
    log "  $ns: registered"
  else
    log "  $ns: registering (this can take a few minutes)"
    az provider register --namespace "$ns" --wait --output none
  fi
done

# list-locations returns display names ("Australia East"); compare without spaces or case.
normalise() { tr -d ' ' | tr '[:upper:]' '[:lower:]'; }
wanted=$(printf '%s' "$location" | normalise)
if az appservice list-locations --sku P0V3 --linux-workers-enabled --query "[].name" --output tsv | normalise | grep -qx "$wanted"; then
  log "  P0v3 Linux is offered in $location"
else
  fail "P0v3 Linux App Service plans are not offered in $location. Pick another region (--location) or change planSku in infra/main.bicep."
fi

if [ "$(az group exists --name "$resource_group")" = "true" ]; then
  rg_location=$(az group show --name "$resource_group" --query location --output tsv)
  log "  Resource group $resource_group exists (in $rg_location)"
  [ "$rg_location" = "$location" ] || log "  Note: it is in $rg_location, not $location. Resources go to $rg_location."
  location=$rg_location
else
  az group create --name "$resource_group" --location "$location" --tags project=northwind365 --output none
  log "  Created resource group $resource_group"
fi
rg_id=$(az group show --name "$resource_group" --query id --output tsv)

# ---------------------------------------------------------------------------
step "2. App registration, service principal and federated credentials"
app_ids=$(az ad app list --display-name "$app_name" --query "[].appId" --output tsv)
app_count=$(printf '%s' "$app_ids" | grep -c . || true)
if [ "$app_count" -gt 1 ]; then
  fail "There are $app_count app registrations named '$app_name'. Delete the extras or pass --app-name."
elif [ "$app_count" -eq 1 ]; then
  client_id=$app_ids
  log "  Using app registration $app_name ($client_id)"
else
  client_id=$(az ad app create --display-name "$app_name" --sign-in-audience AzureADMyOrg --query appId --output tsv)
  log "  Created app registration $app_name ($client_id)"
fi

sp_id=$(az ad sp show --id "$client_id" --query id --output tsv 2>/dev/null || true)
if [ -z "$sp_id" ]; then
  sp_id=$(az ad sp create --id "$client_id" --query id --output tsv)
  log "  Created service principal ($sp_id)"
else
  log "  Using service principal ($sp_id)"
fi

tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

for env in $environments; do
  name="github-$env"
  subject="repo:$repo:environment:$env"
  jq -n --arg name "$name" --arg issuer "$issuer" --arg subject "$subject" --arg audience "$audience" \
    --arg description "GitHub Actions, $repo, environment $env" \
    '{name: $name, issuer: $issuer, subject: $subject, audiences: [$audience], description: $description}' \
    >"$tmp/$name.json"
  existing=$(az ad app federated-credential list --id "$client_id" --query "[?name=='$name'].subject" --output tsv)
  if [ -z "$existing" ]; then
    az ad app federated-credential create --id "$client_id" --parameters "@$tmp/$name.json" --output none
    log "  Created federated credential $name ($subject)"
  elif [ "$existing" != "$subject" ]; then
    az ad app federated-credential update --id "$client_id" --federated-credential-id "$name" \
      --parameters "@$tmp/$name.json" --output none
    log "  Updated federated credential $name to $subject"
  else
    log "  Federated credential $name exists ($subject)"
  fi
done

# ---------------------------------------------------------------------------
step "3. Role assignments on resource group $resource_group"
assign_role() {
  local role=$1 condition=${2:-}
  local existing
  existing=$(az role assignment list --assignee "$sp_id" --scope "$rg_id" --role "$role" --output json 2>/dev/null || echo '[]')
  if [ "$(jq length <<<"$existing")" -gt 0 ]; then
    if [ -n "$condition" ] && ! jq -e --arg c "$condition" 'any(.[]; .condition == $c)' <<<"$existing" >/dev/null; then
      log "  WARNING: '$role' is assigned, but not with the expected condition. Check it in the portal (Access control (IAM))."
    else
      log "  $role: already assigned"
    fi
    return 0
  fi
  if [ -n "$condition" ]; then
    retry az role assignment create --assignee-object-id "$sp_id" --assignee-principal-type ServicePrincipal \
      --scope "$rg_id" --role "$role" --condition "$condition" --condition-version 2.0 --output none
  else
    retry az role assignment create --assignee-object-id "$sp_id" --assignee-principal-type ServicePrincipal \
      --scope "$rg_id" --role "$role" --output none
  fi
  log "  $role: assigned"
}
assign_role Contributor
assign_role AcrPush
# Lets the PR clean-up workflows delete pr-* image tags.
assign_role AcrDelete
# Lets main.bicep give the two app identities AcrPull, and nothing else.
assign_role "Role Based Access Control Administrator" "$rbac_condition"

# ---------------------------------------------------------------------------
step "4. GitHub environments, secrets and variables on $repo"
# Create an environment only when it is missing. A PUT on an existing environment with only
# deployment_branch_policy could reset protection added later (required reviewers, a wait timer):
# GitHub's docs do not say that omitted fields are kept.
for env in $environments; do
  if out=$(gh api "repos/$repo/environments/$env" --jq '.deployment_branch_policy | tojson' 2>&1); then
    log "  Environment $env: exists; its protection rules are left as they are"
    case "$out" in
      *'"custom_branch_policies":true'*) custom=true ;;
      *) custom=false ;;
    esac
  elif printf '%s' "$out" | grep -q 'HTTP 404'; then
    gh api --method PUT "repos/$repo/environments/$env" --silent --input - <<'EOF'
{"deployment_branch_policy": {"protected_branches": false, "custom_branch_policies": true}}
EOF
    log "  Environment $env: created"
    custom=true
  else
    fail "Could not read the environment $env: $out"
  fi
  if [ "$custom" != true ]; then
    log "  WARNING: environment $env does not limit deployments to selected branches (deployment_branch_policy: $out)."
    log "           Set Deployment branches to 'Selected branches and tags' with only main (Settings > Environments > $env)."
    continue
  fi
  policies=$(gh api "repos/$repo/environments/$env/deployment-branch-policies" --jq '.branch_policies[] | "\(.type // "branch"):\(.name)"')
  if printf '%s\n' "$policies" | grep -qx 'branch:main'; then
    log "  Environment $env: deploys from main only"
  else
    gh api --method POST "repos/$repo/environments/$env/deployment-branch-policies" \
      -f name=main -f type=branch --silent
    log "  Environment $env: now deploys from main"
  fi
  others=$(printf '%s\n' "$policies" | grep -vx 'branch:main' | grep . || true)
  [ -z "$others" ] || log "  WARNING: environment $env also allows: $others. Remove them unless you meant to."
done

gh secret set AZURE_CLIENT_ID --repo "$repo" --body "$client_id"
gh secret set AZURE_TENANT_ID --repo "$repo" --body "$tenant_id"
gh secret set AZURE_SUBSCRIPTION_ID --repo "$repo" --body "$subscription_id"
gh variable set AZURE_RESOURCE_GROUP --repo "$repo" --body "$resource_group"
gh variable set AZURE_LOCATION --repo "$repo" --body "$location"
log "  Secrets AZURE_CLIENT_ID, AZURE_TENANT_ID, AZURE_SUBSCRIPTION_ID and variables AZURE_RESOURCE_GROUP, AZURE_LOCATION set"

# Never turn deployments on here: the infrastructure does not exist yet, or has not been reviewed.
if out=$(gh api "repos/$repo/actions/variables/AZURE_DEPLOY_ENABLED" --jq .value 2>&1); then
  log "  AZURE_DEPLOY_ENABLED exists ($out); left as it is"
elif printf '%s' "$out" | grep -q 'HTTP 404'; then
  gh variable set AZURE_DEPLOY_ENABLED --repo "$repo" --body false
  log "  AZURE_DEPLOY_ENABLED created as false: deployments stay off until you turn them on"
else
  fail "Could not read the variable AZURE_DEPLOY_ENABLED: $out"
fi

# ---------------------------------------------------------------------------
cat >&2 <<EOF

Done.

  Subscription     $subscription_name ($subscription_id)
  Resource group   $resource_group ($location)
  App registration $app_name, client id $client_id
  Service principal $sp_id
  Federated subjects repo:$repo:environment:{staging,production,pr-preview}
  Roles (resource group) Contributor, AcrPush, AcrDelete, RBAC Administrator (AcrPull to service principals only)
  GitHub            environments staging, production, pr-preview (main only); secrets and variables set

Next steps (infra/README.md). Deployments stay off (AZURE_DEPLOY_ENABLED) until step 4.
  1. Actions > main-infra > Run workflow, what_if_only = true. Read the plan in the log.
  2. When the plan is right, run it again with what_if_only = false.
  3. Recommended: add required reviewers to the production environment (Settings > Environments).
  4. Turn deployments on: gh variable set AZURE_DEPLOY_ENABLED --repo $repo --body true
  5. Actions > main-build-and-deploy > Run workflow: the first release.
  6. Check https://<app>.azurewebsites.net, then move the custom domain (README, "Custom domain").

To pause all deployments: gh variable set AZURE_DEPLOY_ENABLED --repo $repo --body false
EOF
