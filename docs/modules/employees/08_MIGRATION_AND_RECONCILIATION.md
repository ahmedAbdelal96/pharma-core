# 08 — Employees Migration and Reconciliation

**Status:** REVIEWED DESIGN — APPLICATION PRESERVATION PATH IMPLEMENTED; IMPORT OWNER-GATED

## Preservation plan

Stage the source tuple `(source_system, source_table, legacy_employee_id)` and preserve raw IDs, codes, names, job IDs, raw `active`, raw `deleted`, source timestamps, and the raw `EMP_CONTROL` object. Store the 196 non-key control fields without granting permissions. Do not export or transform `Employee.pass`. Create target employees deterministically and link accounts only after assisted owner review.

`user_login` is historical session evidence, not a credential or current session source. Historical Sales, Purchase, and Gedo actor references are retained as source IDs; a target account is attached only when the reviewed mapping exists. Unknown/non-numeric/unmatched actors remain explicit reconciliation exceptions and are never assigned to an administrator.

## Gates

The application migration preserves the existing PostgreSQL scaffold without dropping source evidence: the forward migration renames `employees.is_active` to `employees.legacy_is_active`, adds a separate controlled lifecycle status, and adds an optional job reference. The follow-up `EmployeeStatusSourceEvidence` migration adds `employment_status_source`. Rows that existed before the modern Employees write path are marked `Unknown`; newly created modern rows are marked `Modern`. The old `employment_status` value is not treated as proof of legacy lifecycle meaning, and the raw legacy flag remains unchanged. This is not a legacy import and does not populate the five profiled employees or eight jobs.

- 5 Employee rows, 8 Jobs rows, 5 EMP_CONTROL rows, 2,065 login rows, and 10 daily-time rows reconcile exactly.
- Employee→Jobs, EMP_CONTROL→Employee, login→Employee, and the three observed transaction actor joins reconcile at 100% for the profiled restore.
- Re-runs are idempotent by source tuple and produce no duplicate target identity.
- Every rejected/defaulted/unknown field has a reason; no unexplained lifecycle default is accepted.
- `employment_status_source=Unknown` is the explicit evidence marker for rows present before the modern write path; no legacy `active`/`deleted` flag is converted without owner-approved semantics.
- Counts, hashes/checksums where safe, exception rows, and mapping decisions are recorded without committing real records or credentials.
