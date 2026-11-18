# Legacy Import Module Brief

**Status:** `READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`
**Evidence date:** 2026-11-18
**Owner:** LegacyImport / Migration Operations
**Authority:** [legacy inventory](../../database/legacy-schema-inventory.md), [migration strategy](../../database/migration-and-reconciliation-strategy.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [coverage checker](../../../scripts/check-legacy-table-coverage.ps1)

## Purpose and scope

Own isolated discovery, staging, mapping, validation, rehearsal, reconciliation, and controlled cutover evidence. It is an operational migration capability, not a runtime dependency on the legacy database and not a general-purpose integration bus.

This package is discovery and architecture only. It does not authorize import executables, EF entities, migrations, APIs, frontend pages, production cutover, or connection of runtime code to SQL Server.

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

**Readiness:** `READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`. The design is coherent enough for owner review, but no rehearsal or production import has been executed and unresolved domain decisions remain blocking.
