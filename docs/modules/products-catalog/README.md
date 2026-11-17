# Products and Catalog Module

| Field | Value |
|---|---|
| Purpose | Evidence-led discovery and future ownership boundary for pharmacy الأصناف and catalog identity |
| Status | READY FOR OWNER REVIEW — NOT IMPLEMENTED |
| Owner | ProductsCatalog |
| Evidence date | 2026-11-17 |
| Source authority | [legacy inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [legacy data quality](../../database/legacy-data-quality.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md) |
| Related boundaries | [Inventory](../inventory/README.md), [Purchases](../suppliers-purchases/README.md), [Sales/POS](../sales-pos/README.md), [LegacyImport](../legacy-import/README.md) |

## Boundary

ProductsCatalog owns canonical product identity and catalog attributes: names, source identifiers, searchable codes, barcode candidates, product-specific unit definitions, classification references, company/manufacturer references when verified, supplier associations, and catalog-level commercial inputs.

It does not own stock balances, batches, expiry decisions, purchase/sale posting, payment, supplier balances, or historical transaction totals. Inventory owns stock and movement truth; Purchases and Sales own immutable transaction-line snapshots.

## Evidence study

[`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md) records the exact source tables, columns, row counts, null/duplicate indicators, candidate joins, and the separation between observed schema and operational meaning.

## Product design and contracts

- [`02_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md`](02_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) defines the future catalog workflows and acceptance behavior.
- [`03_DOMAIN_MODEL_AND_DATA_OWNERSHIP.md`](03_DOMAIN_MODEL_AND_DATA_OWNERSHIP.md) defines the proposed canonical identity, packaging boundary, ownership, and cross-module read contracts.
- [`05_BACKEND_DATABASE_CONTRACTS.md`](05_BACKEND_DATABASE_CONTRACTS.md) defines a justified target design without creating tables, migrations, APIs, or code in this assignment.

## UX and migration

- [`04_UX_ARCHITECTURE.md`](04_UX_ARCHITECTURE.md) defines desktop-first RTL pharmacy UX, search/barcode behavior, states, terminology, and keyboard accessibility without building screens.
- [`06_MIGRATION_AND_RECONCILIATION.md`](06_MIGRATION_AND_RECONCILIATION.md) defines deterministic mapping, collision/reject handling, historical line coverage, idempotency, and reconciliation evidence.

## Risks, decisions, and readiness

[`07_RISKS_DECISIONS_AND_ACCEPTANCE.md`](07_RISKS_DECISIONS_AND_ACCEPTANCE.md) records blockers and review gates. Central decisions are in [`../../decisions/DECISION_REGISTER.md`](../../decisions/DECISION_REGISTER.md), including the product identity and unit-conversion decisions added by this study.

The module is ready for owner review of the design and open decisions. It is not ready for implementation until barcode scope, duplicate handling, unit/conversion semantics, product/company/supplier roles, lifecycle meaning, and dependent posting contracts are approved.
