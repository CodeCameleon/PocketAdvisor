# PocketAdvisor — Security & Architecture Audit

**Date:** 2026-09-21

This document records the findings from the initial security and architecture review conducted
before the hardening sprint. Issues are grouped by severity and area.

---

## Medium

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

