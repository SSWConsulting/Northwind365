# Accept architecture test exclusions for OrderDetail and EmployeeTerritory

- Status: accepted
- Deciders: Northwind 365 maintainers
- Date: 2026-12-05
- Tags: testing, architecture-tests, ddd

## Context and Problem Statement

`tests/Architecture.Tests` enforces template rules on the Domain, for example that entities derive from `Entity<TId>` or `AggregateRoot<TId>` and have strongly-typed IDs. Two Northwind entities cannot follow those rules without changing the schema:

- `OrderDetail` has a composite key (`OrderId`, `ProductId`) and no ID of its own. It is part of the `Order` aggregate and derives from `Auditable`.
- `EmployeeTerritory` is a pure join entity between `Employee` and `Territory` with a composite key and no behaviour. It derives from no base class.

## Considered Options

1. Give both entities a surrogate ID and base class
2. Drop the rules
3. Keep the rules and list the two types as explicit exclusions

## Decision Outcome

Chosen option: "Keep the rules and list the two types as explicit exclusions", because a surrogate key would change the schema and break the original Northwind model, and dropping the rules would let new entities skip them.

The exclusions live next to the rules in `tests/Architecture.Tests` and name the two types only. Any new type that breaks a rule fails the test until it is fixed or added here with a reason.

### Consequences

- ✅ Rules stay enforced for every other entity
- ✅ The exceptions are visible in code and recorded here
- ❌ A new composite-key or join entity needs a new decision and an update to this record
