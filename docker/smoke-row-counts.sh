#!/usr/bin/env bash
# Row counts for the container smoke test (docker/compose.smoke.yml must be up), to show a restart did not seed again.
# Usage, from the repository root:
#   docker/smoke-row-counts.sh products   number of products /app/api/products returns
#   docker/smoke-row-counts.sh tables     rows in the seeded tables, read with sqlcmd in the sql service
set -euo pipefail

compose=(docker compose -f "$(dirname "${BASH_SOURCE[0]}")/compose.smoke.yml")

case "${1:-}" in
    products)
        curl --silent --show-error --fail --max-time 30 http://localhost:8080/app/api/products | jq '.products | length'
        ;;
    tables)
        query="SET NOCOUNT ON; SELECT CONCAT('Customers=', (SELECT COUNT(*) FROM dbo.Customers),
            ' Categories=', (SELECT COUNT(*) FROM dbo.Categories), ' Employees=', (SELECT COUNT(*) FROM dbo.Employees),
            ' Products=', (SELECT COUNT(*) FROM dbo.Products), ' Orders=', (SELECT COUNT(*) FROM dbo.Orders),
            ' Users=', (SELECT COUNT(*) FROM dbo.AspNetUsers))"
        # The password stays inside the container: sqlcmd reads it from the service's own MSSQL_SA_PASSWORD
        # shellcheck disable=SC2016
        "${compose[@]}" exec -T sql sh -c \
            '/opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -d northwind -h -1 -W -b -Q "$1"' \
            sh "$query" | tr -d '\r'
        ;;
    *)
        echo "usage: $0 products|tables" >&2
        exit 2
        ;;
esac
