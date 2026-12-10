# Northwind 365 - Implementation Patterns

Conventions, migrations and coding patterns for the Domain, Application, Infrastructure and WebUI layers. The examples use the Northwind domain; read the existing code under `src/Application/UseCases/` before writing a new use case.

## Conventions

- **No AutoMapper** - Use manual mapping with `Select()` projections
- **Strongly-typed IDs** - Entities use Vogen value objects over the existing key types: `[ValueObject<int>]` for `CategoryId`, `ProductId`, `OrderId`, `EmployeeId`, `RegionId`, `ShipperId`, `SupplierId`; `[ValueObject<string>]` for `CustomerId`, `TerritoryId`. Do not switch to `Guid`
- **Factory methods** - Create aggregates via static `Create()` methods, not constructors
- **Specifications** - One class per aggregate in the Domain layer (`{Aggregate}Spec`), with static factory methods per query (for example `CustomerSpec.ById`)
- **FluentValidation** - Validator in the same file as the Command/Query. Length limits are `const` fields on the domain type that owns the value (`Customer.CompanyNameMaxLength`, `Address.CityMaxLength`, `PostCode.NumberMaxLength`, `Phone.NumberMaxLength`, `Product.ProductNameMaxLength`); the domain enforces each with a guard where the value is set, and the EF configurations (`HasMaxLength`) and validators reuse the constant, so each limit is defined once. No configuration uses a literal length; a column that holds another type's value uses that type's constant (an order's `CustomerID` uses `Customer.IdMaxLength`). The `Address` limits apply to every aggregate that has an address (customers, suppliers, employees, orders). Each command has its own validator and its own rules; commands do not share a validator base class or an interface, even when their fields match (`CreateCustomerCommand` and `UpdateCustomerCommand`). For both customer commands every field must be present (not null), because every Customers column is NOT NULL, and only the ID and company name must be non-empty
- **JSON numbers** - `NumberHandling` is `Strict` (`src/WebUI/DependencyInjection.cs`), so numbers sent as strings are rejected; this keeps number schemas plain in the OpenAPI document and the generated client
- **MediatR pipeline** - Registered explicitly in `src/Application/DependencyInjection.cs`: `LoggingBehaviour<>` as a request pre-processor (MediatR does not auto-register pre/post processors during assembly scanning), then the unhandled-exception, validation and performance behaviours. A new pre/post processor must be added there by hand
- **Namespaces** - `Northwind.<Layer>`
- **Awesome Assertions** - Use `Should()` syntax in tests
- **New use cases** - Copy the shape of existing use cases in `src/Application/UseCases/{Categories,Customers,Orders,Products}/`

## EF Migrations

There are two contexts, so `--context` is required on every command. Run from the repository root with the .NET 11 SDK and `dotnet-ef` 11:

```bash
# Northwind data
dotnet ef migrations add YourMigration --context NorthwindDbContext --project ./src/Infrastructure --startup-project ./src/WebUI --output-dir ./Persistence/Migrations

# ASP.NET Core Identity
dotnet ef migrations add YourMigration --context NorthwindIdentityDbContext --project ./src/Infrastructure --startup-project ./src/WebUI --output-dir ./Identity/Migrations

# Check for model changes that have no migration
dotnet ef migrations has-pending-model-changes --context NorthwindDbContext --project ./src/Infrastructure --startup-project ./src/WebUI
```

Migrations apply through `MigrationService` (Identity first, then Northwind), never at WebUI startup: Aspire runs it locally, and in the container `docker/entrypoint.sh` runs it before the web app starts. `Seed:Enabled` turns seeding on (unset: only in Development) and `Database:CreateIfMissing` (default `true`) set to `false` makes a missing database an error instead of creating it. Seeding runs under a session `sp_getapplock` held on its own unpooled `SqlConnection` (not EF's, which a retrying execution strategy can reopen as a new session without the lock); before each seed step it checks `APPLOCK_MODE` and throws if the lock is lost, so the migrator exits non-zero instead of seeding unlocked. Every seed step skips a table that already has rows, so it is safe to run on every start. Write backward-compatible migrations (expand, then contract in a later release): a deployed staging slot migrates the database that production shares and still uses until the swap, so the old code must keep working against the new schema. Both contexts share one database and the `__EFMigrationsHistory` table. `NorthwindDbContext` and `NorthwindIdentityDbContext` constructors take only `DbContextOptions<T>`; add interceptors in `AddInfrastructure`, not in constructors. `NorthwindDbContext` is registered with `AddDbContext` (not pooled) so its interceptors are resolved from the request's scope.

## Commands (Create/Update/Delete)

Location: `src/Application/UseCases/{Feature}/Commands/{CommandName}/{CommandName}.cs`. One file holds the request record, an `internal sealed` handler and the validator. Adapted from `CreateProductCommand`:

```csharp
public record CreateProductCommand(string ProductName, decimal? UnitPrice, int? SupplierId, int? CategoryId,
    bool Discontinued) : IRequest<ErrorOr<int>>;

internal sealed class CreateProductCommandHandler(INorthwindDbContext dbContext)
    : IRequestHandler<CreateProductCommand, ErrorOr<int>>
{
    public async Task<ErrorOr<int>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var product = Product.Create(
            request.ProductName,
            request.CategoryId is { } categoryId ? CategoryId.From(categoryId) : null,
            request.SupplierId is { } supplierId ? SupplierId.From(supplierId) : null,
            request.UnitPrice,
            request.Discontinued);

        dbContext.Products.Add(product);
        await dbContext.SaveChangesAsync(cancellationToken);

        return product.Id.Value;
    }
}

internal sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.ProductName).NotEmpty().MaximumLength(Product.ProductNameMaxLength);
    }
}
```

Every command must return `ErrorOr<T>` (use `ErrorOr<Success>` when there is nothing to return, as `CreateCustomerCommand` does). `ValidationErrorOrResultBehavior` is constrained to `IErrorOr` responses, so a command returning anything else is silently never validated. `tests/Architecture.Tests` (`Commands_ShouldReturnErrorOr`) enforces this. Validation failures become `Error.Validation` entries whose code is the property name.

## Queries (Read)

Location: `src/Application/UseCases/{Feature}/Queries/{QueryName}/{QueryName}.cs`. The query, its view model and DTOs, and the handler share one file (`GetCategoriesListQuery.cs`):

```csharp
public record GetCategoriesListQuery : IRequest<CategoriesListVm>;

public class CategoriesListVm
{
    public required IList<CategoryLookupDto> Categories { get; init; }
}

public class CategoryLookupDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
}

internal sealed class GetCategoriesListQueryHandler(INorthwindDbContext dbContext)
    : IRequestHandler<GetCategoriesListQuery, CategoriesListVm>
{
    public async Task<CategoriesListVm> Handle(GetCategoriesListQuery request, CancellationToken cancellationToken)
    {
        var categories = await dbContext.Categories
            .Select(c => new CategoryLookupDto { Id = c.Id.Value, Name = c.CategoryName })
            .ToListAsync(cancellationToken);

        return new CategoriesListVm { Categories = categories };
    }
}
```

DTOs and view models are classes with `required ... { get; init; }` properties, not positional records. This keeps which fields the OpenAPI document marks required, and so the generated TypeScript types, stable. Detail queries that can miss return `ErrorOr<Vm>` (`GetProductDetailQuery`). DTO type names and property order are part of the API contract: the generated TypeScript client and the CSV column order depend on them. `INorthwindDbContext` exposes only `Categories`, `Customers`, `Orders`, `Products` and `Suppliers`.

## Domain Entities with Strongly-Typed IDs (Vogen)

Location: `src/Domain/{Feature}/` (Categories, Customers, Employees, Orders, Products, Regions, Shipping, Supplying, Territories). Each aggregate gets its own folder; a child entity such as `EmployeeTerritory` stays with the aggregate that owns it.

```csharp
[ValueObject<int>]
public readonly partial struct CategoryId;

public class Category : AggregateRoot<CategoryId>
{
    public const int CategoryNameMaxLength = 15;

    private Category() { } // Needed for EF Core

    public static Category Create(string categoryName, string description, byte[] picture)
    {
        if (categoryName is not null)
            ThrowIfGreaterThan(categoryName.Length, CategoryNameMaxLength, nameof(categoryName));

        return new Category { CategoryName = categoryName!, Description = description, Picture = picture };
    }

    public string CategoryName { get; private set; } = null!;
    // ...
}
```

Create IDs with `CategoryId.From(...)`. All IDs are registered in `src/Infrastructure/Persistence/Configuration/VogenEfCoreConverters.cs` (one `[EfCoreConverter<...>]` attribute each) and `RegisterAllInVogenEfCoreConverters()` runs in `ConfigureConventions`; do not add `HasConversion` calls. `OrderDetail` (composite key, `Auditable`) and `EmployeeTerritory` (join entity) are the accepted exceptions to the aggregate/entity base classes.

## Domain Events

Events are dispatched after `SaveChangesAsync()` by `DispatchDomainEventsInterceptor`.

**Define event** in `src/Domain/{Feature}/` (`src/Domain/Customers/CustomerCreatedEvent.cs`):
```csharp
public record CustomerCreatedEvent(CustomerId CustomerId) : IDomainEvent;
```

**Raise from aggregate**: `Customer.Create` calls `customer.AddDomainEvent(new CustomerCreatedEvent(customer.Id))`.

**Handle event** in `src/Application/UseCases/{Feature}/EventHandlers/` (`CustomerCreatedHandler.cs`):
```csharp
internal sealed class CustomerCreatedHandler(INotificationService notificationService)
    : INotificationHandler<CustomerCreatedEvent>
{
    public async Task Handle(CustomerCreatedEvent notification, CancellationToken cancellationToken)
    {
        await notificationService.SendAsync(new MessageDto("From", "To", "Subject - Welcome to Northwind365", "Body"));
    }
}
```

## Domain rules that can fail

Domain methods that can reject input return `ErrorOr<T>` with errors from `{Feature}Errors` (for example `CustomerErrors`). Example: `Customer.UpdatePhone` and `UpdateFax` return `CustomerErrors.PhoneNotInQueensland` / `FaxNotInQueensland` for Queensland customers whose numbers break the business rule (the rule applies only to a number that is present; an empty phone or fax is accepted), and `Customer.Create` returns `ErrorOr<Customer>` with the same errors, so the rule holds on create too. Random seed and test data can land in Queensland, so the seeder and `CustomerFactory` fall back to `07` numbers when `Create` rejects the random ones. Those errors are `Error.Validation` with the property name as code, so the API reports a 400 validation problem keyed by `Phone` or `Fax`.

## Minimal API Endpoints

All routes are relative to the `/app` path base (see "Site layout and pipeline order" below): a route mapped as `api/customers` is served at `/app/api/customers`. Do not add `app` to route templates.

Location: `src/WebUI/Endpoints/{Feature}Endpoints.cs` (`CategoryEndpoints`, `CustomerEndpoints`, `OrderEndpoints`, `ProductEndpoints`, `ConfigEndpoints`). All five build a group with `app.MapApiGroup("customers")` (route prefix `api/`, tag, defined in `Extensions/WebApplicationExt.cs`). The first four set authorization on the group with `RequireAuthorization()`. `ConfigEndpoints` is the exception: its one endpoint calls `AllowAnonymous()` and is read-only, returns the SPA's run-time configuration (the Application Insights connection string, not a secret) straight from `IConfiguration`, and has no use case, so it sends no MediatR request. `OrderEndpoints` is read-only: one `GET /api/orders` (`GetOrdersList`), newest first, built from `OrderSpec.NewestFirst()` and a single projection query. The product read endpoints (list, detail, CSV download) add `AllowAnonymous()` to opt out, so product writes need a login and any new product endpoint is protected by default. Endpoints must not reference the DbContext (architecture test); they send a MediatR request and map the result (except `ConfigEndpoints`, above). From `CustomerEndpoints`:

```csharp
group
    .MapPost("/", async ([FromBody] CreateCustomerCommand command, ISender sender, CancellationToken ct) =>
    {
        var result = await sender.Send(command, ct);
        return result.Match(_ => TypedResults.Created(), CustomResult.Problem);
    })
    .WithName("CreateCustomer")
    .ProducesPost();
```

Response metadata comes from `Extensions/EndpointRouteBuilderExt.cs`: `ProducesGet<T>()` (200, 404, 500), `ProducesCsvFile()` (200 `text/csv` declared as `Stream`, 404, 500), `ProducesPost()` (201 with no body, validation problem, 500), `ProducesPost<T>()` (201 with a `T` body), `ProducesPut()` (204, 404, validation problem, 500), `ProducesDelete()` (204, 404, 500). Delete endpoints and `CreateCustomer` add `.ProducesProblem(StatusCodes.Status409Conflict)`.

Mapping of results (`Extensions/CustomResult.cs`): all-validation errors give a 400 validation problem keyed by error code (the property name), not found gives 404 with the error description as title, a conflict (for example deleting a product that has orders, or creating a customer whose ID already exists) gives 409, anything else 500. Handlers check these cases explicitly and return `ErrorOr` errors rather than relying on database exceptions: creating or updating a product whose category or supplier does not exist returns a 400 validation problem keyed by `CategoryId` / `SupplierId` (`ProductErrors.CategoryNotFound` / `SupplierNotFound`). Creating a customer returns 201 with no body; creating a product returns 201 with the new `int` id in the body and no location (`TypedResults.Created((string?)null, id)`). Updates and deletes return 204. Keep `WithName` values stable: they become method names in the Angular client.

CSV download endpoints (`/api/products/download`, `/api/customers/download`) use `ProducesCsvFile()` so NSwag emits `FileResponse`. Keep it that way.

## Authentication endpoints

`MapApiGroup("auth").MapIdentityApi<ApplicationUser>()` in `Program.cs` maps the Identity endpoints under `/api/auth`. They have no endpoint names, so the OpenAPI setup fills `operationId` as `{Method}{PascalPath}` (for example `PostApiAuthLogin`); the SPA calls `postApiAuthLogin` and others in the generated client, so do not change that transformer without regenerating and checking the SPA.

## OpenAPI and the Angular client

Debug builds of `src/WebUI` (without `SkipNSwag`) write `wwwroot/api/specification.json` and regenerate `ClientApp/src/app/northwind-traders-api.ts` with NSwag (`src/WebUI/nswag.json`, `fromDocument`). Both files are generated: do not edit them by hand. `-p:SkipNSwag=True` skips generation, and Release builds never regenerate. The OpenAPI document is OpenAPI 3.0. Document generation starts the app host at build time, and so does `dotnet ef`, so health-check and database setup must not throw without a connection string. The document is served at `/app/openapi/v1.json`; its path keys stay `/api/...` and its `servers` URL ends with `/app` (taken from the request, so behind a proxy it follows `X-Forwarded-Proto` when forwarded headers are enabled). The build-time document has no `servers`, so the path base does not change the generated client. Interactive docs are at `/app/scalar/v1`; Scalar loads `openapi/v1.json` relative to the path base. `JsonNumberHandling.Strict` and the schema transformer in `src/WebUI/DependencyInjection.cs` (closed DTO objects) shape the document and so the client.

## Site layout and pipeline order

`src/WebUI/Program.cs` serves the static marketing site (`src/MarketingSite/`) at the root and the application under `/app` (`SitePaths.App` in `Extensions/MarketingSiteExt.cs`). Keep this middleware order:

1. Exception handler / HSTS
2. `UseHealthChecks()` - `/health` (and `/health-report` in Development) at the site root, for the hosting health probe
3. `UseHttpsRedirection()`
4. `UseMarketingSite(SitePaths.App)` - a terminal branch for every path outside `/app`: default files, static files from `<output>/MarketingSite`, then `404.html` with status 404. Every response of the branch gets the marketing `Content-Security-Policy` (scripts from this origin and Google's tag only); `/app` responses do not. Nothing at the root reaches routing
5. `UsePathBase(SitePaths.App)`, then `UseAppCanonicalPath()` - `/app` redirects to `/app/` and `/APP/x` to `/app/x` (308, query string kept)
6. `UseRouting()` - explicit, after the path base. Without it `WebApplication` adds routing at the start of the pipeline, before `/app` is stripped, and no endpoint matches
7. `UseStaticFiles()` (the SPA build in `wwwroot`), `UseAuthentication()`, `UseAuthorization()`, then the endpoints, `UseEventualConsistencyMiddleware()`, `MapDefaultEndpoints()` and `MapFallbackToFile("index.html")`

`UsePathBase` alone still lets `/api/...` through at the root; the terminal marketing branch is what returns 404 there. Endpoints mapped by shared code also move under `/app` (the Development-only `/alive` is `/app/alive`); middleware placed before step 4 stays at the root. The marketing files are linked `Content` in `WebUI.csproj`; when the folder is missing (tools that start the app at build time) the branch uses an empty file provider and returns 404, and logs a startup warning naming the expected path unless `BuildTimeTools.IsRunning` (the same build-time tool check the health checks use).

## Specifications

Location: `src/Domain/{Feature}/{Aggregate}Spec.cs`

One specification class per aggregate (`CustomerSpec`, `OrderSpec`, `ProductSpec`) extends `SingleResultSpecification<T>` or `Specification<T>`; static factory methods build each query.

```csharp
public sealed class ProductSpec : SingleResultSpecification<Product>
{
    public static ProductSpec ById(ProductId productId)
    {
        var spec = new ProductSpec();
        spec.Query.Where(p => p.Id == productId);
        return spec;
    }
}
```

Usage in commands and queries (`WithSpecification` comes from `Ardalis.Specification.EntityFrameworkCore`):

```csharp
await dbContext.Products.WithSpecification(ProductSpec.ById(ProductId.From(id))).FirstOrDefaultAsync(cancellationToken);
```
