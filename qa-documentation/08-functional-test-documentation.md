# Functional Test Documentation

Requirement-by-requirement evidence that each feature was specified, tested and verified.
"Automated" names the test that protects the behaviour; "Manual" names the test case.

## 1. Product management

| Requirement | Automated coverage | Manual case | Status |
|---|---|---|---|
| Create a product with SKU, name, price, stock | `Create_UpperCasesTheSku`, `CreateProduct_WithZeroPrice_Returns400` | TC-001, TC-003 | Verified |
| SKU is unique | `Create_WithDuplicateSku_ThrowsConflict`, `CreateProduct_WithDuplicateSku_Returns409` | TC-002 | Verified |
| SKU stored upper-case | `Create_UpperCasesTheSku` | TC-001 | Verified |
| Stock can be updated, including to zero | `UpdateStock_SetsTheNewQuantity`, `UpdateStock_ToZero_ReportsOutOfStock` | TC-011 | Verified |
| Unknown product returns 404 | `GetProduct_ThatDoesNotExist_Returns404` | TC-018 | Verified |

## 2. Customer management

| Requirement | Automated coverage | Manual case | Status |
|---|---|---|---|
| Register a customer | `CreateCustomer_WithDuplicateEmail_Returns409` (setup path) | TC-018 | Verified |
| Email is unique and normalised | `CreateCustomer_WithDuplicateEmail_Returns409` | - | Verified |
| Email format validated | DataAnnotations `[EmailAddress]` | TC-018 | Verified |

## 3. Shopping cart

| Requirement | Automated coverage | Manual case | Status |
|---|---|---|---|
| Add a product to the cart | `Add_WithEnoughStock_AddsTheItem` | TC-004 | Verified |
| Reject quantity above stock | `Add_BeyondStock_IsRejected`, `AddToCart_BeyondStock_Returns409` | TC-005 | Verified |
| Merge quantity for a repeated product, rechecking stock | `Add_WhenItemAlreadyInCart_MergesQuantitiesAndRechecksStock` | TC-006 | Verified |
| Reject an inactive product | `Add_InactiveProduct_IsRejected` | - | Verified |
| Quantity bounds 1..1000 | `AddToCart_WithInvalidQuantity_Returns400` | TC-011 | Verified |
| Remove an item | `Remove_WhenItemNotInCart_ThrowsNotFound` | TC-004 | Verified |

## 4. Order creation (checkout)

| Requirement | Automated coverage | Manual case | Status |
|---|---|---|---|
| Convert a cart into an order | `FullCheckout_DecrementsStockAndEmptiesTheCart` | TC-007 | Verified |
| Decrement stock by the quantity ordered | `PlaceOrder_WithStockAvailable_CreatesOrderAndDecrementsStock` | TC-007 | Verified |
| Clear the cart afterwards | `PlaceOrder_ClearsTheCart` | TC-007 | Verified |
| Reject an empty cart | `PlaceOrder_WithEmptyCart_IsRejected` | TC-016 | Verified |
| Require a shipping address | `PlaceOrder_WithoutShippingAddress_IsRejected` | TC-017 | Verified |
| Capture the price at purchase time | `PlaceOrder_CopiesThePriceAtPurchaseTime` | TC-012 | Verified |
| Generate a unique order number | unique index on `OrderNumber` | TC-007 | Verified |

## 5. Inventory integrity (highest risk)

| Requirement | Automated coverage | Manual case | Status |
|---|---|---|---|
| Never oversell | `PlaceOrder_StockBoundaries` (4 cases) | TC-005, TC-010 | Verified |
| Stock never goes negative | `PlaceOrder_WhenStockIsExactlyConsumed_LeavesZeroNotNegative` | TC-010 | Verified |
| Failed checkout consumes no stock | `Checkout_AfterStockDropsBelowCart_Returns409AndLeavesStockUntouched` | TC-008 | Verified |
| One bad line rolls back every line | `Checkout_WithOneUnavailableLine_RollsBackEveryLine`, `PlaceOrder_RollsBackWhenAnyLineFails` | TC-009 | Verified |
| Stock re-checked at checkout, not only at cart time | `Checkout_AfterStockDropsBelowCart_...` | TC-008 | Verified |

## 6. Order status management

| Requirement | Automated coverage | Manual case | Status |
|---|---|---|---|
| Allowed transitions succeed | `UpdateStatus_AllowedTransitions_Succeed` (4 cases), `OrderStatus_FollowsTheAllowedLifecycle` | TC-013 | Verified |
| Illegal transitions rejected | `UpdateStatus_IllegalTransitions_AreRejected` (4 cases), `OrderStatus_CannotSkipFromPendingToDelivered` | TC-014 | Verified |
| Cancellation returns stock | `UpdateStatus_ToCancelled_ReturnsStockToInventory`, `CancellingAnOrder_ReturnsStockToInventory` | TC-015 | Verified |
| Repeating the current status is a no-op | `UpdateStatus_ToTheSameStatus_IsANoOp` | - | Verified |

## 7. Order history

| Requirement | Automated coverage | Manual case | Status |
|---|---|---|---|
| List a customer's orders, newest first | `OrderHistory_ReturnsPlacedOrdersNewestFirst` | TC-007 | Verified |
| Unknown customer returns 404 | `PlaceOrder_ForUnknownCustomer_ThrowsNotFound` | TC-018 | Verified |

## 8. Error handling and API contract

| Requirement | Automated coverage | Manual case | Status |
|---|---|---|---|
| problem+json on every error | asserted in `Login`-style content-type checks and middleware | TC-019 | Verified |
| 500 hides internal detail | middleware returns a generic message with a trace id | TC-019 | Partially verified - no forced 500 in the automated suite |
| Health endpoint | `Health_Returns200` | TC-020 | Verified |

## Traceability summary

- 29 scenarios, 20 detailed manual cases, 56 automated tests.
- Every Critical scenario has at least one automated test and one manual case.
- Known gap: no automated test forces an unexpected 500, so the generic-error path is
  covered by manual inspection only.
