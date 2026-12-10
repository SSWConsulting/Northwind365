# Northwind 365 - AGENTS.md

Northwind 365 is a sample application (.NET 11, ASP.NET Core, EF Core, Angular SPA) built on the [SSW Clean Architecture template](https://github.com/SSWConsulting/SSW.CleanArchitecture): Domain-Driven Design tactical patterns, CQRS with MediatR, and .NET Aspire for local orchestration. The domain is the Northwind Traders business: customers, products, categories, suppliers, shippers, employees, territories and orders.

## Architecture Overview

```
src/
├── Domain/          # Entities, Value Objects, Aggregates, Domain Events, Specifications
├── Application/     # Use Cases (Commands/Queries), Interfaces, Validators
├── Infrastructure/  # EF Core (NorthwindDbContext), ASP.NET Core Identity (NorthwindIdentityDbContext), CSV, services
├── MarketingSite/   # Static marketing site served at the site root (/)
├── WebUI/          # Minimal API endpoints, OpenAPI, hosts the Angular SPA; serves the app under /app
│   └── ClientApp/   # Angular SPA and its generated TypeScript API client
tools/
├── AppHost/         # .NET Aspire orchestration (local only)
├── MigrationService/ # Runs EF Core migrations and seeding (Aspire locally, the container entrypoint when deployed)
tests/
├── Architecture.Tests/
├── Domain.UnitTests/
├── WebUI.IntegrationTests/
docker/              # Container entrypoint, CI smoke-test compose file and its row-count helper
infra/               # Azure: Bicep (main.bicep, modules/), bootstrap script, runbook (README.md)
├── scripts/         # The deploy steps as scripts: publish, smoke test, image, slots, PR previews. Workflows call them
Dockerfile           # Runtime-only image built from publish output
```

- `tools/AppHost/AppHost.cs` wires SQL Server (a persistent container locally), the `migrations` project and the `website` project (WebUI: marketing site, SPA and API), which waits for migrations to complete. It is for local runs only: nothing is deployed from it.
- `tools/MigrationService/Worker.cs` migrates Identity then Northwind, then seeds when `Seed:Enabled` is true (unset: only in Development) and exits. It creates a missing database unless `Database:CreateIfMissing` is false. Seeding holds a SQL Server session app lock on a connection of its own, so a second instance waits for the first to finish; if the lock is lost mid-seed, the migrator stops with a non-zero exit code rather than seed unlocked. Any failure or cancellation exits non-zero.

**Dependency Flow**: WebUI → Application → Domain ← Infrastructure

Solution file: `Northwind.slnx`. Root namespaces and assemblies are `Northwind.<Layer>` (for example `Northwind.WebUI`).

## Running the Solution

Requires the .NET 11 SDK, Docker (SQL Server container), Node.js (`^20.19.0 || ^22.12.0 || >=24.0.0`, the range Angular 21 supports) and the Aspire CLI.

```bash
aspire run
```

Aspire provisions SQL Server, runs the MigrationService (migrates both contexts, seeds in Development), then starts the `website` resource (WebUI). In Development the seeder creates one login per seeded employee: `<firstname>.<lastname>@northwind` (lower case) with password `Northwind1!` (see `NorthwindDbContextInitializer.SeedUsersAsync`). On its HTTPS address (`https://localhost:44376` locally): the marketing site at `/`, the SPA at `/app/` (in Development SpaProxy redirects `/app/` to `ng serve` at `https://localhost:44427/app/`), the Scalar API reference at `/app/scalar/v1` and the OpenAPI document at `/app/openapi/v1.json`. `/health` stays at the root. The Aspire dashboard links all three pages.

## Container

The app ships as one runtime-only image. Nothing is compiled in the `Dockerfile`: `infra/scripts/publish.sh` runs `dotnet publish` (Release, `-p:UseAppHost=false`) on the host and writes `artifacts/publish/web/` (`Northwind.WebUI.dll` with the SPA in `wwwroot/` and the marketing site in `MarketingSite/`) and `artifacts/publish/migrations/` (`MigrationService.dll`), then writes the commit SHA to `web/MarketingSite/version.txt`, served at `/version.txt`. The `Dockerfile` copies those folders to `/app` and `/migrations` on `mcr.microsoft.com/dotnet/aspnet:11.0` and runs as the non-root `app` user on port 8080. `.dockerignore` is an allow-list, so `docker build` needs the publish output first.

`docker/entrypoint.sh` runs the migrator from `/migrations`, then `exec`s the web app from `/app` (each from its own folder, which is the host's content root). A failed migration exits non-zero and stops the container before the web app starts. The two migrator settings, as environment variables: `Seed__Enabled=true` seeds outside Development (the demo data and logins above); `Database__CreateIfMissing=false` makes a missing database an error instead of creating it, for databases provisioned separately. `infra/scripts/smoke-test.sh <base-url> [expected-version]` checks a running site; CI runs it against `docker/compose.smoke.yml` (SQL Server plus the image), restarts the app and checks the seed did not run again.

## Deployment

The container runs on Azure App Service: one Linux web app with a `staging` slot, Azure SQL reached with a managed identity, images in Azure Container Registry. `infra/README.md` is the runbook (bootstrap, first deployment, rollback, troubleshooting, PR previews); read it before changing anything under `infra/` or the deploy workflows.

- A push to `main` runs `main-build-and-deploy.yml`: build, image `sha-<commit>`, staging, smoke test, swap, smoke test production. It deploys `infra/main.bicep` first when infra files changed. Staging and production share one database, so the staging start migrates production's database: keep migrations backward compatible.
- A `/deploy` comment on a PR (people with write access, branches in this repository only) runs `pr-deploy-command.yml`: the PR's code is built in a job with no secrets, then a job that runs only default-branch code packages and deploys it to a `pr-<n>` slot with its own database. Closing the PR removes the preview.
- The release, PR preview and clean-up workflows (`main-build-and-deploy`, `pr-deploy-command`, `pr-close-delete-env`, `daily-pr-preview-cleanup`) do nothing until the repository variable `AZURE_DEPLOY_ENABLED` is `true` (set after the bootstrap and the first infrastructure deployment). `main-infra` is the exception: it only runs by hand and ignores the variable, because the first infrastructure deployment happens before the variable is set, so do not add the check to it.
- Keep logic in `infra/scripts/*.sh`, not in workflow YAML; pass event values to scripts through `env:`, never `${{ }}` inside `run:`; pin actions to full commit SHAs in the deployment workflows and in every job added to `build-and-test.yml` (its older jobs and `codeql.yml` still use version tags); never restore an Actions cache in `template-build.yml` or any job on the release path.

## Site layout: marketing site at `/`, application under `/app`

`src/WebUI/Program.cs` serves `src/MarketingSite/` (copied to `<output>/MarketingSite` as linked `Content` in `WebUI.csproj`, `README.md` excluded) for every path outside `/app`, with `404.html` for unknown paths, and serves everything else under the `/app` path base (`SitePaths.App` in `src/WebUI/Extensions/MarketingSiteExt.cs`). Routes are not prefixed: endpoints stay `/api/...` in code, in the OpenAPI path keys and in the generated client, and the path base adds `/app` in front. The site is served from the build output, so an edit under `src/MarketingSite/` shows only after the next build (and a deleted file stays in `bin` until a clean). The marketing responses carry a `Content-Security-Policy` that allows no inline script and no third-party script except Google's tag. The pipeline order is a rule, see `src/AGENTS.md`, and the decision is in `docs/adr/20261210-serve-the-marketing-site-at-the-root-and-the-application-under-app.md`.

## Two DbContexts

- `NorthwindDbContext` - business data (`src/Infrastructure/Persistence/`)
- `NorthwindIdentityDbContext` - ASP.NET Core Identity tables (`src/Infrastructure/Identity/`)

Both use the same database and connection name (`Northwind`) and share `__EFMigrationsHistory`. Every `dotnet ef` command needs `--context`. See `src/AGENTS.md`.

## Angular SPA and TypeScript client

The SPA lives in `src/WebUI/ClientApp` (Angular 21, built with the esbuild-based `@angular/build:application` builder; unit tests use Karma and Jasmine through `@angular/build:karma`) and is served by the WebUI under `/app/` (SpaProxy in Development). Its base href is `/app/` (`baseHref` in `angular.json` and `<base href>` in `src/index.html`; keep both in step with `SitePaths.App`); `app.module.ts` derives `API_BASE_URL` from the base href (`/app`), so the generated client calls `/app/api/...`. `proxy.conf.js` forwards `/app/api`, `/app/openapi` and `/app/scalar` from `ng serve` to the WebUI. Do not hand-edit `src/WebUI/ClientApp/src/app/northwind-traders-api.ts` or `src/WebUI/wwwroot/api/specification.json`: both are generated. A Debug build of `src/WebUI` writes the OpenAPI document and then regenerates the client with NSwag. Pass `-p:SkipNSwag=True` to skip generation; Release builds never regenerate. After changing an endpoint, DTO or `WithName`, build WebUI in Debug and commit the regenerated files. `dotnet publish` of `src/WebUI` runs `npm ci` and `npm run build` in `ClientApp` and copies `ClientApp/dist` (`outputPath` in `angular.json`: `base` is `dist` and `browser` is `""`, so the files land directly in `dist/` rather than `dist/browser/`) into the published `wwwroot`; it fails if the build wrote no `dist/index.html`, so keep the two paths in step.

The SPA sends browser telemetry (page views from router navigations, users, sessions, client errors: API errors with status and title only, never response bodies or validation errors; other JavaScript errors with their message and stack) to Application Insights through the bundled `@microsoft/applicationinsights-web` package, loaded lazily by `TelemetryService`. It reads the connection string at run time from the anonymous `GET /api/config`, which returns `APPLICATIONINSIGHTS_CONNECTION_STRING` (the same variable the server uses); when it is not set nothing is loaded and nothing is sent, as in local runs and CI. With the SDK defaults it also records every XHR/fetch call (method, URL including any query string, status, duration; request and response headers and bodies are not recorded), adds `Request-Id`, `Request-Context` and `traceparent` headers to same-origin calls and sets the `ai_user` and `ai_session` cookies.

## Authentication

Routes below are relative to the `/app` path base: `/api/auth/login` is served at `/app/api/auth/login`. ASP.NET Core Identity API endpoints (bearer token) are mapped under `/api/auth` (`/api/auth/login`, `/api/auth/register`, `/api/auth/refresh`, `/api/auth/manage/info`, and the other `MapIdentityApi` routes). `/api/customers`, `/api/categories` and `/api/orders` (orders carry customer data) call `RequireAuthorization()` on the whole group, so anonymous requests get 401. `/api/products` also calls `RequireAuthorization()` on its group, so creating, updating and deleting a product need a bearer token (401 without one); its read endpoints (`GET /api/products`, `GET /api/products/{id}` and `GET /api/products/download`) call `AllowAnonymous()` and stay open to anonymous callers. `GET /api/config` (`GetConfig`, the SPA's run-time configuration: the Application Insights connection string, which is not a secret) is also anonymous. The SPA's `AuthorizeInterceptor` adds the bearer token to same-origin requests once the user is logged in.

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
- The marketing site is served at the root and the application under `/app` (`UsePathBase`)
- Azure App Service runs one container; GitHub Actions and Bicep deploy it
