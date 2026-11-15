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
