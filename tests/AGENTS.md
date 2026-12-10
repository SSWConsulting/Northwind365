# Northwind 365 - Testing Patterns

Testing patterns across the integration, unit and architecture test projects.

## Running tests

Pass the project as a positional path: `dotnet test tests/<Project>`. `dotnet test --project ...` does not work, because the repo's `global.json` does not select the Microsoft Testing Platform (MTP) runner.

- All three test projects use the MTP runner (`UseMicrosoftTestingPlatformRunner`). Runner options go after `--`, for example `dotnet test tests/Domain.UnitTests -- --filter-class "*CustomerTests"`.
- `tests/WebUI.IntegrationTests` needs Docker and starts the SQL Server image named in `Common/Infrastructure/Database/SqlServerContainer.cs` (the same tag as `tools/AppHost`, so one image is pulled).

## Shared Conventions

- **Awesome Assertions** - Use `Should()` syntax for all assertions
- **xunit v3** - Pass `TestContext.Current.CancellationToken` to async calls (integration tests have `CancellationToken` on the base class)
- **Arrange / Act / Assert** comments in tests, as in the existing ones

## Integration Tests

Location: `tests/WebUI.IntegrationTests/`

- `Endpoints/<Area>/` - HTTP-level tests per area (`Auth`, `Categories`, `Config`, `Customers`, `OpenApi`, `Orders`, `Products`, `Site`). `Site/SiteLayoutTests` covers the marketing site at the root, 404s for application paths at the root, the `/app` redirects, the marketing `Content-Security-Policy` (present at the root, absent under `/app`) and `/health`. `Site/MarketingSiteFileTests` and `Middleware/AppCanonicalPathTests` do not derive from `IntegrationTestBase` and need no Docker: the first checks the copied pages for inline or disallowed scripts, the second runs `UseAppCanonicalPath` on a `DefaultHttpContext`, including an outer path base. Class names are `<UseCase>CommandTests` / `<UseCase>QueryTests` (for example `CreateCustomerCommandTests`, `GetProductsListQueryTests`). The exception is `Config/GetConfigTests`: `GET /api/config` has no use case (see `ConfigEndpoints` in `src/AGENTS.md`), so it is named after the endpoint's `WithName`, not a `Query`
- `Persistence/` - `ModelTests` checks both contexts have no pending model changes
- `MigrationService/` - `NorthwindDbContextInitializerTests` runs the real seeder
- `Common/Factories/` - Bogus-based factories (`CustomerFactory`, `ProductFactory`, `CategoryFactory`, `SupplierFactory`, `ShipperFactory`, `OrderFactory`) used to arrange data
- `Common/Infrastructure/` - the SQL Server container, `TestDatabase`, `WebUiTestFactory` and `AppPathBaseHandler`

Uses TestContainers (real SQL Server) plus Respawn to reset the database before each test. `TestDatabase` migrates both `NorthwindDbContext` and `NorthwindIdentityDbContext`. Respawn ignores only `__EFMigrationsHistory`, so it clears users too: each test arranges its own categories, suppliers and so on, and `GetAuthenticatedClientAsync()` registers a fresh user every time it is called.

```csharp
public class CreateCustomerCommandTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Command_ShouldReturnCreatedAndStoreCustomer()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand();

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var customer = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        customer.CompanyName.Should().Be("Alfreds Futterkiste");
    }
}
```

The application is served under the `/app` path base, but tests call `"/api/..."`: the anonymous and authenticated clients send every request through `AppPathBaseHandler`, which prefixes `/app`. Do not write `/app` in those test URLs.

Helpers on `IntegrationTestBase`:
- `GetAnonymousClient()` - unauthenticated `HttpClient`, requests prefixed with `/app`; follows redirects and keeps cookies like `CreateClient()`. `/api/customers`, `/api/categories` and `/api/orders` return 401 for it; the `/api/products` reads allow anonymous access and its create, update and delete return 401
- `GetAuthenticatedClientAsync()` - awaited; registers `TestUserEmail` through `/api/auth/register`, logs in through `/api/auth/login` and returns a client with the bearer token
- `GetSiteClient()` - client for the whole site: no `/app` prefix and no automatic redirects. Use it for paths at the root (marketing site, `/health`) and to assert redirects
- `GetQueryable<T>()` - no-tracking `IQueryable<T>` on `NorthwindDbContext` to verify database state
- `GetService<T>()` - resolves a service from the per-test scope (for example `NorthwindIdentityDbContext`)
- `AddAsync(entity)`, `AddRangeAsync(entities)`, `SaveAsync()` - arrange data through the context and save
- `CancellationToken` - `TestContext.Current.CancellationToken`

`Common/Utilities/ValidationProblemResponse.cs` provides `ReadValidationProblemAsync` for asserting 400 responses keyed by property name. CSV download tests check `text/csv`, the file name and the header row; `OpenApiDocumentTests` check the `/openapi/v1.json` contract (served at `/app/openapi/v1.json`), including a `servers` URL that ends with `/app`. The SPA deep-link fallback cannot be tested here: tests have no built `wwwroot/index.html`.

## Unit Tests

Location: `tests/Domain.UnitTests/` (one folder per aggregate, such as `Customers`, `Orders` and `Products`, plus `Common` for shared value objects)

Test domain logic directly: no EF Core, no mocking of infrastructure. Focus on:
- Aggregate behaviour and invariants (`Customer`, `Product`, `Category`, `Order`), including each length limit at its maximum and one over
- Value objects (`Country`, `PostCode`, `Phone`)
- The Queensland phone and fax rules, which return errors
- Domain events, read with `PopDomainEvents()`

## Architecture Tests

Location: `tests/Architecture.Tests/` (`Layer`, `Application`, `DomainModel` in `DomainTests.cs`, `Presentation`)

Uses NetArchTest to enforce:
- Layer dependencies: Domain must not reference Application or Infrastructure, Application must not reference Infrastructure, Infrastructure must not reference WebUI
- Handler names end in `CommandHandler` / `QueryHandler`, and every command returns `ErrorOr<>` (otherwise validation is skipped)
- Domain types derive from `AggregateRoot<>` / `Entity<>` or are domain events or value objects, and entities have a private parameterless constructor
- Endpoint classes do not depend on `NorthwindDbContext` or `INorthwindDbContext`

`OrderDetail` and `EmployeeTerritory` are the only accepted exclusions from the base-class rule (`AcceptedNonEntities` in `DomainTests.cs`; a test fails if either type disappears); see `docs/adr/20261205-accept-architecture-test-exclusions-for-order-detail-and-employee-territory.md`.
