#!/usr/bin/env bash
# Shared helpers for the infra scripts. Source it; do not run it.
# Works with bash 3.2 (macOS) as well as the runners' bash 5, so an admin can run the
# same scripts locally: no mapfile, no empty arrays under set -u.
# shellcheck shell=bash

# Messages go to stderr, so stdout carries only a script's result (an image reference, a URL).
log() { printf '%s\n' "$*" >&2; }
fail() {
  printf '::error::%s\n' "$*" >&2
  exit 1
}

# Fail unless every named variable is set and non-empty.
require_env() {
  local name
  for name in "$@"; do
    [ -n "${!name:-}" ] || fail "$name is not set. Load .github/.env and run infra/scripts/azure-context.sh first."
  done
}

# Write name=value to $GITHUB_OUTPUT when running in GitHub Actions.
set_output() {
  if [ -n "${GITHUB_OUTPUT:-}" ]; then
    printf '%s=%s\n' "$1" "$2" >> "$GITHUB_OUTPUT"
  fi
}

# az webapp <subcommand...> for the web app, on the production site or a slot.
# $1 is "production" or a slot name; the rest is the az webapp subcommand and its arguments.
az_webapp() {
  local slot=$1
  shift
  if [ "$slot" = "production" ]; then
    az webapp "$@" --resource-group "$AZURE_RESOURCE_GROUP" --name "$APP_SERVICE_NAME"
  else
    az webapp "$@" --resource-group "$AZURE_RESOURCE_GROUP" --name "$APP_SERVICE_NAME" --slot "$slot"
  fi
}

# Default host name of the site or a slot.
slot_host() {
  az_webapp "$1" show --query defaultHostName --output tsv
}

# Current linuxFxVersion of the site or a slot. Empty if it has none.
slot_linux_fx_version() {
  az_webapp "$1" config show --query linuxFxVersion --output tsv
}

# The commit a slot runs, from its image tag sha-<commit>. Empty if it runs anything else
# (the placeholder before the first release, or a PR image).
slot_release_version() {
  local fx
  fx=$(slot_linux_fx_version "$1") || return 1
  printf '%s\n' "$fx" | sed -n 's/^DOCKER|.*:sha-\([0-9a-f]\{40\}\)$/\1/p'
}

# Print the tail of the slot's newest container logs. Never fails: it only adds context to a failure.
print_container_logs() {
  local slot=$1 dir file found=false
  dir=$(mktemp -d)
  log "---- Container logs of $slot (newest docker logs, last 150 lines each) ----"
  if az_webapp "$slot" log download --log-file "$dir/logs.zip" --only-show-errors >/dev/null 2>&1 \
    && unzip -q -o "$dir/logs.zip" -d "$dir/logs" >/dev/null 2>&1; then
    # Log file names start with the date (2026_12_10_..._docker.log), so a name sort is a time sort.
    while IFS= read -r file; do
      [ -n "$file" ] || continue
      found=true
      log "== ${file#"$dir/logs/"}"
      tail -n 150 "$file" >&2 || true
    done <<EOF
$(find "$dir/logs" -type f -iname '*docker*.log' 2>/dev/null | sort | tail -n 4)
EOF
    if [ "$found" = false ]; then
      log "The download has no docker logs."
    fi
  else
    log "Could not download the logs. Try: az webapp log tail -g $AZURE_RESOURCE_GROUP -n $APP_SERVICE_NAME (add --slot $slot for a slot)"
  fi
  log "---- End of container logs ----"
  rm -rf "$dir"
}

# Names of the PR preview slots (pr-<n>), one per line.
pr_slots() {
  local name
  az webapp deployment slot list --resource-group "$AZURE_RESOURCE_GROUP" --name "$APP_SERVICE_NAME" \
    --query "[].name" --output tsv | while IFS= read -r name; do
    # Some API versions return "<app>/<slot>"; keep the slot part.
    name=${name##*/}
    case "$name" in
      pr-*[!0-9]* | pr-) ;;
      pr-*) printf '%s\n' "$name" ;;
    esac
  done
}

# Names of the PR preview databases (northwind-pr-<n>) on the preview server, one per line.
pr_databases() {
  az sql db list --resource-group "$AZURE_RESOURCE_GROUP" --server "$PREVIEW_SQL_SERVER_NAME" \
    --query "[].name" --output tsv | grep -E '^northwind-pr-[0-9]+$' || true
}

# Tags of IMAGE_NAME in the registry that belong to PR previews (pr-<n>-<sha7>), one per line.
pr_image_tags() {
  az acr repository show-tags --name "$ACR_NAME" --repository "$IMAGE_NAME" --output tsv 2>/dev/null \
    | grep -E '^pr-[0-9]+-' || true
}

# Wait until https://<host>/version.txt is the expected version.
# $1 host, $2 expected version, $3 timeout in seconds. Returns 1 on timeout.
wait_for_version() {
  local host=$1 expected=$2 timeout=$3
  local deadline=$((SECONDS + timeout)) actual=""
  log "Waiting up to ${timeout}s for https://$host/version.txt to be $expected"
  while [ "$SECONDS" -lt "$deadline" ]; do
    actual=$(curl --silent --fail --max-time 20 "https://$host/version.txt" 2>/dev/null | tr -d '[:space:]' || true)
    if [ "$actual" = "$expected" ]; then
      log "https://$host is running $expected"
      return 0
    fi
    log "  version is ${actual:-unavailable}; retrying in 15s"
    sleep 15
  done
  log "Timed out: https://$host/version.txt is '${actual:-unavailable}', not '$expected'."
  return 1
}
