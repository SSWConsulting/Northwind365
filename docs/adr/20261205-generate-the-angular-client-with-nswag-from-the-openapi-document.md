# Generate the Angular TypeScript client with NSwag from the build-time OpenAPI document

- Status: accepted
- Deciders: Northwind 365 maintainers
- Date: 2026-12-05
- Tags: openapi, nswag, angular

## Context and Problem Statement

The template replaced NSwag and Swagger UI with Microsoft.AspNetCore.OpenApi and Scalar ([ADR](20241023-use-net-openapi-and-scalar-over-nswag-and-swagger.md)). Northwind 365 differs from the template because it has an Angular SPA (`src/WebUI/ClientApp`) that calls the API through a generated TypeScript client, `northwind-traders-api.ts`. That client needs a generator that works from the new OpenAPI document and keeps method and type names stable so the SPA code does not change.

## Decision Drivers

- No hand-written API client code in the SPA
- The SPA already depends on NSwag output (`Client`, `API_BASE_URL`, `FileResponse`), including the file download shape for CSV endpoints
- The generated client should not drift from the API

## Considered Options

1. Hand-write the client
2. Switch the SPA to another generator (for example OpenAPI Generator or Kiota)
3. Keep NSwag, but run it against the OpenAPI document produced at build time

## Decision Outcome

Chosen option: "Keep NSwag, run it against the build-time OpenAPI document", because it keeps the existing client shape and settings.

How it works:

- `Microsoft.Extensions.ApiDescription.Server` writes the document to `src/WebUI/wwwroot/api/specification.json` on Debug builds
- An `NSwag.MSBuild` target then runs `fromDocument` (configured in `src/WebUI/nswag.json`) and writes `src/WebUI/ClientApp/src/app/northwind-traders-api.ts`
- Set the MSBuild property `SkipNSwag=true` to skip generation (CI CodeQL builds do this)
- Release builds do not regenerate; commit the regenerated files

To keep the client stable, the OpenAPI setup fills missing `operationId` values (the ASP.NET Core Identity endpoints under `/api/auth` are unnamed) with `{Method}{PascalPath}`, declares the CSV endpoints as binary so NSwag emits `FileResponse`, and emits OpenAPI 3.0.

### Consequences

- ✅ The client regenerates on every Debug build, so API changes show up as a diff in the TypeScript file
- ✅ SPA code is unchanged by the upgrade
- ❌ NSwag remains a build dependency, and needs a roll-forward to run on the .NET 11 runtime
- ❌ Debug builds start the app host briefly to produce the document, so startup must not fail without a database connection

## Links

- Supersedes nothing; refines [Use .NET OpenAPI and Scalar over NSwag and Swagger](20241023-use-net-openapi-and-scalar-over-nswag-and-swagger.md) for the SPA client
