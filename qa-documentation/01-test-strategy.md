# Test Strategy - E-Commerce Order Management

## Scope

The REST API covering products, customers, carts, checkout and the order lifecycle.
Out of scope: payment gateway integration, email notification, and any user interface.

## Test levels

| Level | What it proves | Where it lives |
|---|---|---|
| Unit | Business rules in isolation, dependencies mocked | `tests/OrderManagement.UnitTests` |
| Integration | Real HTTP pipeline, real EF Core, real transactions | `tests/OrderManagement.IntegrationTests` |
| Manual / exploratory | Usability of the contract, error messages, Swagger accuracy | this folder |

## Test types applied

- **Functional** - does each endpoint do what the specification says.
- **Smoke** - is the build worth testing at all (section 6).
- **Sanity** - targeted recheck after a focused fix.
- **Regression** - the fixed set re-run before every release (section 5).
- **Negative** - invalid input, missing resources, illegal state changes.
- **Boundary value** - stock of exactly 0, 1, and the full quantity; quantity 0, 1, 1000, 1001.
- **API contract** - status codes, response shape, `application/problem+json` on error.
- **Database** - stock movement and rollback on a failed checkout.

## Entry criteria

The build compiles, the automated suite passes in CI, and the API starts with Swagger reachable.

## Exit criteria

No open Critical or High defects; every Medium either fixed or accepted in writing;
the regression checklist fully executed on the release candidate.

## Risk areas, ranked

1. **Overselling** - two orders consuming the same last unit. Highest business impact.
2. **Partial checkout** - stock decremented without an order written, or the reverse.
3. **Illegal status moves** - a delivered order returning to pending, or a shipped order cancelled.
4. **Price drift** - an order total recalculated from a price changed after purchase.
5. **Cart merge errors** - adding the same product twice bypassing the stock check.

## Environment

.NET 8, SQLite for local and CI runs, SQL Server as the configured production provider.
Base URL for manual testing: `http://localhost:5100`. Swagger UI at `/swagger`.
