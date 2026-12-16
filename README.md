# E-Commerce Order Management API

ASP.NET Core 8 Web API for products, customers, shopping carts and orders, built around one
hard requirement: **the system must never sell stock it does not have, and must never consume
stock for an order that was not created.**

Written as a portfolio project to demonstrate backend engineering *and* software testing:
transactional checkout, an explicit order state machine, 56 automated tests, and a full manual
QA documentation set in [`qa-documentation/`](qa-documentation).

## Screenshots

Swagger UI against a running instance.

| Endpoints and schemas | Checkout contract |
| --- | --- |
| [![API overview](docs/screenshots/01-swagger-overview.png)](docs/screenshots/01-swagger-overview.png) | [![POST /api/Orders](docs/screenshots/02-place-order-endpoint.png)](docs/screenshots/02-place-order-endpoint.png) |

The second shot shows `POST /api/Orders` in full: the request body, the `201` response, and the
`400` and `409` problem responses that the transactional checkout returns when a line is short
or the order state forbids the move.

## Architecture

```
src/
  OrderManagement.Domain          entities, order state machine, domain exceptions
  OrderManagement.Application     DTOs, interfaces, service layer (business rules)
  OrderManagement.Infrastructure  EF Core, repositories, transactional unit of work
  OrderManagement.Api             controllers, exception middleware, Swagger
tests/
  OrderManagement.UnitTests       33 tests, dependencies mocked with Moq
  OrderManagement.IntegrationTests 19 tests, real HTTP + real EF Core transactions
qa-documentation/                 strategy, scenarios, test cases, defect process
```

### The rules that drive the design

| Rule | How it is enforced |
|---|---|
| Never oversell | Stock is re-checked **inside** the checkout transaction, not only when the cart is filled. |
| All or nothing | `IUnitOfWork.BeginTransactionAsync` wraps the whole checkout; any failure rolls back every line. |
| History is immutable | `OrderItem.UnitPrice` copies the price at purchase time, so a later price change cannot rewrite an order. |
| Totals cannot drift | `Order.TotalAmount` is computed from the lines and ignored by EF, so no stored total can disagree with them. |
| Status cannot go backwards | `Order.AllowedTransitions` is an explicit map; anything not on it returns 409. |
| Cancelling restores stock | Cancellation returns every line's quantity inside the same transaction. |
| One cart row per product | Unique index on `(CustomerId, ProductId)`; repeat adds merge and re-check stock. |

## Running it

Requires the .NET 8 SDK.

```bash
dotnet restore
dotnet run --project src/OrderManagement.Api
```

Swagger UI at `/swagger`, health probe at `/health`. Migrations are applied at start-up.
SQLite by default; set `"Database": { "Provider": "SqlServer" }` and supply the connection
string via user-secrets to run against SQL Server.

## API

| Method | Route | Purpose |
|---|---|---|
| GET/POST | `/api/products` | List and create products |
| GET | `/api/products/{id}` | Single product |
| PUT | `/api/products/{id}/stock` | Adjust inventory |
| POST | `/api/customers` | Register a customer |
| GET/POST | `/api/customers/{id}/cart` | View and add to cart |
| DELETE | `/api/customers/{id}/cart/{productId}` | Remove a cart line |
| GET | `/api/customers/{id}/orders` | Order history, newest first |
| POST | `/api/orders` | Checkout the cart (transactional) |
| GET | `/api/orders/{id}` | Single order with lines |
| PUT | `/api/orders/{id}/status` | Move the order along its lifecycle |

Status codes follow the usual contract: `201` on create, `400` for validation and business-rule
failures, `404` for unknown resources, `409` for conflicts including insufficient stock and
illegal status transitions. Every error returns `application/problem+json` with a `traceId`.

## Testing

```bash
dotnet test                                        # all 56
dotnet test tests/OrderManagement.UnitTests        # 33, milliseconds
dotnet test tests/OrderManagement.IntegrationTests # 19, real pipeline
dotnet test --collect:"XPlat Code Coverage"        # coverlet -> cobertura
```

**What is covered:** positive paths, negative paths, boundary values (stock 0 / 1 / exactly all;
quantity 0 / 1 / 1000 / 1001), every allowed and every illegal status transition, rollback on a
failed line, and the API response contract.

Measured on the last local run: **75.8% line and 70.2% branch coverage** for the integration
run over the application assemblies. The two runs are reported separately rather than merged,
so neither figure is the whole solution.

CI runs build with `/warnaserror`, both suites and coverage collection on every push and pull
request - see [`.github/workflows/ci.yml`](.github/workflows/ci.yml).

## Manual QA documentation

| Document | Contents |
|---|---|
| `01-test-strategy.md` | Scope, levels, types, entry/exit criteria, ranked risks |
| `02-test-scenarios.md` | 29 scenarios mapped to modules and priority |
| `03-test-cases.md` | 20 detailed cases: preconditions, steps, data, expected results |
| `04-execution-log-template.md` | Actual-result and status template with a run summary |
| `05-regression-checklist.md` | Full pre-release regression set |
| `06-smoke-and-sanity.md` | 5-minute smoke gate and targeted sanity checks |
| `07-defect-management.md` | Severity vs priority, defect lifecycle, report template, worked example |
| `08-functional-test-documentation.md` | Requirement-to-test traceability matrix |

## Verified behaviour

Checked against a running instance:

- full checkout decrements stock by exactly the quantity ordered and empties the cart
- reducing stock under a filled cart makes checkout fail with 409 and **no stock movement**
- a multi-line cart with one short line rolls back every line
- cancelling an order returns the full quantity to inventory
- Pending to Delivered is refused; the status stays unchanged

## Limitations

- Verified against SQLite. SQL Server is configured and the migration targets it, but it has
  not been exercised against a live SQL Server instance.
- `RowVersion` optimistic concurrency is configured for SQL Server only, since SQLite cannot
  generate it. Concurrent checkout of the last unit is therefore protected by the transaction
  rather than by a row version on SQLite.
- No authentication: this project demonstrates ordering and testing. JWT auth with role-based
  access control is demonstrated in the companion Employee Management API.
- No payment integration; `Paid` is a status set by the caller, not a gateway result.
- `Microsoft.OpenApi` is pinned to 1.6.22 (and `Microsoft.AspNetCore.OpenApi` to 8.0.11). From
  1.6.23 the writer emits `openapi: 3.0.4`, which the swagger-ui 5.17.10 bundled in Swashbuckle
  only accepts up to 3.0.3 - the UI then refuses to render a document that is itself valid. The
  pin can be lifted once Swashbuckle ships a newer swagger-ui.
