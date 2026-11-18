# Legacy Migration and Reconciliation Strategy

No legacy import is executed in the database foundation phase. This document defines the mandatory compatibility and safe migration path; the absence of an import in this assignment is an explicit scope boundary, not permission to design disconnected tables.

## Stages

1. Restore a dated backup into a new isolated SQL Server instance/database. Never attach or modify the live pharmacy database.
2. Inventory schema and profile safe aggregates. Freeze the source backup identity and record the restore environment.
3. Approve a bounded source-to-target mapping for one module. Every relevant source column, identifier, relationship, historical record, and operational meaning must be mapped, deliberately preserved outside the target, or rejected/deferred with a reason.
4. Extract into a staging area outside the main PharmaCore database, preserving source system, source table, source key, import run id, and row status. Staging design requires separate approval.
5. Transform into PostgreSQL target tables using deterministic, idempotent rules. Never copy passwords, tokens, or unclassified sensitive records.
6. Reconcile counts, key uniqueness, parent-child coverage, quantities, document totals, returns, and financial balances appropriate to the approved module.
7. Review rejects and discrepancies with the owner. A successful command is not a successful migration until reconciliation thresholds are accepted.

## Required reconciliation checks

- Source and target row counts by approved entity and lifecycle status.
- Source identifier coverage and duplicate resolution results.
- Parent-child match counts and orphan/reject counts.
- Product/barcode/unit and batch/expiry reconciliation when those modules are approved.
- Purchase/sales document header-detail counts and total arithmetic when those modules are approved.
- Stock balance and movement reconciliation when inventory is approved.
- Financial/cash/customer balance reconciliation only with an approved accounting definition.

## Stop conditions

- Any connection points to a live or non-isolated database.
- Password, token, or real customer/employee values appearing in logs, fixtures, or documentation.
- Unresolved duplicates in a unique target key.
- Unclassified sentinel values or ambiguous date/amount semantics.
- Reconciliation differences above the approved threshold.

The current foundation contains no legacy import adapter, staging tables, or source rows by design. It does contain compatibility evidence and source-key fields where needed to prevent a disconnected identity model. A module cannot rely on its target tables until its legacy mapping and reconciliation record is approved.

## Identity foundation compatibility gate — mandatory

The current Identity foundation is a secure target boundary, not a claim that legacy identity has already been imported. Before any account, role, permission, employee, or historical-actor migration is executed, the migration run must reconcile the following evidence:

- `Employee.emp_id`, `Employee.username`, lifecycle fields, and employee profile data map to preserved employee source identifiers and an explicit optional account link. `Employee.pass` is excluded from extraction and is never used as a password hash.
- `user_login.lu_id`, `u_id`, `start_time`, `end_time`, and `compu_name` are historical session events. They map to read-only historical login staging and never create `user_accounts`, `user_credentials`, active sessions, roles, or permissions.
- `Jobs` remains HR/job context. `EMP_CONTROL` remains evidence-only JSON/staging until each field has verified business meaning and owner approval. Neither may silently grant a PharmaCore permission.
- New credentials are issued through the approved PasswordHasher enrollment/reset flow with forced change and immediate session revocation. No opaque legacy session or credential material is reused.
- Source keys, unresolved actor references, duplicate usernames, omitted fields, rejected rows, and defaulted values are included in the reconciliation report with `VERIFIED`, `INFERRED`, or `UNKNOWN` classification and an explicit preserve/reject/defer decision.

The identity final-hardening migration is `20261119003000_IdentityFinalHardening`. It makes unsupported store scope explicit (`scope_store_id IS NULL`) and protects `security_audit_log` with an append-only trigger. This security migration does not authorize a store assignment model, legacy import, or cutover; those remain approved product/migration decisions.

## Current LegacyImport discovery gate — 2026-11-18

The governed discovery package is [`../modules/legacy-import/README.md`](../modules/legacy-import/README.md). It completes the architecture contract for the 113-table inventory, dependency ordering, composite source identity, staging/idempotency, domain-owned promotion, rejects, reconciliation, operator lifecycle, rehearsal, cutover, rollback, and recovery. Its verdict is **READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED**. No API, EF entity, PostgreSQL migration, import executable, frontend production screen, or production import is authorized by the package.

The package's run manifest must bind every attempt to the exact isolated read-only source snapshot, mapping version, source watermark, target environment, and evidence digest. Historical sales, purchases, returns, and financial rows are not replayed as new operational effects without explicit receiving-domain approval. The existing [`LEGACY_TABLE_COVERAGE_MATRIX.md`](./LEGACY_TABLE_COVERAGE_MATRIX.md) remains the authoritative one-row-per-table disposition inventory and must pass its checker before implementation proceeds.
