#!/usr/bin/env bash
# Smoke test for a running Northwind 365 site (the container, a staging slot, production or a PR preview).
#
# Usage: infra/scripts/smoke-test.sh <base-url> [expected-version]
#   base-url          for example http://localhost:8080 or https://<app>.azurewebsites.net (no trailing path)
#   expected-version  when given, /version.txt must equal it (the commit SHA publish.sh wrote)
# Environment:
#   SMOKE_TIMEOUT_SECONDS  how long to wait for the version and /health before asserting (default 600)
#
# First waits until /version.txt (and the expected version) and /health answer, because the container migrates and
# seeds the database before the web app starts. Then prints one PASS or FAIL line per check and exits non-zero if
# any check failed. Redirects are never followed, so a redirect is reported as what it is.
set -euo pipefail

if [[ $# -lt 1 || $# -gt 2 || -z "$1" ]]; then
    echo "usage: $0 <base-url> [expected-version]" >&2
    exit 2
fi

base_url="${1%/}"
expected_version="${2:-}"
timeout_seconds="${SMOKE_TIMEOUT_SECONDS:-600}"

work_dir="$(mktemp -d)"
trap 'rm -rf "$work_dir"' EXIT
body="$work_dir/body"
headers="$work_dir/headers"

failures=0
status=""

# fetch <path>: sets $status (000 when the request failed) and writes the body and headers to $body and $headers
fetch() {
    : > "$body"
    : > "$headers"
    status="$(curl --silent --max-time 30 --output "$body" --dump-header "$headers" \
        --write-out '%{http_code}' "$base_url$1")" || status="000"
}

pass() { echo "PASS  $1"; }
fail() { echo "FAIL  $1"; failures=$((failures + 1)); }

# header <name>: value of a response header from the last fetch, without the trailing CR
header() {
    grep -i "^$1:" "$headers" | tail -n 1 | cut -d: -f2- | sed -e 's/^[[:space:]]*//' -e 's/\r$//' || true
}

version_ready() {
    fetch /version.txt
    [[ "$status" == "200" ]] || return 1
    [[ -z "$expected_version" ]] && return 0
    [[ "$(tr -d '[:space:]' < "$body")" == "$expected_version" ]]
}

health_ready() {
    fetch /health
    [[ "$status" == "200" ]]
}

# --- Wait for the deployment ------------------------------------------------------------------------------------------
echo "Waiting up to ${timeout_seconds}s for $base_url to serve ${expected_version:-a version} and a healthy /health"
deadline=$((SECONDS + timeout_seconds))
version_ok=false
health_ok=false
while :; do
    if ! $version_ok && version_ready; then version_ok=true; fi
    if $version_ok && health_ready; then health_ok=true; fi
    if $version_ok && $health_ok; then break; fi
    if ((SECONDS >= deadline)); then break; fi
    sleep 5
done

fetch /version.txt
served_version="$(tr -d '[:space:]' < "$body" | cut -c1-80)"
if $version_ok; then
    pass "/version.txt is ${served_version}"
else
    fail "/version.txt: status $status, served '${served_version}', expected '${expected_version:-any}'"
fi

fetch /health
if [[ "$status" == "200" ]]; then
    pass "/health is 200"
else
    fail "/health: status $status, expected 200"
fi

# --- Checks ------------------------------------------------------------------------------------------------------------
# expect_status <path> <status> [text the body must contain]
expect_status() {
    local path="$1" expected="$2" text="${3:-}"
    fetch "$path"
    if [[ "$status" != "$expected" ]]; then
        fail "$path: status $status, expected $expected"
    elif [[ -n "$text" ]] && ! grep -qF -- "$text" "$body"; then
        fail "$path: status $status but the body does not contain '$text'"
    elif [[ -n "$text" ]]; then
        pass "$path is $expected and contains '$text'"
    else
        pass "$path is $expected"
    fi
}

# Marketing site at the root
expect_status / 200 'href="/app/"'
expect_status '/images/Northwind365%20logo.png' 200
expect_status /nope 404 'Page not found'
expect_status /api/products 404

# The application under /app
fetch /app
location="$(header Location)"
if [[ "$status" == "308" && "$location" == "/app/" ]]; then
    pass "/app redirects 308 to /app/"
else
    fail "/app: status $status, Location '$location', expected 308 to /app/"
fi

expect_status /app/ 200 '<base href="/app/"'
expect_status /app/customers 200 '<base href="/app/"'

fetch /app/api/products
if [[ "$status" != "200" ]]; then
    fail "/app/api/products: status $status, expected 200"
elif ! product_count="$(jq -er '.products | length' "$body" 2>/dev/null)"; then
    fail "/app/api/products: status 200 but the body is not a product list"
elif ((product_count < 1)); then
    fail "/app/api/products: no products (is the database seeded?)"
else
    pass "/app/api/products is 200 with $product_count products"
fi

expect_status /app/api/customers 401
expect_status /app/api/orders 401
expect_status /app/api/config 200 applicationInsightsConnectionString

fetch /app/openapi/v1.json
if [[ "$status" != "200" ]]; then
    fail "/app/openapi/v1.json: status $status, expected 200"
elif ! server_url="$(jq -er '.servers[0].url' "$body" 2>/dev/null)"; then
    fail "/app/openapi/v1.json: no servers[0].url"
elif [[ "$server_url" != */app ]]; then
    fail "/app/openapi/v1.json: servers[0].url is '$server_url', expected it to end with /app"
elif ! jq -e '.paths | has("/api/products")' "$body" > /dev/null 2>&1; then
    fail "/app/openapi/v1.json: no /api/products path"
else
    pass "/app/openapi/v1.json is 200, servers[0].url is $server_url and it has /api/products"
fi

expect_status /app/scalar/v1 200

echo
if ((failures > 0)); then
    echo "Smoke test FAILED: $failures check(s) failed for $base_url"
    exit 1
fi
echo "Smoke test passed for $base_url"
