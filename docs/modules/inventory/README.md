# Inventory and Stock Management Module

| Field | Value |
|---|---|
| Purpose | Evidence-led design for pharmacy stock, quantities, expiry, movements, shortages, and reconciliation |
| Status | MODERN POSTING PATH IMPLEMENTED — LEGACY CUTOVER GATED |
| Owner | Inventory |
| Evidence date | 2026-11-18 |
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

The design is internally coherent enough for owner review. The delivered foundation provides permission-protected product search, approved ProductsCatalog packaging snapshots, store/identity/baseline/count evidence, and stock-detail status. It deliberately returns `NOT_ESTABLISHED` with nullable quantity when no approved opening balance/store scope exists. It does not replay legacy movement rows or fabricate zero.

The modern approved-packaging path now supports opening activation, receipt/sale/adjustment/count/transfer/return/reversal posting with PostgreSQL locking, exact rational quantities, idempotency, audit, and no-negative-stock enforcement. Legacy snapshots, unresolved batch/store semantics, and production cutover remain blocked pending their mapping and owner gates.

The reusable evidence script is [`scripts/profile-legacy-inventory.sql`](../../../scripts/profile-legacy-inventory.sql). It emits aggregate-only quantity transitions, expiry shape, reference coverage, and workflow populations; it does not decode legacy operation codes or authorize migration behavior.

## Sales/POS evidence correction — 2026-11-18

The Sales/POS profile found 39,747 exact sale detail rows, all matching `Product_Amount` through the candidate `(store_id, product_id, counter_id)` key. This is snapshot coverage only; it is not evidence that a sale deducted stock. The 89 fractional sale quantities, opaque `sale_unit` buckets, 18 `counter_id` values, and 2,479 null sale expiries keep unit conversion, batch identity, FEFO, and stock-posting decisions open.
