# Inventory Migration and Reconciliation

| Field | Value |
|---|---|
| Status | SAFE FOUNDATION IMPLEMENTED — CUTOVER BLOCKERS REMAIN |
| Authority | [migration strategy](../../database/migration-and-reconciliation-strategy.md), [Products migration](../products-catalog/06_MIGRATION_AND_RECONCILIATION.md), [legacy discovery](01_LEGACY_DISCOVERY.md) |
| Import status | No production import authorized or executed |
| Core rule | Do not double-count a legacy snapshot and replayed historical movements |

## Prerequisites

1. Dated isolated read-only SQL Server restore and the required aggregate profile.
2. Approved Products mapping: source product IDs, codes/barcode candidates, unit vocabulary, packaging conversion, and unresolved product rejects.
3. Approved Stores mapping: source `store_id`, location/branch scope, active semantics, and target store identity.
4. Approved quantity/unit policy: base unit, precision, rounding, fractional stock, negative stock, and batch/expiry grouping.
5. A cutover timestamp and late-transaction policy.
6. Isolated PostgreSQL rehearsal with migration run ID, mapping version, rejects, and rollback evidence.

## Safe migration strategy

### Phase 1: Stage and preserve

Load raw aggregate-validated source rows into isolated staging by `(source_system, source_table, source_id, mapping_version)`. Preserve raw quantity, unit, `counter_id`, expiry, supplier, price, actor, and timestamp values. Do not normalize away blanks, nulls, sentinel dates, or unknown operation types.

### Phase 2: Map identity

Resolve Products and Stores through approved public contracts. A missing or ambiguous product/store/unit remains rejected/deferred. Do not match by name alone, invent a Store, or map `Shortcoming` orphan keys to the nearest product/vendor.

### Phase 3: Classify legacy quantity sources

Classify each `Product_Amount` row as current-position snapshot evidence, invalid/rejected, or unresolved after profiling. Classify every change/update row as preserved history, candidate correction, candidate replication, or unresolved. No row is replayed into the target movement ledger solely because it has old/new amounts.

### Phase 4: Choose one opening path

For each target stock identity, choose exactly one:

- **Snapshot baseline:** import the approved current quantity as an auditable opening baseline at cutover, with source timestamp and uncertainty.
- **Verified movement reconstruction:** replay only a subset whose operation semantics, ordering, coverage, and duplicate behavior are proven, then reconcile to a source snapshot.
- **Preserved-only:** retain legacy evidence without loading an authoritative target quantity when mapping is unsafe.

The default safe path for this evidence is snapshot baseline plus preserved history, not purchase-minus-sale reconstruction.

### Phase 5: Reconcile and cut over

Reconcile per store/product/approved unit and, only when approved, expiry/batch grouping. Compare source snapshot quantity to target opening balance, list discrepancy reasons, approve thresholds, and record cutover/late-transaction handling. Do not start new posting until the target source of truth is declared active.

## Source mapping

### Preservation matrix for the current evidence set

| Source | Preserve in target evidence | Classification and decision |
|---|---|---|
| `Product_Amount` | `LegacyStockSnapshot` with source system/table/key, legacy store/product/counter, raw quantity/unit/expiry, mapping version, and reconciliation result; create an `OpeningStockBaseline` only after approval | Guarded SQL aggregate `VERIFIED`; current snapshot semantics and unit mapping `INFERRED` |
| `Product_amount_Change` | Immutable source history with operation/type, raw old/new values, source key, actor/time, and reconciliation status; never replay automatically | Shape/count `VERIFIED`; complete movement meaning `UNKNOWN` |
| `Product_amount_update` | Correction evidence with raw old/new values, unit-like fields, actor/time, and parent/source references | Shape/count `VERIFIED`; business meaning `UNKNOWN` |
| `Product_amount_reg_update` | Registration/update evidence including `paru_id`, parent references, raw unit/quantity values, and mapping status | Shape/count `VERIFIED`; parent/operation meaning `UNKNOWN` |
| `Start_stock_header/details` | Preserve source definitions and zero-row result; no invented opening rows | Zero-row structure `VERIFIED`; operational semantics `UNKNOWN` |
| `Store_convert_header/details` | Preserve source definitions and zero-row result; no invented transfer | Zero-row structure `VERIFIED`; transfer semantics `UNKNOWN` |
| `Shortcoming` | Preserve raw product/vendor keys, quantities, dates, actor/source, and unresolved classification; never guess product/vendor | Row shape/count `VERIFIED`; candidate orphan mappings remain `UNKNOWN` |
| `Sales_details`, `Back_Sales_details`, `Purchase_details`, `Back_purchase_details` | Preserve source identity and historical unit/factor/expiry snapshots; no stock effect until the owning module and import gate are approved | Product joins `VERIFIED`; effect, unit, return, and batch completeness `UNKNOWN` |

The guarded inventory and unit-validation SQL was executed against the isolated `PharmaCoreLegacyAnalysis_20261117` database and its 20 CSV result sets were replay-verified. This matrix remains a preservation plan, not an import authorization.

| Legacy source | Target treatment | Decision status |
|---|---|---|
| `Product_Amount` | `LegacyStockSnapshot` then one approved opening baseline or preserved-only | Snapshot candidate VERIFIED; current semantics and duplicate profiles pending |
| `Product_amount_Change` | Preserve source history; transform to movements only after operation/coverage/order proof | Change evidence VERIFIED; complete ledger UNKNOWN |
| `Product_amount_update` | Preserve as correction/update evidence; do not replay automatically | Update evidence VERIFIED; meaning UNKNOWN |
| `Product_amount_reg_update` | Preserve with `paru_id` and unit/quantity fields; map only after parent/operation profile | Registration/update meaning UNKNOWN |
| `Start_stock_header/details` | Preserve zero-row structures; may define future opening workflow, not current rows | Zero-row source VERIFIED |
| `Store_convert_header/details` | Preserve zero-row structures; no transfers loaded from this source | Zero-row source VERIFIED |
| `Shortcoming` | Inventory shortage evidence with raw product/vendor keys and resolution state | 6,433 exact rows; 3,983 product and 4,849 vendor candidate orphans require mapping evidence |
| Purchase/sale/return lines | Owning modules preserve immutable line snapshots and submit only approved effects | Product joins evidenced; unit/expiry/return completeness pending |

## Reject/defer rules

Reject or quarantine when source key, product, store, unit, quantity, expiry, or operation type is missing/ambiguous and a target constraint would require invention. Keep raw values and a reason code. Specific reasons include `UnknownProduct`, `UnknownStore`, `UnknownUnit`, `AmbiguousIdentifier`, `InvalidQuantity`, `UnsupportedFraction`, `UnknownCounterNamespace`, `UntrustedExpiry`, `DuplicateStockIdentity`, `UnresolvedOperationType`, `UnmatchedShortcomingProduct`, `UnmatchedShortcomingVendor`, and `DuplicateOrReplayedMovement`.

## Deterministic reruns and idempotency

The source tuple `(source_system, source_table, source_record_id)` identifies the preserved legacy row. `Product_Amount` source context such as `(store_id, product_id, counter_id)` is stored as evidence and is not used as a substitute for the source row key or as a batch identity. The mapping version is part of the staged snapshot identity: a new mapping version preserves a new observation/review of the same source row, while an exact duplicate `(source tuple, mapping version)` is rejected. The opening baseline uses `(cutover_run, target_stock_identity)` as its idempotency key. A movement derived from a document uses `(source_module, source_document, source_line, posting_version)`. Re-running a migration produces the same accepted/rejected/deferred set and never creates another opening baseline or movement.

## Quantitative acceptance tests

| Reconciliation | Required result |
|---|---|
| Source table accounting | Counts for 9,692 `Product_Amount`, 55,465 `Product_amount_Change`, 689 `Product_amount_update`, 2,996 `Product_amount_reg_update`, and all zero-row opening/transfer tables sum exactly to accepted/rejected/deferred/preserved |
| Store coverage | Both source `Stores` rows classified; all stock rows have matched/unknown store status |
| Product coverage | Every stock and shortage product key classified; no 3,983 orphan candidate is silently dropped |
| Vendor coverage | Every shortage/product vendor key classified; no 4,849 orphan candidate is assigned to a supplier by guess |
| Quantity integrity | Positive/zero/negative/fractional distributions recorded; target transformations explain every changed value |
| Expiry integrity | Null/valid/invalid/sentinel dates counted per source; no date defaulting |
| Snapshot/balance | Target opening baseline equals approved source snapshot per identity, or discrepancy has an explicit reason/approval |
| Movement safety | No legacy row is both included in the opening baseline and replayed as an equivalent movement |
| Historical line coverage | Purchase, sale, and return references link to product mappings or explicit rejects/deferred state |
| Repeatability | Two identical runs produce identical mapping keys, counts, rejects, and discrepancy totals |

Financial and stock acceptance thresholds must be approved by domain owners. A successful EF migration or PostgreSQL schema test is not inventory migration evidence.

## Cutover and late transactions

Freeze or record the source cutover timestamp, capture the final source snapshot, and define whether late legacy transactions are imported as additional approved documents, preserved-only evidence, or a controlled delta. Never silently overwrite target-native movements. Rollback must restore the previous source-of-truth declaration and preserve both run evidence sets.
