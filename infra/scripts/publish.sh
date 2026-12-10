#!/usr/bin/env bash
# Publishes the two runtime pieces of the container image (see Dockerfile):
#   artifacts/publish/web/         WebUI: API, the built SPA in wwwroot/ and the marketing site in MarketingSite/
#   artifacts/publish/migrations/  MigrationService: migrates and seeds the database before the web app starts
# then writes the version to artifacts/publish/web/MarketingSite/version.txt, which the app serves at /version.txt.
#
# Usage: infra/scripts/publish.sh [version]
#   version: first argument, else $VERSION, else $GITHUB_SHA, else the checked-out commit (git rev-parse HEAD).
# Release builds never run NSwag, so the generated client and OpenAPI document are not touched.
# Needs the .NET SDK from global.json and Node.js (the WebUI publish runs 'npm ci' and 'npm run build' in ClientApp).
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$repo_root"

version="${1:-${VERSION:-${GITHUB_SHA:-$(git rev-parse HEAD)}}}"
out="artifacts/publish"

rm -rf "$out"

echo "Publishing WebUI to $out/web"
dotnet publish src/WebUI/WebUI.csproj -c Release -o "$out/web" -p:UseAppHost=false

echo "Publishing MigrationService to $out/migrations"
dotnet publish tools/MigrationService/MigrationService.csproj -c Release -o "$out/migrations" -p:UseAppHost=false

for required in "$out/web/wwwroot/index.html" "$out/web/MarketingSite/index.html" \
    "$out/web/Northwind.WebUI.dll" "$out/migrations/MigrationService.dll"; do
    if [[ ! -f "$required" ]]; then
        echo "error: $required is missing from the publish output" >&2
        exit 1
    fi
done

printf '%s\n' "$version" > "$out/web/MarketingSite/version.txt"
echo "Wrote version $version to $out/web/MarketingSite/version.txt"
