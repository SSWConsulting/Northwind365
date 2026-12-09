# Keep int and string underlying types for Vogen IDs

- Status: accepted
- Deciders: Northwind 365 maintainers
- Date: 2026-12-05
- Tags: ddd, vogen, strongly-typed-ids, database

## Context and Problem Statement

The template uses Vogen `[ValueObject<Guid>]` IDs generated with `Guid.CreateVersion7()` ([ADR](20241118-use-vogen-to-simplify-strongly-typed-ids.md)). Northwind 365 models the classic Northwind schema: integer identity keys for categories, products, orders, employees, regions, shippers and suppliers, and string keys for customers (`CustomerId`) and territories (`TerritoryId`). Which underlying types should the Vogen IDs use?

## Decision Drivers

- Keep column types, existing data and the public API contract unchanged
- Northwind is a sample of the original schema, which uses these key types
- Get the Vogen and EF Core benefits (one converter class, no `HasConversion` calls)

## Considered Options

1. Move every ID to `Guid` as in the template
2. Keep the existing underlying types and wrap them with Vogen

## Decision Outcome

Chosen option: "Keep the existing underlying types and wrap them with Vogen", because changing key types would alter the database schema, seeded data and API payloads for no functional gain.

- `[ValueObject<int>]`: `CategoryId`, `ProductId`, `OrderId`, `EmployeeId`, `RegionId`, `ShipperId`, `SupplierId`
- `[ValueObject<string>]`: `CustomerId`, `TerritoryId`
- One `[EfCoreConverter<...>]` class lists all nine IDs, registered with `RegisterAllInVogenEfCoreConverters()` in `ConfigureConventions`
- Create IDs with `XxxId.From(...)`; there are no `HasConversion` calls in entity configurations

### Consequences

- ✅ Columns stay `int` or `nvarchar`; identity columns keep generating values in SQL Server
- ✅ API contracts keep numeric and string IDs
- ❌ Differs from the template, so template code that assumes `Guid` IDs (`Guid.CreateVersion7()`, `id.Value` as `Guid`) needs adapting
- ❌ An uninitialised Vogen struct holds `0` or `null`, which EF Core must treat as unset to generate temporary keys; integration tests cover this

## Links

- [Use Vogen to simplify strongly typed IDs](20241118-use-vogen-to-simplify-strongly-typed-ids.md)
