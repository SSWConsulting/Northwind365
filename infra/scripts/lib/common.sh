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
#
#   retry_on_conflict [--before-retry <check> [<arg>...] --] <command> [<arg>...]
#
# Without --before-retry, only for a command that is safe to run twice (a deployment, a delete).
# An error does not prove the attempt changed nothing, and a swap is not safe to run twice: a
# second swap undoes the first. So the swaps pass a check, which runs after each wait, just before
# the command would run again, and prints one word on stdout:
#   retry  the slots are as they were before the failed attempt: run the command again;
#   done   the failed attempt took effect after all: return 0 without running it again;
# anything else, or a non-zero exit, stops with the failed attempt's exit status.
# The check also runs once when no retry will follow (the last attempt failed, or the error is not
# a conflict): done still returns 0, so a swap that went through is smoke tested, not left alone.
#
# A conflict is: "409" as a number of its own (not inside a correlation id), "another operation is
# in progress", or the ARM error code Conflict ("(Conflict)", "Code: Conflict", "code": "Conflict");
# not the word "conflict" anywhere in a message.
# Optional: RETRY_ATTEMPTS (attempts in all, a whole number from 1 to 999, default 5),
# RETRY_WAIT_SECONDS (a whole number from 0 to 9999, default 20; the wait grows by it each time:
# 20s, 40s, 60s, 80s). Any other value, empty included, falls back to the default with a warning.
retry_on_conflict() {
  local attempts step attempt=1 status err has_check=false check_out conflict
  local -a check
  if [ "${1:-}" = --before-retry ]; then
    shift
    has_check=true
    check=()
    while [ $# -gt 0 ] && [ "$1" != -- ]; do
      check[${#check[@]}]=$1
      shift
    done
    if [ $# -eq 0 ] || [ "${#check[@]}" -eq 0 ]; then
      log "::error::retry_on_conflict: --before-retry needs a check, then -- before the command."
      return 2
    fi
    shift
  fi
  if [ $# -eq 0 ]; then
    log "::error::retry_on_conflict: no command to run."
    return 2
  fi
  attempts=${RETRY_ATTEMPTS-5}
  if ! [[ "$attempts" =~ ^[0-9]{1,3}$ ]] || [ "$((10#$attempts))" -lt 1 ]; then
    log "::warning::RETRY_ATTEMPTS is '$attempts', not a whole number from 1 to 999: using 5."
    attempts=5
  fi
  attempts=$((10#$attempts))
  step=${RETRY_WAIT_SECONDS-20}
  if ! [[ "$step" =~ ^[0-9]{1,4}$ ]]; then
    log "::warning::RETRY_WAIT_SECONDS is '$step', not a whole number from 0 to 9999: using 20."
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
    conflict=false
    if grep -qiE 'another operation is in progress|(^|[^0-9a-z])409([^0-9a-z]|$)|\(conflict\)|(^|[^a-z])code"?[[:space:]]*:[[:space:]]*"?conflict([^a-z]|$)' "$err"; then
      conflict=true
    fi
    if [ "$conflict" = false ] || [ "$attempt" -ge "$attempts" ]; then
      rm -f "$err"
      # No retry follows. An error does not prove the attempt changed nothing, so ask once.
      if [ "$has_check" = true ]; then
        check_out=$("${check[@]}") || check_out=""
        if [ "$check_out" = "done" ]; then
          log "The command reported an error but took effect: carrying on."
          return 0
        fi
      fi
      return "$status"
    fi
    log "::warning::Another operation on the site is in progress (attempt $attempt of $attempts); waiting $((step * attempt))s before trying again."
    sleep $((step * attempt))
    attempt=$((attempt + 1))
    if [ "$has_check" = true ]; then
      check_out=$("${check[@]}") || check_out=""
      case "$check_out" in
        retry) ;;
        done)
          log "The failed attempt took effect after all: not running it again."
          rm -f "$err"
          return 0
          ;;
        *)
          log "::error::Not trying again: the check before the retry could not confirm that the failed attempt changed nothing (see above)."
          rm -f "$err"
          return "$status"
          ;;
      esac
    fi
  done
}

# The check for retry_on_conflict --before-retry around the release swap (staging into production).
# $1 is the image this run deployed to staging (<registry>/<name>:<tag>). It compares the slots'
# configured images (linuxFxVersion) and prints done when production already runs that image (the
# failed swap went through), retry when staging still runs it and production does not (nothing
# was swapped), and nothing, exiting 1, when the slots hold anything else.
release_swap_retry_check() {
  local image=$1 production staging
  production=$(slot_linux_fx_version production) || {
    log "Could not read the image of production (the az error is above)."
    return 1
  }
  if [ "$production" = "DOCKER|$image" ]; then
    log "Production already runs $image: the swap went through."
    echo "done"
    return 0
  fi
  staging=$(slot_linux_fx_version staging) || {
    log "Could not read the image of the staging slot (the az error is above)."
    return 1
  }
  if [ "$staging" = "DOCKER|$image" ]; then
    log "Staging still runs $image and production '${production:-nothing}': nothing was swapped."
    echo retry
    return 0
  fi
  log "::error::Not swapping again: staging runs '${staging:-nothing}' and production '${production:-nothing}'; neither is '$image', which this run deployed. Something else changed the slots."
  return 1
}
