# Defect Management

## Severity - how badly it hurts the product

| Severity | Definition | Examples from this system |
|---|---|---|
| **Critical / Blocker** | Data loss, data corruption, or the system is unusable. No workaround. | Checkout decrements stock without creating an order; two orders both consume the last unit; the API will not start. |
| **High** | A core function is broken, with no reasonable workaround. | Cancelling an order never returns stock; order total disagrees with the lines; illegal status transition accepted. |
| **Medium** | A function is broken but a workaround exists, or a non-core function fails. | Order history is not sorted; a validation message names the wrong field; 500 returned where 404 is correct. |
| **Low** | Cosmetic or documentation. | Swagger description out of date; a message with a typo. |

## Priority - how soon it must be fixed

| Priority | Meaning |
|---|---|
| **P1 - Immediate** | Blocks release or testing. Fix now. |
| **P2 - High** | Must ship in this release. |
| **P3 - Medium** | Should ship if time allows. |
| **P4 - Low** | Backlog. |

Severity and priority are **independent**. A typo on the landing page is Low severity but can
be P1 before a demo; an edge-case crash nobody hits can be Critical severity at P3.

## Defect lifecycle

```
New -> Assigned -> Open (in progress) -> Fixed -> Retest
                                                   |
                              +--------------------+-------------------+
                              |                                        |
                           Verified -> Closed                      Reopened -> Assigned
```

Other end states: **Rejected** (not a defect), **Duplicate**, **Deferred** (accepted for a
later release, needs written sign-off), **Cannot reproduce** (returned with a request for data).

## Defect report template

```
ID:           DEF-000
Title:        <one line, what is wrong - not what you expected>
Module:       Products / Customers / Cart / Checkout / Orders
Severity:     Critical | High | Medium | Low
Priority:     P1 | P2 | P3 | P4
Environment:  Build <sha>, .NET 8, SQLite/SQL Server, local/CI
Reported by:  <name>          Date: <date>

Preconditions:
  <state the system must be in>

Steps to reproduce:
  1.
  2.
  3.

Test data:
  <exact request body, ids, quantities>

Expected result:
  <what the specification says>

Actual result:
  <what happened, with status code and response body>

Evidence:
  <log excerpt, traceId, screenshot>

Reproducibility: Always | Intermittent (x of y attempts) | Once
```

## Worked example

```
ID:           DEF-001
Title:        Stock is decremented when checkout fails on a later cart line
Module:       Checkout
Severity:     Critical
Priority:     P1
Environment:  Build 4f21ab9, .NET 8, SQLite, local

Preconditions:
  Product A: stock 10. Product B: stock 1.
  Customer 7 cart: A x2, B x5. Shipping address present.

Steps to reproduce:
  1. POST /api/orders  { "customerId": 7 }
  2. GET /api/products/{A}

Test data:
  A = 14 (stock 10), B = 15 (stock 1)

Expected result:
  409 Conflict, and product A stock remains 10 because the transaction rolls back.

Actual result:
  409 Conflict returned, but product A stock reads 8. Stock was consumed by an order
  that does not exist; GET /api/customers/7/orders returns no new order.

Evidence:
  traceId 0HMV9A2K3J1L7:00000003; the stock update was committed outside the transaction scope.

Reproducibility: Always (5 of 5)
```

**Why this one is Critical:** inventory silently drifts down on every failed checkout, so the
system eventually refuses to sell goods it still holds. There is no workaround short of a
manual stock correction.

## Regression protection

Every defect at Critical or High must be closed with an automated test that fails on the old
build and passes on the fix - for the example above, that test is
`Checkout_WithOneUnavailableLine_RollsBackEveryLine`.
