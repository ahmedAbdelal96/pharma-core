# Identity and Access Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-17
**Owner:** Identity and access
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own authentication, authorization, role/permission administration, session policy, and audit-safe identity references. This brief does not approve a login UI, password migration, or anonymous bootstrap.

## Legacy evidence

- `user_login` (2,065 rows) is a legacy credential/employee linkage source; its password representation and account state require security review.
- `EMP_CONTROL` (5 rows), `Employee` (5 rows), and `Jobs` (8 rows) provide identity, employment, and job context.
- There are no declared legacy foreign keys. Candidate joins are documented and must remain evidence-backed.

## Actors and workflows

Employees sign in, receive permissions, and perform scoped operations. Authorized administrators manage role membership and access reviews. Every business transaction records a stable actor reference; deactivated users remain attributable in historical records.

## Ownership and consumers

Identity owns users, roles, permissions, assignments, authentication events, and authorization decisions. Employees, Sales/POS, Purchases, Inventory, Cash/Financial, Reports, and Audit consume stable identity references but do not own access rules.

## Migration and reconciliation

Preserve legacy account identifiers and source rows in staging. Do not reuse unverified password hashes or infer active status from absence of a row. Require an explicit credential reset or a separately verified password migration path. Reconcile account, employee, role, and permission counts plus rejected/ambiguous mappings.

## Risks and open decisions

Resolve password algorithm compatibility, account-state semantics, permission granularity, administrator bootstrap, and handling of orphaned `user_login` rows before implementation.

**Readiness:** NOT READY — security and legacy credential decisions are open.
