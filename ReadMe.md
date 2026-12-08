![SSW Banner](https://raw.githubusercontent.com/SSWConsulting/SSW.Rules.Content/main/_docs/images/ssw-banner.png)

# Northwind 365

<div align="center">

[![SSW TV | YouTube](https://img.shields.io/youtube/channel/views/UCBFgwtV9lIIhvoNh0xoQ7Pg?label=SSW%20TV%20%7C%20Views&style=social)](https://youtube.com/@SSWTV)

[![Build and test](https://github.com/SSWConsulting/Northwind365/actions/workflows/build-and-test.yml/badge.svg)](https://github.com/SSWConsulting/Northwind365/actions/workflows/build-and-test.yml)
[![contributions welcome](https://img.shields.io/badge/contributions-welcome-brightgreen.svg?style=flat)](https://github.com/SSWConsulting/Northwind365/issues)

</div>

Northwind 365 is a sample application built using .NET 11, ASP.NET Core, Entity Framework Core and Angular. It follows the [SSW Clean Architecture template](https://github.com/SSWConsulting/SSW.CleanArchitecture/).

The initial construction of this project is explained in the following blog posts:

* [Code: Northwind Traders with Entity Framework Core](https://jasontaylor.dev/northwind-traders-with-entity-framework-core/)
* [Create Northwind Traders Code First with Entity Framework Core – Part 1](https://jasontaylor.dev/create-northwind-traders-code-first-with-entity-framework-core-part-1/)
* [Create Northwind Traders Code First with Entity Framework Core – Part 2](https://jasontaylor.dev/create-northwind-traders-code-first-with-entity-framework-core-part-2/)

## Learning Resources

You're interested learning more about Clean Architecture, please see this excellent video by Matt Goldman:

* [Clean Architecture with ASP.NET Core and MAUI](https://www.youtube.com/live/K9ryHflmQJE?si=VC2FtSZiAA3CxSsK)

Alternatively, SSW has many great rules about Clean Architecture:

* [SSW Rules - Clean Architecture](https://www.ssw.com.au/rules/rules-to-better-clean-architecture/)

If you'd like to start a new project using Clean Architecture, you can use the SSW Clean Architecture template:

* [SSW Clean Architecture Template](https://github.com/SSWConsulting/SSW.CleanArchitecture/)

You can also find a collection of commumity projects built on Clean Architecture here:

* [Awesome Clean Architecture](https://github.com/SSWConsulting/awesome-clean-architecture)

## Getting Started

Use these instructions to get the project up and running.

### Prerequisites

You will need the following tools:

* [Visual Studio or VS Code](https://visualstudio.microsoft.com/downloads/), or [Rider](https://www.jetbrains.com/rider/download/)
* [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download) (the version is pinned in `global.json`)
* [Docker](https://www.docker.com/products/docker-desktop/) - Aspire runs SQL Server in a container, and the integration tests use one
* [Aspire CLI](https://aspire.dev/get-started/install-cli/)
* [Node.js](https://nodejs.org/en/) version 20.10 LTS or later - Recommended to install using [nvm](https://github.com/nvm-sh/nvm) or [nvm for Windows](https://github.com/coreybutler/nvm-windows)
* Angular CLI (version 17 or later) - install by running `npm install -g @angular/cli`

### Run the application

At the root directory, run:

```bash
aspire run
```

Aspire starts a SQL Server container, runs the migration service (applies the migrations for both DbContexts and seeds sample data in Development), and then starts the web app. The Aspire dashboard shows the URL of each resource.

* Web UI: the Angular SPA is served by the web app. In Development the web app starts the SPA dev server at [https://localhost:44427/](https://localhost:44427/)
* API reference (Scalar): `/scalar/v1` on the web app's HTTPS address, for example [https://localhost:44376/scalar/v1](https://localhost:44376/scalar/v1)
* OpenAPI document: `/openapi/v1.json`

The `WebUI` project doesn't start on its own unless `ConnectionStrings:Northwind` is set: the Aspire AppHost supplies it, and the migration service creates the database.

To build and test without Aspire:

```bash
dotnet build
dotnet test
```

The integration tests in `tests/WebUI.IntegrationTests` start SQL Server in Docker, so Docker must be running.

### Project layout

```
src/
  Domain/          Entities, value objects, specifications, domain events
  Application/     Use cases (commands and queries), validators
  Infrastructure/  EF Core, ASP.NET Core Identity, CSV export
  WebUI/          Minimal API endpoints, OpenAPI, hosts the Angular app
    ClientApp/     Angular SPA
tools/
  AppHost/         Aspire orchestration
  MigrationService/ Migrations and seeding
tests/
  Architecture.Tests/  Domain.UnitTests/  WebUI.IntegrationTests/
docs/adr/          Architecture decision records
```

### Database migrations

There are two DbContexts, `NorthwindDbContext` and `NorthwindIdentityDbContext`, so `--context` is required. Outside Aspire the web project has no connection string and refuses to start, so set one first; these commands only build the model and never connect to it:

```bash
export ConnectionStrings__Northwind="Server=localhost;Database=Northwind;Encrypt=False"

dotnet ef migrations add <Name> --context NorthwindDbContext --project ./src/Infrastructure --startup-project ./src/WebUI --output-dir ./Persistence/Migrations
dotnet ef migrations add <Name> --context NorthwindIdentityDbContext --project ./src/Infrastructure --startup-project ./src/WebUI --output-dir ./Identity/Migrations
```

Migrations are applied by the Aspire migration service, not when the web app starts.

The .NET 11 upgrade reset the migrations to a fresh `Initial` migration per context, so a database created before the upgrade cannot be migrated forward and has to be recreated; for the local Aspire database, run the "Drop Database" command on the `Northwind` resource in the Aspire dashboard (registered by `WithDropDatabaseCommand` in `tools/AppHost`), then restart the `migrations` resource (or run `aspire run` again) so the migration service creates and migrates it again.

### Regenerating the TypeScript client

The Angular app calls the API through a generated client, `src/WebUI/ClientApp/src/app/northwind-traders-api.ts`. A Debug build of `src/WebUI` writes the OpenAPI document to `src/WebUI/wwwroot/api/specification.json` and regenerates the client with NSwag:

```bash
dotnet build src/WebUI -c Debug
```

Add `-p:SkipNSwag=true` to skip generation. Commit the regenerated files with your API change.

## Technologies

* .NET 11
* ASP.NET Core 11
* Entity Framework Core 11
* .NET Aspire
* Angular 17

### Other Packages

* MediatR
* FluentValidation
* ErrorOr
* Vogen
* Ardalis.Specification
* NSwag (TypeScript client generation) and Scalar (API reference)

### Testing Packages

* xUnit v3
* NSubstitute
* TestContainers
* AwesomeAssertions
* NetArchTest
* Respawn
* Bogus

## Architecture decisions

Architecture decision records are in [docs/adr](docs/adr). `AGENTS.md` files at the root, in `src` and in `tests` describe the conventions for contributors and coding agents.

## Marketing

Marketing site can be found at [northwind365.com](https://northwind365.com/) which is deployed
from [Northwind365.Website](https://github.com/SSWConsulting/Northwind365.Website).

## License

This project is licensed under the MIT License - see
the [LICENSE.md](https://github.com/SSWConsulting/Northwind365/blob/main/LICENSE) file for details.
