# Identity Foundation Migration Decision Log

**Evidence date:** 2026-11-18
**Status:** Mandatory gate for Identity/Employees and future actor-attribution work

This log is the database-governance companion to the Identity implementation. It records what was verified from the existing legacy evidence package and what the target schema intentionally does not assume.

| Area | Classification | Decision | Evidence / reconciliation |
|---|---|---|---|
| Legacy user names | VERIFIED | Preserve `user_login`-derived username candidates in `user_accounts`; enforce normalized uniqueness. | Duplicate candidates become explicit rejects; no silent merge. |
| Employee source identity | VERIFIED | Preserve the legacy employee identifier and keep employee identity separate from access credentials. | `employees.legacy_employee_id` is unique when present; integration test proves duplicate rejection. |
| Employee/account relationship | VERIFIED boundary, target link INFERRED until row-level migration | Employee owns nullable `user_account_id`; either side may exist without the other. | Explicit link/unlink service; no job-based auto-role assignment. |
| Jobs | VERIFIED as organizational labels | Do not map job titles to roles automatically. | Role assignment is explicit and auditable. |
| `EMP_CONTROL` | VERIFIED as opaque legacy fields; semantics UNKNOWN per flag | Preserve as evidence/staging data; grant zero permissions. | Field-level mappings require future owner evidence. |
| Legacy password values | UNKNOWN/untrusted | Never migrate or verify them; provision through a new PasswordHasher credential and forced change. | No legacy hash is used by runtime or tests. |
| Legacy login/session history | UNKNOWN as a safe active-session format | Preserve counts/history only as migration evidence; create new opaque session hashes. | Cookie replay and logout revocation are integration-tested. |
| Historical transaction actors | INFERRED only where source joins are verified | Preserve source actor identifiers and unresolved mappings as reconciliation evidence. | No invented actor relationship or fallback account. |

## Target-schema correction evidence

The prior foundation's `user_accounts.is_active` was converted to canonical `status` in a forward-only migration after backfill. `legacy_identity_staging.legacy_employee_id` is caller-supplied rather than PostgreSQL-generated to preserve deterministic source identity. Roles and permissions receive explicit Arabic/English labels, module, sensitivity, and catalog IDs before not-null constraints are enforced; no unexplained production records are seeded.

## Verification boundary

Verification uses an isolated UTF-8 PostgreSQL 17 database and synthetic records only. It proves migration application, relationship integrity, bootstrap-once behavior, forced password change, direct grant/deny precedence, session revocation/replay rejection, and audit redaction. It does not claim that any future legacy row has been promoted; production migration still requires a dated isolated restore, row-level mapping version, rejects, and reconciliation sign-off.
