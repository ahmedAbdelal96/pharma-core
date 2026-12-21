# Inventory and Stock Management Module

## R5 shortages

The central `/inventory/shortages` workflow supports optional product/store minimums, exact sellable-unit quantities, manual requests from POS, reasoned resolution, and a draft-purchase link. Missing or unresolved opening stock is not treated as zero. Automatic suggestions are not purchase requirements until the operator explicitly accepts one. Purchase links convert a draft line only with the product's approved packaging snapshot and never post a receipt or finance effect. The expiry page filters expired, near, and unresolved evidence by the configured pharmacy calendar.

| Field | Value |
|---|---|
| Purpose | Evidence-led design for pharmacy stock, quantities, expiry, movements, shortages, and reconciliation |
| Status | MODERN POSTING PATH AND LOCAL LEGACY OPENING SNAPSHOT IMPORT IMPLEMENTED |
| Owner | Inventory |
| Evidence date | 2026-12-15 |
| Source authority | [legacy inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [legacy data quality](../../database/legacy-data-quality.md), [migration strategy](../../database/migration-and-reconciliation-strategy.md) |
| Related boundaries | [Products](../products-catalog/README.md), [Purchases](../suppliers-purchases/README.md), [Sales/POS](../sales-pos/README.md), [LegacyImport](../legacy-import/README.md) |

## Boundary

Inventory owns store/location stock identity, approved product/unit stock positions, stock movements, derived balances, adjustments, counts, transfers, shortages, expiry visibility, and inventory reconciliation. It is the only future module allowed to write stock quantities.

Products owns product identity and approved packaging definitions. Purchases and Sales own their documents and immutable line snapshots; they request inventory effects through typed in-process contracts. Reports reads inventory facts and never maintains a second balance.

## Deep-study package

- [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md) — exact source tables, available safe aggregates, schema facts, candidate joins, and profiling limitations.
- [`02_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md`](02_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) — pharmacy stock tasks, actors, effects, failure/retry behavior, and open decisions.
- [`03_DOMAIN_MODEL_SOURCE_OF_TRUTH_AND_INVARIANTS.md`](03_DOMAIN_MODEL_SOURCE_OF_TRUTH_AND_INVARIANTS.md) — proposed stock model, one source of truth, ownership, and safety invariants.
- [`04_UNITS_BATCHES_AND_EXPIRY.md`](04_UNITS_BATCHES_AND_EXPIRY.md) — packaging, quantity, batch, expiry, and unresolved conversion alternatives.
- [`05_UX_ARCHITECTURE.md`](05_UX_ARCHITECTURE.md) — desktop-first RTL information architecture and safe stock interactions without screens.
- [`06_BACKEND_DATABASE_AND_CROSS_MODULE_CONTRACTS.md`](06_BACKEND_DATABASE_AND_CROSS_MODULE_CONTRACTS.md) — implemented PostgreSQL/backend foundation and Products/Purchases/Sales contracts.
- [`07_MIGRATION_AND_RECONCILIATION.md`](07_MIGRATION_AND_RECONCILIATION.md) — snapshot versus history migration, deterministic reruns, discrepancies, and cutover gates.
- [`08_RISKS_DECISIONS_AND_ACCEPTANCE.md`](08_RISKS_DECISIONS_AND_ACCEPTANCE.md) — independent review, owner decisions, readiness, and posting gates.
- [`09_BACKEND_API_AND_FRONTEND_HANDOFF.md`](09_BACKEND_API_AND_FRONTEND_HANDOFF.md) — authoritative current backend routes, DTO numeric contract, permissions, and UX states.

## Readiness statement

Inventory provides permission-protected product search, approved ProductsCatalog packaging snapshots, store/identity/baseline/count evidence, and stock-detail status. Verified local Product_Amount balances are imported as opening snapshots through Inventory-owned services. Rows lacking reliable product, store, unit, quantity, or expiry evidence remain auditable exceptions; historical movement rows are not replayed and quantities are never fabricated.

The modern approved-packaging path supports opening activation, receipt/sale/adjustment/count/transfer/return/reversal posting with PostgreSQL locking, exact rational quantities, idempotency, audit, and no-negative-stock enforcement. Local legacy import maps source stores and products by stable IDs, groups stock by product/store/unit/expiry, preserves counter-level evidence, and protects balances with posted modern movements during refresh.

The reusable evidence script is [`scripts/profile-legacy-inventory.sql`](../../../scripts/profile-legacy-inventory.sql). It emits aggregate-only quantity transitions, expiry shape, reference coverage, and workflow populations; it does not decode legacy operation codes or authorize migration behavior.

## Sales/POS evidence correction — 2026-11-18

The Sales/POS profile found 39,747 exact sale detail rows, all matching `Product_Amount` through the candidate `(store_id, product_id, counter_id)` key. This is snapshot coverage only; it does not prove historical sale deduction semantics. Unit1 is retained as the stock unit with no conversion; batch identity remains unknown, while source expiry is honored. FEFO and reconstructed history remain out of scope.

## Local legacy inventory status — 2026-12-15

The selected source backup contains 9,692 `Product_Amount` rows. The local migration imported 9,691 rows into 9,691 product/store/unit/expiry stock positions and activated 9,691 opening baselines. Source and target quantities both total 7,693.044, with exact reconciliation across 3,778 product/store/unit groups. Store 1 is active and primary; store 2 is preserved as inactive. One source row remains discrepant because an expiry-controlled product has no source expiry date. The `ExpiryOnly` state preserves dated stock without inventing a batch number. A disposable end-to-end acceptance test sold one imported fixture item through POS, confirmed its posted sale movement, then repeated the import and confirmed that the movement protected the remaining balance.
