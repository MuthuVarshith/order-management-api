# Test Execution Log - Template

**Build under test:** _e.g. main @ a1b2c3d_
**Environment:** _Local / CI_  **Provider:** _SQLite / SQL Server_
**Tester:** ______________  **Date:** ____________
**Cycle:** _Smoke / Functional / Regression / Sanity_

| TC ID | Title | Expected result | Actual result | Status | Defect ID | Notes |
|---|---|---|---|---|---|---|
| TC-001 | Create product | 201 Created | | Not run | | |
| TC-002 | Duplicate SKU | 409 Conflict | | Not run | | |
| TC-003 | Invalid price | 400 Bad Request | | Not run | | |
| TC-004 | Add to cart | 200 OK, stock unchanged | | Not run | | |
| TC-005 | Quantity above stock | 409 Conflict | | Not run | | |
| TC-006 | Cart merge recheck | 409 Conflict, cart unchanged | | Not run | | |
| TC-007 | Successful checkout | 201, stock 7, cart empty | | Not run | | |
| TC-008 | Rollback on stock drop | 409, stock untouched | | Not run | | |
| TC-009 | Multi-line rollback | 409, other line untouched | | Not run | | |
| TC-010 | Order all remaining stock | 201, stock 0 | | Not run | | |
| TC-011 | Quantity boundaries | per table | | Not run | | |
| TC-012 | Purchase-time price | original price retained | | Not run | | |
| TC-013 | Status lifecycle | 200 at each step | | Not run | | |
| TC-014 | Illegal transitions | 409, status unchanged | | Not run | | |
| TC-015 | Cancellation returns stock | stock restored | | Not run | | |
| TC-016 | Empty cart checkout | 400 Bad Request | | Not run | | |
| TC-017 | Missing shipping address | 400 Bad Request | | Not run | | |
| TC-018 | Unknown resources | 404 Not Found | | Not run | | |
| TC-019 | Error contract | problem+json, no stack trace | | Not run | | |
| TC-020 | Health endpoint | 200 OK | | Not run | | |

**Status values:** Pass / Fail / Blocked / Not run / Deferred

## Run summary

| Metric | Count |
|---|---|
| Total test cases | 20 |
| Passed | |
| Failed | |
| Blocked | |
| Not run | |
| Pass rate | |

**Defects raised this cycle:** ______
**Sign-off:** ______________  **Date:** __________
