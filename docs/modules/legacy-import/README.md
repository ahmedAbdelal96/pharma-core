# Legacy Import Module Brief

**Status:** `BOUNDED STAGING SLICE IMPLEMENTED — CUTOVER BLOCKED`
**Evidence date:** 2026-11-18
**Owner:** LegacyImport / Migration Operations
**Authority:** [legacy inventory](../../database/legacy-schema-inventory.md), [migration strategy](../../database/migration-and-reconciliation-strategy.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [coverage checker](../../../scripts/check-legacy-table-coverage.ps1)

## Purpose and scope

Own isolated discovery, staging, mapping, validation, rehearsal, reconciliation, and controlled cutover evidence. It is an operational migration capability, not a runtime dependency on the legacy database and not a general-purpose integration bus.

The first bounded vertical slice is now implemented: a permission-protected `/legacy-import` console can inspect `.bak` files from a configured local folder and refresh only ProductsCatalog/Inventory staging evidence. It does not authorize operational product/stock/finance mutations, legacy runtime connectivity, or production cutover.

The implementation accepts either a file already present in the configured folder or a bounded browser upload, restores a selected backup set only to a fingerprinted, read-only LocalDB/local SQL Server analysis database, records immutable source lineage and row fingerprints in PostgreSQL, and is idempotent for the same lineage/fingerprint. Backup-set position and source creation time are preserved; the comparison baseline follows source chronology, not import time. The source reader is intentionally limited to the verified `Products` and `Product_Amount` evidence contract. Other legacy tables remain governed by the discovery matrix and are not silently omitted from future migration scope.

## Package index

| Document | Coverage |
|---|---|
| [01 Source inventory and disposition](./01_SOURCE_INVENTORY_AND_DISPOSITION.md) | All 113 tables, dispositions, sensitivity, ownership, and blockers |
| [02 Dependency and import ordering](./02_DEPENDENCY_AND_IMPORT_ORDERING.md) | Safe dependency graph and phase gates |
| [03 Source keys, mapping, and staging](./03_SOURCE_KEYS_MAPPING_AND_STAGING.md) | Source identity, target mapping, idempotency, and staging evidence |
| [04 Domain migration contracts](./04_DOMAIN_MIGRATION_CONTRACTS.md) | Domain-owned validation and promotion boundaries |
| [05 Data quality, exceptions, and reconciliation](./05_DATA_QUALITY_EXCEPTIONS_AND_RECONCILIATION.md) | Rejects, thresholds, and reconciliation evidence |
| [06 Security, privacy, and historical attribution](./06_SECURITY_PRIVACY_AND_HISTORICAL_ATTRIBUTION.md) | Credential, PII, financial, and actor protections |
| [07 Run lifecycle and operator UX](./07_RUN_LIFECYCLE_AND_OPERATOR_UX.md) | Run states, permissions, Arabic RTL operator workflow |
| [08 Backend, PostgreSQL, and contracts](./08_BACKEND_POSTGRESQL_AND_CONTRACTS.md) | Candidate persistence and modular-monolith boundaries |
| [09 Rehearsal, cutover, rollback, and recovery](./09_REHEARSAL_CUTOVER_ROLLBACK_AND_RECOVERY.md) | Disposable rehearsal and pharmacy-safe cutover runbook |
| [10 Risks, decisions, and readiness](./10_RISKS_DECISIONS_AND_READINESS.md) | Independent review, open decisions, and gate |

## Legacy evidence

The inventory contains exactly 113 user tables, with zero declared foreign keys. Candidate joins, row counts, data quality, and uncertain semantics are documented separately. Every table has exactly one row in the coverage matrix.

## Actors and workflows

Migration operators take a dated read-only restore, profile it, approve mappings, load staging, transform deterministically, reconcile, review rejects, and approve cutover. Rehearsals are repeatable and produce evidence artifacts without real records in source control.

## Ownership and consumers

LegacyImport owns mapping manifests, staging/reject evidence, run IDs, reconciliation reports, and cutover gates. Domain modules approve business meaning; no importer invents domain relationships or bypasses target invariants.

## Migration and reconciliation

Use source IDs and natural keys for deterministic/idempotent transforms. Preserve raw values for audit, quarantine unknowns, never reuse unverified password hashes, and stop on threshold breaches. Reconcile counts, key coverage, totals, relationships, balances, history, and security-sensitive records.

## Risks and open decisions

Approve source access protocol, sanitized restore format, retention, credential transition, cutover/rollback, branch/store sequencing, and acceptance thresholds. No implementation is ready until each domain brief has approved mappings.

**Readiness:** The bounded staging slice is available for sanitized rehearsal. Domain mapping approval, complete-table coverage, reconciliation, cutover authorization, and any promotion into operational ProductsCatalog/Inventory remain blocking gates.
