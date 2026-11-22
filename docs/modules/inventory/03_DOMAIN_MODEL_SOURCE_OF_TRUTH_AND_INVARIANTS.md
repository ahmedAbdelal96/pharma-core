# Inventory Domain Model, Source of Truth, and Invariants

| Field | Value |
|---|---|
| Status | MODERN OPERATIONAL POSTING IMPLEMENTED — LEGACY CUTOVER GATED |
| Owner | Inventory |
| Authority | [business invariants](../../architecture/BUSINESS_INVARIANTS_AND_DATA_OWNERSHIP.md), [legacy discovery](01_LEGACY_DISCOVERY.md) |
| Implementation status | Inventory entities, exact rational persistence, opening activation, immutable movements, balances, counts, transfers, returns, reversals, source preservation, audit, idempotency, and PostgreSQL concurrency controls are implemented for the modern approved path |

## Source-of-truth decision

The legacy evidence does not prove that `Product_amount_Change`, `Product_amount_update`, or `Product_amount_reg_update` is a complete movement ledger. It also does not prove that `Product_Amount` is a batch-level balance or that `counter_id` is a batch. Therefore, subtracting historical sales from purchases or replaying all old/new rows would risk double-counting and false balances.

**PharmaCore rule:** Inventory owns an immutable, signed stock-movement history for approved modern postings. A transactionally maintained exact balance projection is derived from one activated modern opening baseline plus movements. A migrated legacy current quantity is imported only through an explicitly marked opening snapshot/baseline path after coverage and lineage are proven. The original legacy rows and mapping evidence remain preserved separately for reconciliation.

This provides one runtime stock truth without pretending that unavailable legacy history is complete.

## Candidate concepts

| Concept | Responsibility | Source evidence | Status |
|---|---|---|---|
| StoreLocation | Store identity and operational scope | `Stores` 2 rows; stock/store joins | Proposed; branch semantics open |
| StockIdentity | Product + store + approved unit/expiry/batch grouping | `Product_Amount` composite shape and transaction unit/expiry fields | Proposed; batch/counter grouping open |
| StockMovement | Immutable signed quantity delta with source/document/actor/reason | New target requirement; legacy change tables are partial candidates | Proposed future authority |
| StockBalance | Current/as-of projection of movements and approved baseline | `Product_Amount` is legacy snapshot candidate, not target authority | Proposed derived projection |
| LegacyStockSnapshot | Raw/source quantity position with source timestamp and uncertainty | `Product_Amount` 9,692 | Required migration evidence concept |
| StockAdjustment | Approved discrepancy correction represented as movement | `Product_amount_*`, `Shortcoming`, count workflows | Proposed; reason/approval open |
| StockCount / CountLine | Physical count session and measured quantity | `Start_stock_*` is not a count source; no live count evidence | Proposed workflow concept |
| StockTransfer | Paired/intermediate movement between stores | `Store_convert_*` zero rows | Proposed deferred workflow |
| OpeningStockBaseline | Cutover opening quantity with effective time and lineage | `Start_stock_*` zero rows plus snapshot migration | Required cutover concept |
| ShortageRecord | Inventory shortage intent/review state | `Shortcoming` 6,433 | Proposed; source namespace open |

The model does not create a universal transaction engine, a second product catalog, or a separate financial ledger.

## Identity and keys

- New target identities use application keys; source references retain `(source_system, source_table, source_id)`.
- The modern operational identity key `(product, store, approved unit, expiry/batch dimensions)` is separate from legacy source-row identity. Two legacy rows may share every current operational dimension and still be distinct source evidence; they must not collide or be merged because their source tuple differs.
- `LegacyStockSnapshot` uniqueness is `(source_system, source_table, source_record_id, mapping_version)`, so a mapping retry/version is preserved as a new observation of the same source row while an exact duplicate retry is rejected. `counter_id` remains an opaque source attribute, not a batch identity.
- A stock identity must include the target product identity, store, and approved quantity unit. Batch/expiry dimensions are included only when the owner-approved policy says they are part of availability.
- `counter_id` remains a legacy attribute until its meaning is proven. It is not a batch ID by naming or reuse across tables.
- A movement has a stable idempotency key derived from its originating module/document/line and posting version. A migration baseline has a source snapshot key and run ID.
- Source snapshots, movement records, and balance projections are distinct records/concepts; one must not be counted as another.

## Quantity and balance invariants

Every quantity remains distinguishable across these layers: (1) the raw legacy quantity exactly as sourced, such as `0.333`; (2) the source unit and source tuple; (3) the approved product-specific packaging snapshot/version, when one exists; (4) the exact mathematical rational implied by that snapshot; (5) the authoritative target quantity stored under an approved operational scale; (6) any display/reference-unit decomposition; and (7) the reconciliation difference. A display conversion is never permission to rewrite raw source or silently round authoritative quantity.

1. Every posted delta has an explicit unit and approved conversion status.
2. The authoritative quantity uses PostgreSQL `decimal` with explicit scale/rounding approved by pharmacy and architecture owners; legacy `float` is never copied as authoritative numeric truth.
3. A balance is derived from posted movements plus one approved opening baseline, never from both a baseline and replayed duplicate history.
4. Unresolved unit, product, store, expiry, or batch identity cannot post a stock effect; it is rejected/deferred with evidence.
5. Negative availability is either prohibited or explicitly approved per workflow; the decision is not inferred from `product_minus` or a single flag.
6. Posted movements are immutable. Corrections are reversal/adjustment movements with actor, reason, and reference.
7. A retry with the same idempotency key cannot create a second delta.
8. Concurrent posting serializes or rejects with a conflict; last-write-wins quantity overwrites are forbidden.
9. Every balance shown to a user has store, product, unit, as-of/freshness, and unresolved-data context.
10. Reports read inventory-owned balances/movements and cannot write or recalculate stock authority.

## Lifecycle and audit

Stock movement states should be approved before implementation: intent, validated, posted, rejected, conflict, reversed. Audit captures source document/line, source ID, actor, time, reason, before/after projection, quantity/unit, store/product identity, and correlation/reconciliation reference. Legacy rows with unknown actor or date are preserved with explicit unknown state, not assigned to a default user.

## Historical reconstruction position

The available evidence cannot prove a complete historical stock ledger. The safe migration position is:

- import current `Product_Amount` positions as legacy snapshots after required aggregate validation;
- preserve all change/update and transaction source rows as historical evidence and map them to their owning modules;
- do not replay old/new rows into the new movement ledger without operation semantics, ordering, coverage, and duplicate analysis;
- create an approved opening baseline only once per stock identity/cutover run;
- reconcile target baseline to the source snapshot, and report any later historical reconstruction separately.

## Cross-module ownership

Products supplies identity and approved unit definitions. Purchases and Sales supply movement intents and immutable line snapshots. CashFinancial may consume approved valuation outputs but never owns quantity. Reports consumes inventory contracts. LegacyImport stages and reconciles but does not write balances outside an approved Inventory import contract.
