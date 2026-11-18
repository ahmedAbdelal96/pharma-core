# 08 — Employees Migration and Reconciliation

**Status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED

## Preservation plan

Stage the source tuple `(source_system, source_table, legacy_employee_id)` and preserve raw IDs, codes, names, job IDs, raw `active`, raw `deleted`, source timestamps, and the raw `EMP_CONTROL` object. Store the 196 non-key control fields without granting permissions. Do not export or transform `Employee.pass`. Create target employees deterministically and link accounts only after assisted owner review.

`user_login` is historical session evidence, not a credential or current session source. Historical Sales, Purchase, and Gedo actor references are retained as source IDs; a target account is attached only when the reviewed mapping exists. Unknown/non-numeric/unmatched actors remain explicit reconciliation exceptions and are never assigned to an administrator.

## Gates

- 5 Employee rows, 8 Jobs rows, 5 EMP_CONTROL rows, 2,065 login rows, and 10 daily-time rows reconcile exactly.
- Employee→Jobs, EMP_CONTROL→Employee, login→Employee, and the three observed transaction actor joins reconcile at 100% for the profiled restore.
- Re-runs are idempotent by source tuple and produce no duplicate target identity.
- Every rejected/defaulted/unknown field has a reason; no unexplained lifecycle default is accepted.
- Counts, hashes/checksums where safe, exception rows, and mapping decisions are recorded without committing real records or credentials.
