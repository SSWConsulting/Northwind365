# Adopt the .NET 11 SSW Clean Architecture template

- Status: accepted
- Deciders: Northwind 365 maintainers
- Date: 2026-12-05
- Tags: architecture, dotnet-11, template

## Context and Problem Statement

Northwind 365 was built on .NET 8 with AutoMapper, Ardalis.GuardClauses, exceptions for control flow, Swagger UI, and a layout (`Src/WebUI`, `Tests/*`) that has drifted from the SSW Clean Architecture template. Each upstream improvement had to be ported by hand, and the sample no longer showed the practices SSW recommends.

## Decision Drivers

- Northwind 365 is a reference application, so it should look like the template it is meant to demonstrate
- .NET 8 is out of support
- Later template improvements should be easy to compare against and adopt

## Considered Options

1. Stay on .NET 8 and port individual changes
2. Upgrade the packages only and keep the existing structure
3. Re-align the whole repository with the .NET 11 SSW Clean Architecture template

## Decision Outcome

Chosen option: "Re-align the whole repository with the .NET 11 SSW Clean Architecture template", because it removes the drift in one pass and leaves a layout that matches upstream.

What changed:

- `src`, `tests`, `docs` folders in lowercase; `Northwind.slnx` replaces `Northwind.sln`; `tools/AppHost` and `tools/MigrationService` run the app under .NET Aspire (`aspire run`)
- The web project keeps the name `WebUI` (`src/WebUI`, namespaces `Northwind.WebUI.*`) where the template calls it `WebApi`, because it also hosts the Angular SPA in `src/WebUI/ClientApp`
- `NorthwindDbContext` is registered with `AddDbContext` plus `EnrichSqlServerDbContext`, not the template's pooled `AddSqlServerDbContext`, so its interceptors come from the request's scope and no second service provider is built
- `/health-report` is only mapped in Development; the template maps it everywhere
- MediatR stays on 12.5.0, the last Apache-2.0 release; the template uses MediatR 14, which is licensed under RPL-1.5 (reciprocal) or a paid commercial licence. Dependabot is told to ignore MediatR 13 and later, security updates included
- Use cases live in `UseCases/{Feature}/{Commands,Queries}`, return `ErrorOr<T>` and are mapped to HTTP with typed results
- Manual mapping replaces AutoMapper; Vogen replaces hand-written ID value converters; aggregate specification classes replace one-class-per-spec
- Swagger UI is replaced by Microsoft.AspNetCore.OpenApi and Scalar (`/scalar/v1`)
- Migrations are regenerated as a fresh `Initial` for each of `NorthwindDbContext` and `NorthwindIdentityDbContext`
- Tests use xunit v3 and AwesomeAssertions, with a new `Architecture.Tests` project
- Repository files (CI, PR and issue templates, Dependabot, AGENTS.md files, template ADRs) follow the template

### Consequences

- ✅ Layout, conventions and tooling match the template
- ✅ Supported runtime and current package versions
- ❌ Existing databases need the fresh `Initial` migrations applied to an empty database; the schema is the same apart from the template's audit columns (`CreatedBy`, `UpdatedBy`)
- ❌ Git history for moved files needs `git log --follow`

## Links

- [SSW Clean Architecture template](https://github.com/SSWConsulting/SSW.CleanArchitecture)
