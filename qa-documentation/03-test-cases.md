# Detailed Test Cases

Format: preconditions, steps, test data, expected result. The **Actual result** and
**Status** columns are filled in during a run - see `04-execution-log-template.md`.

Base URL: `http://localhost:5100`

---

## TC-001 - Create product with valid data (SC-01, High)

**Preconditions:** API running; SKU `KB-001` not already used.

**Steps**
1. `POST /api/products`
2. Body: `{ "sku": "KB-001", "name": "Mechanical Keyboard", "price": 4999.00, "stockQuantity": 10 }`

**Expected**
- Status `201 Created`
- `Location` header points at `/api/Products/{id}`
- Response body contains the generated `id`, `sku` upper-cased, `inStock: true`

---

## TC-002 - Reject duplicate SKU (SC-02, High)

**Preconditions:** TC-001 executed, so `KB-001` exists.

**Steps**
1. `POST /api/products` with the same SKU.

**Expected**
- Status `409 Conflict`
- `Content-Type: application/problem+json`
- `detail` names the conflicting SKU

---

## TC-003 - Reject invalid price (SC-03, Medium)

**Test data:** price values `0`, `-1`, `-0.01`

**Expected:** `400 Bad Request` for each; validation message mentions price must be greater than zero.

---

## TC-004 - Add to cart within stock (SC-09, High)

**Preconditions:** product with stock 10; customer exists.

**Steps**
1. `POST /api/customers/{customerId}/cart` with `{ "productId": {id}, "quantity": 3 }`

**Expected**
- `200 OK`
- Cart shows one line, quantity 3, correct `lineTotal`
- Product stock is still 10 - adding to a cart does not reserve stock

---

## TC-005 - Reject cart quantity above stock (SC-10, Critical)

**Preconditions:** product with stock 2.

**Steps**
1. Add quantity 3 to the cart.

**Expected**
- `409 Conflict`
- `detail` reads "Insufficient stock for '<name>': requested 3, available 2."

---

## TC-006 - Cart merge rechecks stock (SC-11, Critical)

**Preconditions:** product with stock 3; cart already holds quantity 2 of it.

**Steps**
1. Add quantity 2 of the same product again.

**Expected**
- `409 Conflict` - the merged quantity of 4 exceeds the 3 available
- Cart still holds quantity 2, unchanged

**Why it matters:** checking only the incoming quantity would let a customer exceed stock in two steps.

---

## TC-007 - Successful checkout (SC-15, SC-16, SC-17, Critical)

**Preconditions:** product stock 10, price 500.00; cart holds quantity 3; customer has a shipping address.

**Steps**
1. `POST /api/orders` with `{ "customerId": {id} }`
2. `GET /api/products/{productId}`
3. `GET /api/customers/{customerId}/cart`

**Expected**
- `201 Created`; `orderNumber` matches `ORD-yyyyMMdd-XXXXXXXX`; `status: "Pending"`; `totalAmount: 1500.00`
- Stock is now 7
- Cart is empty

---

## TC-008 - Checkout rolls back when stock drops underneath the cart (SC-20, Critical)

**Preconditions:** product stock 5; cart holds quantity 5.

**Steps**
1. `PUT /api/products/{id}/stock` with `{ "stockQuantity": 2 }`
2. `POST /api/orders`
3. `GET /api/products/{id}`

**Expected**
- Step 2 returns `409 Conflict`
- Step 3 shows stock still 2 - **not** reduced, and no order created
- `GET /api/customers/{id}/orders` shows no new order

---

## TC-009 - Multi-line rollback (SC-20, Critical)

**Preconditions:** product A stock 10 (cart quantity 2), product B stock 1 (cart quantity 5).

**Steps**
1. `POST /api/orders`
2. `GET /api/products/{A}`

**Expected**
- `409 Conflict`
- Product A stock still 10 - a failure on any line must undo every line

---

## TC-010 - Boundary: order exactly all remaining stock (SC-22, High)

**Test data:** stock 4, cart quantity 4.

**Expected:** `201 Created`; stock becomes `0`; `inStock` reports `false`; stock never negative.

---

## TC-011 - Boundary: cart quantity limits (SC-14, Medium)

| Quantity | Expected |
|---|---|
| `-1` | `400 Bad Request` |
| `0` | `400 Bad Request` |
| `1` | `200 OK` (minimum valid) |
| `1000` | `200 OK` if stock allows (maximum valid) |
| `1001` | `400 Bad Request` |

---

## TC-012 - Price captured at purchase time (SC-21, High)

**Steps**
1. Place an order for a product priced 250.00.
2. `PUT /api/products/{id}/stock` and separately change the product price to 999.00.
3. `GET /api/orders/{orderId}`

**Expected:** the order line still reads `unitPrice: 250.00` and the original total.

---

## TC-013 - Order status lifecycle (SC-23, High)

**Steps:** move the order Pending to Paid, Paid to Shipped, Shipped to Delivered.

**Expected:** `200 OK` at each step; final `GET` shows `Delivered`.

---

## TC-014 - Illegal status transitions (SC-24, SC-25, High)

| From | To | Expected |
|---|---|---|
| Pending | Delivered | `409 Conflict` |
| Shipped | Cancelled | `409 Conflict` |
| Delivered | Pending | `409 Conflict` |
| Cancelled | Paid | `409 Conflict` |

**Expected in every case:** the stored status is unchanged after the rejected call.

---

## TC-015 - Cancellation returns stock (SC-26, Critical)

**Preconditions:** stock 10; order placed for quantity 4, so stock reads 6.

**Steps**
1. `PUT /api/orders/{id}/status` with `{ "status": "Cancelled" }`
2. `GET /api/products/{id}`

**Expected:** stock back to 10; order status `Cancelled`.

---

## TC-016 - Empty cart checkout (SC-18, High)

**Expected:** `400 Bad Request`, detail "Cannot place an order with an empty cart."

---

## TC-017 - Missing shipping address (SC-19, High)

**Preconditions:** customer created without a shipping address; request body omits one.

**Expected:** `400 Bad Request`, detail mentions the shipping address.

---

## TC-018 - Unknown resources (SC-05, Medium)

| Request | Expected |
|---|---|
| `GET /api/products/999999` | `404 Not Found` |
| `GET /api/orders/999999` | `404 Not Found` |
| `POST /api/orders` with unknown `customerId` | `404 Not Found` |

---

## TC-019 - Error response contract (SC-28, Medium)

**Expected on any error:** `Content-Type: application/problem+json`, body carries
`title`, `status`, `detail`, `traceId`, `instance`. A `500` must **not** expose a stack trace.

---

## TC-020 - Health endpoint (SC-29, Low)

**Expected:** `GET /health` returns `200 OK` with `{ "status": "healthy", "utc": "..." }`.
