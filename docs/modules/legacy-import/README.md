# Legacy Import Module Brief

**Status:** `BOUNDED PRODUCT CATALOG PROMOTION AVAILABLE — OPERATIONAL CUTOVER BLOCKED`
**Evidence date:** 2026-12-15
**Owner:** LegacyImport / Migration Operations
**Authority:** [legacy inventory](../../database/legacy-schema-inventory.md), [migration strategy](../../database/migration-and-reconciliation-strategy.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [coverage checker](../../../scripts/check-legacy-table-coverage.ps1)

## Purpose and scope

Own isolated discovery, staging, mapping, validation, rehearsal, reconciliation, and controlled cutover evidence. It is an operational migration capability, not a runtime dependency on the legacy database and not a general-purpose integration bus.

The permission-protected `/legacy-import` console can inspect `.bak` files from a configured local folder, refresh Products staging evidence, and promote a verified product snapshot in bulk into the catalog as Draft products. The promotion preserves source identity, identifier provenance, raw unit/price fields, source flags, and lookup labels as review candidates. It does not activate products, create sale prices or packaging conversions, write stock, replay transactions, connect to the legacy runtime, or authorize production cutover. Product sale requires separately approved packaging and effective prices for all sellable units.

The implementation accepts a file in the configured folder or a bounded browser upload, restores a selected backup set only to a fingerprinted, read-only LocalDB/local SQL Server analysis database, records source lineage and row fingerprints in PostgreSQL, and is idempotent for repeated snapshots. Backup-set position and source creation time are preserved; comparison follows source chronology, not import time. Product promotion uses the verified Products row and lookup evidence; inventory and other legacy tables remain outside the promotion path. Other tables remain governed by the discovery matrix and are not silently omitted from future migration scope.

### Product catalog promotion contract

- The verified local source snapshot contained 33,551 Products rows. Promotion is a bounded local/development workflow and reports inserted, changed, unchanged, review-required, identifier collision, unresolved lookup, package candidate, price candidate, and elapsed-time counts.
- Product source IDs and codes/barcodes are preserved with source-field provenance. Colliding identifiers are retained as ambiguous review evidence rather than silently discarded or resolved.
- Legacy names, flags, unit IDs/labels, and prices are candidates only. Promotion leaves products Draft, does not create approved packaging or operational prices, and never touches stock, invoices, or financial records.
- Repeating a source snapshot is idempotent. A changed source row updates only an unmodified Draft target; manually changed or activated targets are protected from overwrite and reported for review.
- Lookup candidates preserve source table and source ID. No lookup is joined to modern business records by label similarity.
- Original backups are preserved. Generated upload copies and isolated analysis databases follow configured retention periods.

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

## Local product migration rehearsal — 2026-12-15

The original backup was restored only to an isolated, read-only LocalDB analysis database. Its SHA-256 was verified before and after rehearsal as `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358`.

| Measure | Result |
|---|---:|
| Source Products rows staged | 33,551 |
| Catalog products created | 33,547 |
| Deferred for missing Arabic name | 4 |
| Source identity mappings | 33,551 (33,547 mapped, 4 deferred) |
| Identifier evidence rows | 86,736 |
| Identifier collision occurrences | 30,096, kept ambiguous for review |
| Manufacturer reference candidates | 784 |
| Classification reference candidates | 536 |
| Unit reference candidates | 40 |
| Approved packaging definitions / active sale prices | 0 / 0 |
| Stock, sales, purchase, and financial records replayed | 0 |
| Promotion duration | 69.7 seconds |
| Repeat promotion | 0 created, 0 updated, 33,547 unchanged |

All migrated catalog products remain Draft with unresolved unit evidence. Legacy unit and price values remain candidates, not operational approvals. Manufacturer, classification, and unit lookups are preserved as source-identity review candidates; they are not silently linked by matching labels. Products therefore remain unavailable for POS sale until packaging, effective prices, and any required references are approved. The source barcode field produced collision evidence and must not be treated as a verified unique POS barcode.

The backup hash did not change. No stock or financial history was imported. The local development database contains the migrated product catalog and migration evidence only, plus required system foundations. The isolated rehearsal and integration test databases are separate from `pharmacore_dev`.

**Readiness:** Product snapshot staging and Draft catalog promotion are implemented and repeatable for daily newer backups. The imported Draft products are visible through ProductsCatalog search, including by preserved source identifiers. POS sale and operational cutover remain blocked until unit conversions, prices, barcode collisions, and source reference candidates are reviewed and approved. Legacy inventory and transaction migration remain out of scope.
