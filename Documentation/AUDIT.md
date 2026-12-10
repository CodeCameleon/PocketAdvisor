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
