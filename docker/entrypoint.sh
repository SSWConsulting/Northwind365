#!/bin/sh
# Container entrypoint: migrate (and seed, when Seed__Enabled is true) the database, then run the web app.
# A failed migration exits non-zero before the web app starts, so the container stops and never passes its health check.
# Each process runs from its own folder: the generic host's content root (appsettings.json) is the working directory.
set -eu

(cd /migrations && dotnet MigrationService.dll)

cd /app
exec dotnet Northwind.WebUI.dll
