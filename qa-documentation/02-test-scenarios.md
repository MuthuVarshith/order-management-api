# Test Scenarios

High-level scenarios derived from the requirements. Each maps to one or more detailed
test cases in `03-test-cases.md`.

| ID | Module | Scenario | Priority |
|---|---|---|---|
| SC-01 | Products | Create a product with valid details | High |
| SC-02 | Products | Reject a duplicate SKU | High |
| SC-03 | Products | Reject a zero or negative price | Medium |
| SC-04 | Products | Update stock, including to zero | High |
| SC-05 | Products | Retrieve a product that does not exist | Medium |
| SC-06 | Customers | Register a customer with valid details | High |
| SC-07 | Customers | Reject a duplicate email address | High |
| SC-08 | Customers | Reject a malformed email address | Medium |
| SC-09 | Cart | Add an in-stock product to the cart | High |
| SC-10 | Cart | Reject a quantity greater than available stock | Critical |
| SC-11 | Cart | Merge quantities when the same product is added twice | Critical |
| SC-12 | Cart | Reject an inactive product | Medium |
| SC-13 | Cart | Remove an item from the cart | Medium |
| SC-14 | Cart | Reject quantity 0, negative, or above the 1000 cap | Medium |
| SC-15 | Checkout | Place an order from a valid cart | Critical |
| SC-16 | Checkout | Decrement stock by exactly the quantity ordered | Critical |
| SC-17 | Checkout | Empty the cart after a successful order | High |
| SC-18 | Checkout | Reject checkout with an empty cart | High |
| SC-19 | Checkout | Reject checkout with no shipping address | High |
| SC-20 | Checkout | Roll back the whole order when one line is short of stock | Critical |
| SC-21 | Checkout | Preserve the purchase-time price on the order line | High |
| SC-22 | Checkout | Allow an order that consumes exactly all remaining stock | High |
| SC-23 | Orders | Move Pending to Paid to Shipped to Delivered | High |
| SC-24 | Orders | Reject a skipped status such as Pending to Delivered | High |
| SC-25 | Orders | Reject cancellation of a shipped order | High |
| SC-26 | Orders | Return stock to inventory when an order is cancelled | Critical |
| SC-27 | Orders | List a customer's order history, newest first | Medium |
| SC-28 | API | Return problem+json with a trace id on every error | Medium |
| SC-29 | API | Health endpoint responds for monitoring | Low |
