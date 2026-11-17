# Employees Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-17
**Owner:** Employees
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [business ownership analysis](../../database/business-ownership-analysis.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own employee master data, job/position context, operational status, and references used by transaction workflows. Employment data is not a substitute for authentication or authorization.

## Legacy evidence

- `Employee` (5), `Jobs` (8), `EMP_CONTROL` (5), and `user_login` (2,065) are the primary identity-adjacent sources.
- Candidate joins show `Employee.job_id`→`Jobs` at 5/5 matched and `EMP_CONTROL`→`Employee` at 5/5 matched.
- Transaction headers reference employee IDs for insertion/cashier context; those relationships must be preserved.

## Actors and workflows

Authorized administrators create, update, deactivate, and review staff records. Sales/POS and Purchases capture the responsible employee. Reports group activity by employee without rewriting historical ownership.

## Ownership and consumers

Employees owns employee profile and employment lifecycle. Identity consumes it for account linkage. Sales, Purchases, Inventory, Cash/Financial, and Reports consume immutable actor references.

## Migration and reconciliation

Preserve `Employee` identifiers, job identifiers, raw names, dates, and source status values. Reconcile employee/job counts, duplicate candidates, transaction actor coverage, and orphan references before assigning new identifiers. Never silently map an unknown employee to an arbitrary administrator.

## Risks and open decisions

Clarify status/deactivation semantics, historical employee retention, privacy fields, job-vs-role distinction, and the meaning of `EMP_CONTROL` rows.

**Readiness:** NOT READY — lifecycle and privacy semantics require confirmation.
