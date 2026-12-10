# PocketAdvisor — Security & Architecture Audit

**Date:** 2026-09-21

This document records the findings from the initial security and architecture review conducted
before the hardening sprint. Issues are grouped by severity and area.

---

## Medium

### `Categories` unique index allows duplicate global category names

**File:** EF Core migration / `PocketAdvisorDbContext`

The unique index on `(Name, UserId)` uses standard `NULL` semantics: two rows with
`UserId IS NULL` (global categories) are considered distinct, so duplicate global category
names are possible at the database level.

**Recommendation:** Add `NULLS NOT DISTINCT` to the index definition (PostgreSQL 15+):

```sql
CREATE UNIQUE INDEX ix_categories_name_userid
ON "Categories" ("Name", "UserId") NULLS NOT DISTINCT;
```

---

### Cross-currency transfers not validated

**File:** Transaction creation logic

The transfer flow allows a transaction to move funds between accounts with different
currencies without any validation or conversion. This silently produces incorrect balances.

**Recommendation:** Either reject cross-currency transfers with a `400 Bad Request`, or
implement a conversion step using a stored or fetched exchange rate.

---

### No "resend verification email" endpoint

A user who loses the verification email or whose token expires has no way to request a
new one. The registration flow is a dead end in that scenario.

**Recommendation:** Add `POST /api/users/resend-verification` that accepts the email
address and issues a new token, with rate limiting to prevent abuse.

---

## Low

### Zero automated tests

No `.spec.ts` files exist in the Angular project and no xUnit/NUnit test project exists
in the Backend solution. There is no CI configuration (`.github/workflows/`).

**Recommendation:** Add at minimum integration tests for the authentication and account
endpoints (WebApplicationFactory), and component tests for the session service. Set up
a GitHub Actions workflow that runs tests on every pull request.
