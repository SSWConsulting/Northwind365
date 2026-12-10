# Serve the marketing site at the root and the application under /app

- Status: accepted
- Deciders: Northwind 365 maintainers
- Date: 2026-12-10
- Tags: hosting, routing, angular, openapi

## Context and Problem Statement

The marketing site was a separate repository on GitHub Pages. It now lives in `src/MarketingSite/` and is deployed with the application as one web app. Both need a place on one origin: the marketing page at `/`, the application (SPA, API, OpenAPI document and Scalar) somewhere else. How should the WebUI split the two?

## Decision Drivers

- The generated TypeScript client and its method names must not change (`postApiAuthLogin` and the others)
- OpenAPI path keys and operation IDs must not change
- The integration tests should not need their 72 `"/api/..."` URLs rewritten
- `/health` stays at the site root for the hosting health probe
- Nothing of the application may answer at the root

## Considered Options

1. `UsePathBase("/app")` with a terminal marketing branch for every other path
2. Prefix every route with `MapGroup("app")`
3. Keep the application at the root and move the marketing site to a sub-path

## Decision Outcome

Chosen option: "`UsePathBase("/app")` with a terminal marketing branch", because routes, the OpenAPI document and the generated client stay as they are; only the base URL moves.

How it works (`src/WebUI/Program.cs`, `src/WebUI/Extensions/MarketingSiteExt.cs`):

- `UseHealthChecks()` runs first, so `/health` (and `/health-report` in Development) stay at the root
- `UseMarketingSite(SitePaths.App)` branches every path that does not start with `/app`: default files, static files from `<output>/MarketingSite`, then `404.html` with status 404. The branch is terminal
- `UsePathBase(SitePaths.App)` strips `/app`; `UseAppCanonicalPath()` redirects `/app` to `/app/` and a wrong-case `/APP/...` to `/app/...` (308, query string kept)
- `UseRouting()` is called explicitly after the path base. Without it `WebApplication` adds routing at the start of the pipeline, before the path base is stripped
- The SPA is built with base href `/app/` and takes `API_BASE_URL` from it
- The OpenAPI document's `servers` URL ends with `/app`; the path keys stay `/api/...`

### Consequences

- ✅ The generated client, OpenAPI path keys and operation IDs are unchanged
- ✅ Integration tests keep their URLs; a `DelegatingHandler` adds `/app`
- ❌ `UsePathBase` is permissive: a request without the prefix still reaches routing. The terminal root branch is what makes `/api/...`, `/openapi/...` and `/scalar/...` at the root return 404. Do not move middleware that maps endpoints in front of it, and do not make the branch fall through
- ❌ Pipeline order matters and is easy to break: the health checks, the marketing branch, the path base and the explicit `UseRouting()` must stay in that order
- ❌ Endpoints mapped by shared code move under `/app` too: the Development-only `/alive` endpoint is now `/app/alive`
- ❌ `/app/health` is not a health endpoint; it falls through to the SPA
- ❌ The marketing pages share the application's origin, so any script on them can read the SPA's `sessionStorage`, where the refresh token is kept. They must not load untrusted script: every response of the marketing branch carries a `Content-Security-Policy` that allows scripts only from this origin and `https://www.googletagmanager.com`, with no inline script (the gtag bootstrap is `js/analytics.js`). Google Analytics is the one third-party script that remains, by decision; adding any other needs the same weighing and a policy change in `MarketingSiteExt`

## Pros and Cons of the Options

### `UsePathBase("/app")` with a terminal marketing branch

- ✅ One place defines the prefix (`SitePaths.App`)
- ✅ Nothing generated changes
- ❌ Correct only with the pipeline order above

### Prefix every route with `MapGroup("app")`

- ✅ Routing alone decides what answers; no middleware ordering rule
- ❌ The Identity endpoints have no names, so their operation IDs come from the path: `PostApiAuthLogin` would become `PostAppApiAuthLogin`, renaming the generated client methods the SPA calls
- ❌ Every OpenAPI path key and all 72 test URLs change
- ❌ The SPA fallback and static files still need the prefix handled separately

### Keep the application at the root

- ✅ No change to the application
- ❌ The marketing page is the public home page; moving it off `/` breaks the existing northwind365.com links

## Links

- Refines [Generate the Angular client with NSwag from the OpenAPI document](20261205-generate-the-angular-client-with-nswag-from-the-openapi-document.md): the client is unchanged; only `API_BASE_URL` moves
