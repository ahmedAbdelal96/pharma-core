# Legacy Import Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-17
**Owner:** LegacyImport / Migration Operations
**Authority:** [legacy inventory](../../database/legacy-schema-inventory.md), [migration strategy](../../database/migration-and-reconciliation-strategy.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [coverage checker](../../../scripts/check-legacy-table-coverage.ps1)

## Purpose and scope

Own isolated discovery, staging, mapping, validation, rehearsal, reconciliation, and controlled cutover evidence. It is an operational migration capability, not a runtime dependency on the legacy database and not a general-purpose integration bus.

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

**Readiness:** NOT READY — this module remains a governed design and runbook boundary.
