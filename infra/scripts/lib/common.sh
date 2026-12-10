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

# The listings below return 1 when az fails, so a caller that assigns them on their own line
# (x=$(pr_slots)) stops under set -e instead of taking an error for "nothing there".
# PR numbers never start with 0: pr-0 or pr-007 is not a PR preview.

# Names of the PR preview slots (pr-<n>), one per line.
pr_slots() {
  local names
  names=$(az webapp deployment slot list --resource-group "$AZURE_RESOURCE_GROUP" --name "$APP_SERVICE_NAME" \
    --query "[].name" --output tsv) || return 1
  # Some API versions return "<app>/<slot>"; keep the slot part.
  printf '%s\n' "$names" | sed 's|.*/||' | grep -E '^pr-[1-9][0-9]*$' || true
}

# Names of every database on the preview server, one per line (master included).
preview_databases() {
  az sql db list --resource-group "$AZURE_RESOURCE_GROUP" --server "$PREVIEW_SQL_SERVER_NAME" \
    --query "[].name" --output tsv
}

# Names of the PR preview databases (northwind-pr-<n>) on the preview server, one per line.
pr_databases() {
  local names
  names=$(preview_databases) || return 1
  printf '%s\n' "$names" | grep -E '^northwind-pr-[1-9][0-9]*$' || true
}

# Tags of IMAGE_NAME in the registry that belong to PR previews (pr-<n>-<sha7>), one per line.
# A registry without the repository yet (no image pushed) has no tags; any other error fails.
pr_image_tags() {
  local tags err status=0
  err=$(mktemp)
  tags=$(az acr repository show-tags --name "$ACR_NAME" --repository "$IMAGE_NAME" --output tsv 2>"$err") || status=$?
  if [ "$status" -ne 0 ]; then
    if grep -qiE 'NAME_UNKNOWN|not found|not known to registry' "$err"; then
      rm -f "$err"
      return 0
    fi
    cat "$err" >&2
    rm -f "$err"
    return 1
  fi
  rm -f "$err"
  printf '%s\n' "$tags" | grep -E '^pr-[1-9][0-9]*-' || true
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

# Runs a command, and runs it again when App Service or ARM answers that another operation on the
# same site is in progress (HTTP 409 Conflict). PR preview jobs and the daily sweep can touch slots
# of the site while a release swaps or deploys the infrastructure. Any other error fails at once.
# stdout passes through, so x=$(retry_on_conflict az ...) works; stderr is shown on every attempt.
# Optional: RETRY_ATTEMPTS (attempts in all, a whole number from 1, default 5), RETRY_WAIT_SECONDS
# (a whole number from 0, default 20; the wait grows by it each time: 20s, 40s, 60s, 80s). Any
# other value, empty included, falls back to the default with a warning.
retry_on_conflict() {
  local attempts step attempt=1 status err
  attempts=${RETRY_ATTEMPTS-5}
  if ! [[ "$attempts" =~ ^[0-9]+$ ]] || [ "$((10#$attempts))" -lt 1 ]; then
    log "::warning::RETRY_ATTEMPTS is '$attempts', not a whole number from 1: using 5."
    attempts=5
  fi
  attempts=$((10#$attempts))
  step=${RETRY_WAIT_SECONDS-20}
  if ! [[ "$step" =~ ^[0-9]+$ ]]; then
    log "::warning::RETRY_WAIT_SECONDS is '$step', not a whole number from 0: using 20."
    step=20
  fi
  step=$((10#$step))
  err=$(mktemp)
  while :; do
    status=0
    "$@" 2>"$err" || status=$?
    cat "$err" >&2
    if [ "$status" -eq 0 ]; then
      rm -f "$err"
      return 0
    fi
    # "409" only as a number of its own, not inside a correlation id.
    if [ "$attempt" -ge "$attempts" ] \
      || ! grep -qiE 'conflict|another operation is in progress|(^|[^0-9a-z])409([^0-9a-z]|$)' "$err"; then
      rm -f "$err"
      return "$status"
    fi
    log "::warning::Another operation on the site is in progress (attempt $attempt of $attempts); trying again in $((step * attempt))s."
    sleep $((step * attempt))
    attempt=$((attempt + 1))
  done
}
