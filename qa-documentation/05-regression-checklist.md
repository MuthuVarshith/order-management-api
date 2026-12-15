# Regression Checklist

Run before every release, and after any change to checkout, inventory or the status machine.
The automated suite covers most of this; the manual pass exists to catch contract and message
regressions that assertions do not read.

## Automated gate (must be green first)

- [ ] `dotnet build /warnaserror` succeeds
- [ ] `dotnet test tests/OrderManagement.UnitTests` - all pass
- [ ] `dotnet test tests/OrderManagement.IntegrationTests` - all pass
- [ ] Coverage has not fallen below the previous release

## Core regression set

### Products
- [ ] Create product with valid data - 201
- [ ] Duplicate SKU - 409
- [ ] Price 0 and negative - 400
- [ ] Update stock to a positive value - 200
- [ ] Update stock to 0 - 200, `inStock: false`
- [ ] Negative stock - 400

### Customers
- [ ] Create customer - 201
- [ ] Duplicate email - 409
- [ ] Malformed email - 400

### Cart
- [ ] Add within stock - 200
- [ ] Add beyond stock - 409
- [ ] Add the same product twice, merged total exceeding stock - 409, cart unchanged
- [ ] Add inactive product - 400
- [ ] Remove item - 200
- [ ] Remove item not in the cart - 404

### Checkout (highest risk - never skip)
- [ ] Valid checkout - 201, stock decremented exactly, cart emptied
- [ ] Checkout of exactly all remaining stock - 201, stock 0
- [ ] Stock reduced under a filled cart - 409 and **stock untouched**
- [ ] One failing line in a multi-line cart - 409 and **no line consumed**
- [ ] Empty cart - 400
- [ ] No shipping address anywhere - 400
- [ ] Unknown customer - 404
- [ ] Order total equals the sum of the lines
- [ ] Price changed after purchase does not alter the order

### Order lifecycle
- [ ] Pending to Paid to Shipped to Delivered - each 200
- [ ] Pending to Delivered - 409
- [ ] Shipped to Cancelled - 409
- [ ] Delivered to anything - 409
- [ ] Cancel a Pending order - 200 and stock returned in full
- [ ] Order history newest first

### Cross-cutting
- [ ] Every error returns problem+json with a `traceId`
- [ ] No 500 exposes a stack trace
- [ ] Swagger lists every endpoint and matches the actual routes
- [ ] `/health` returns 200

## Sign-off

| Role | Name | Date | Result |
|---|---|---|---|
| Tester | | | |
| Reviewer | | | |
