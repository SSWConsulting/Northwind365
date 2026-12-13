# Northwind 365 - AGENTS.md

Northwind 365 is a sample application (.NET 11, ASP.NET Core, EF Core, Angular SPA) built on the [SSW Clean Architecture template](https://github.com/SSWConsulting/SSW.CleanArchitecture): Domain-Driven Design tactical patterns, CQRS with MediatR, and .NET Aspire for local orchestration. The domain is the Northwind Traders business: customers, products, categories, suppliers, shippers, employees, territories and orders.

## Architecture Overview

```
src/
├── Domain/          # Entities, Value Objects, Aggregates, Domain Events, Specifications
├── Application/     # Use Cases (Commands/Queries), Interfaces, Validators
├── Infrastructure/  # EF Core (NorthwindDbContext), ASP.NET Core Identity (NorthwindIdentityDbContext), CSV, services
├── WebUI/          # Minimal API endpoints, OpenAPI, hosts the Angular SPA
│   └── ClientApp/   # Angular SPA and its generated TypeScript API client
tools/
├── AppHost/         # .NET Aspire orchestration
├── MigrationService/ # Runs EF Core migrations and development seeding
tests/
├── Architecture.Tests/
├── Domain.UnitTests/
├── WebUI.IntegrationTests/
```

- `tools/AppHost/AppHost.cs` wires SQL Server (a persistent container locally), the `migrations` project and the `api` project, which waits for migrations to complete.
- `tools/MigrationService/Worker.cs` migrates Identity then Northwind, then seeds in Development and exits.

**Dependency Flow**: WebUI → Application → Domain ← Infrastructure

Solution file: `Northwind.slnx`. Root namespaces and assemblies are `Northwind.<Layer>` (for example `Northwind.WebUI`).

## Running the Solution

Requires the .NET 11 SDK, Docker (SQL Server container), Node.js (`^22.22.2 || ^24.15.0 || >=26.0.0`: Angular 21 allows `^20.19.0`, but the patched `tar` and `node-gyp` the `overrides` force need Node 22 or later) and the Aspire CLI.

```bash
aspire run
```

Aspire provisions SQL Server, runs the MigrationService (migrates both contexts, seeds in Development), then starts the API. In Development the seeder creates one login per seeded employee: `<firstname>.<lastname>@northwind` (lower case) with password `Northwind1!` (see `NorthwindDbContextInitializer.SeedUsersAsync`). Scalar API reference: `/scalar/v1` on the API's HTTPS address; OpenAPI document: `/openapi/v1.json`.

## Two DbContexts

- `NorthwindDbContext` - business data (`src/Infrastructure/Persistence/`)
- `NorthwindIdentityDbContext` - ASP.NET Core Identity tables (`src/Infrastructure/Identity/`)

Both use the same database and connection name (`Northwind`) and share `__EFMigrationsHistory`. Every `dotnet ef` command needs `--context`. See `src/AGENTS.md`.

## Angular SPA and TypeScript client

The SPA lives in `src/WebUI/ClientApp` (Angular 21, built with the esbuild-based `@angular/build:application` builder; unit tests run on Vitest with jsdom through `@angular/build:unit-test`; there is no zone.js ProxyZone under Vitest, so use `async`/`await` in specs instead of `waitForAsync`) and is served by the WebUI (SpaProxy in Development). Do not hand-edit `src/WebUI/ClientApp/src/app/northwind-traders-api.ts` or `src/WebUI/wwwroot/api/specification.json`: both are generated. A Debug build of `src/WebUI` writes the OpenAPI document and then regenerates the client with NSwag. Pass `-p:SkipNSwag=True` to skip generation; Release builds never regenerate. After changing an endpoint, DTO or `WithName`, build WebUI in Debug and commit the regenerated files. `dotnet publish` of `src/WebUI` runs `npm install` and `npm run build` in `ClientApp` and copies `ClientApp/dist` (`outputPath` in `angular.json`: `base` is `dist` and `browser` is `""`, so the files land directly in `dist/` rather than `dist/browser/`) into the published `wwwroot`; it fails if the build wrote no `dist/index.html`, so keep the two paths in step. The `overrides` in `package.json` force patched versions of `tar`, `node-gyp`, `glob`, `minimatch` (under `@angular/cli`) and `beasties` (under `@angular/build`) while Angular stays on 21; drop each one once Angular ships a fixed version.

## Authentication

ASP.NET Core Identity API endpoints (bearer token) are mapped under `/api/auth` (`/api/auth/login`, `/api/auth/register`, `/api/auth/refresh`, `/api/auth/manage/info`, and the other `MapIdentityApi` routes). `/api/customers` and `/api/categories` call `RequireAuthorization()` on the whole group, so anonymous requests get 401. `/api/products` also calls `RequireAuthorization()` on its group, so creating, updating and deleting a product need a bearer token (401 without one); its read endpoints (`GET /api/products`, `GET /api/products/{id}` and `GET /api/products/download`) call `AllowAnonymous()` and stay open to anonymous callers. The SPA's `AuthorizeInterceptor` adds the bearer token to same-origin requests once the user is logged in.

## Further Reading

- Implementation patterns (commands, queries, domain entities, endpoints, conventions, migrations) → `src/AGENTS.md`
- Testing patterns (integration, unit, architecture tests) → `tests/AGENTS.md`

## ADRs

Architectural decisions are documented in `docs/adr/`. Key decisions:
- Results pattern over exceptions (`ErrorOr`)
- Vogen for strongly-typed IDs, keeping `int`/`string` underlying types
- Manual mapping over AutoMapper
- Specifications in the Domain layer
- NSwag generates the Angular client from the build-time OpenAPI document
