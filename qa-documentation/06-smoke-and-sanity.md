# Smoke and Sanity Checklists

## Smoke test - 5 minutes

Run against every new build **before** any deeper testing. A failure here rejects the build;
nothing else is worth testing until it passes.

| # | Check | Expected | Pass/Fail |
|---|---|---|---|
| 1 | Application starts without an unhandled exception | Process stays up | |
| 2 | `GET /health` | 200, `"status": "healthy"` | |
| 3 | Swagger UI loads at `/swagger` | Page renders, endpoints listed | |
| 4 | `POST /api/products` with valid data | 201 Created | |
| 5 | `POST /api/customers` with valid data | 201 Created | |
| 6 | `POST /api/customers/{id}/cart` | 200 OK | |
| 7 | `POST /api/orders` | 201 Created | |
| 8 | `GET /api/orders/{id}` | 200, order matches what was placed | |
| 9 | Database file or schema created | Tables present | |

**Exit:** all nine pass. Any failure - reject the build and raise a Blocker defect.

## Sanity test - after a targeted fix

Narrow and deep, rather than wide and shallow. Pick the area the fix touched.

**If the fix touched inventory or checkout**
- [ ] Place a normal order - stock decrements correctly
- [ ] Force the insufficient-stock path - 409 and no stock movement
- [ ] Cancel an order - stock returns
- [ ] Confirm the specific defect scenario no longer reproduces

**If the fix touched the status machine**
- [ ] Each allowed transition still succeeds
- [ ] Each illegal transition still returns 409
- [ ] The stored status is unchanged after a rejection

**If the fix touched validation or error handling**
- [ ] The corrected message appears
- [ ] Other validation messages are unchanged
- [ ] The problem+json shape still carries `traceId`

**Outcome:** pass means proceed to the regression cycle; fail means return to development
without running the full regression set.
