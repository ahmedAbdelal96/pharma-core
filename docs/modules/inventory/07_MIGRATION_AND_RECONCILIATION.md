# Inventory Migration and Reconciliation

| Field | Value |
|---|---|
| Status | LOCAL LEGACY OPENING SNAPSHOT IMPORT VERIFIED — PRODUCTION CUTOVER NOT IN SCOPE |
| Authority | [migration strategy](../../database/migration-and-reconciliation-strategy.md), [Products migration](../products-catalog/06_MIGRATION_AND_RECONCILIATION.md), [legacy discovery](01_LEGACY_DISCOVERY.md) |
| Import status | 9,691 of 9,692 source stock rows imported and reconciled in local `pharmacore_dev` on 2026-12-15; one expiry exception preserved |
| Core rule | Do not double-count a legacy snapshot and replayed historical movements |

## Prerequisites

1. A dated isolated read-only SQL Server restore and exact row-count profile.
2. Mapped active products with existing approved package level 1 and source unit1 mapping.
3. Source stores staged by ID; primary store chosen from stock and transaction evidence.
4. A valid nonnegative source quantity; expiry preserved when present and required expiry isolated when absent.
5. Local opening import keyed by source group and mapping version; refresh protects identities with posted modern movement.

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

The executed local path is the snapshot baseline plus preserved per-row evidence, not purchase-minus-sale reconstruction.

### Phase 5: Reconcile and cut over

Reconcile per store/product/approved unit and, only when approved, expiry/batch grouping. Compare source snapshot quantity to target opening balance, list discrepancy reasons, approve thresholds, and record cutover/late-transaction handling. Do not start new posting until the target source of truth is declared active.

## Source mapping

### Completed local snapshot run

- Source backup SHA-256: `df38a911ce3d1908100e31462f64b11e89ba2c4979d56aca73d6ba7e9b54e358`; `Product_Amount` row count: 9,692.
- Two stores were preserved by source ID. Store `1` (`الصيدلية`) is Active and primary because it contains all 9,692 stock rows, 24,656 sales headers, and 811 purchase headers; store `2` (`اكسبير`) remains Inactive because it has no stock or recorded sales/purchases.
- 9,691 stock rows are mapped to 9,691 distinct product/store/unit/expiry positions with 9,691 activated LegacySnapshot baselines. One row (source `pa_id=1968`) is preserved as `MissingRequiredExpiry`; the product is marked expiry-controlled and the source expiry is null.
- The source and target each total `7,693.044` in the source unit1. All 3,778 product/store/verified-unit groups reconcile exactly. The 9,691 imported source rows contain 6,306 zero quantities and 3,385 positive quantities; no negative quantities were imported.
- Of the source rows, 9,451 have an expiry date, 240 have no expiry while their products are not expiry-controlled, and the single remaining null-expiry row is the exception. 1,982 positions are expired as of 2026-12-15; they remain visible for inventory/expiry review and are excluded from POS sale resolution. Raw buy/sell/tax price strings and vendor IDs are preserved on all 9,692 source snapshots and do not create valuation or financial postings.
- Store 1 currently has 9,691 stock identities; store 2 has none. Repeating the same import refreshed all 9,691 baselines without adding identities, balances, baselines, or movements. A posted modern movement protects its identity and marks the source row discrepant for reconciliation.
- A disposable PostgreSQL integration test refreshes the sanitized source fixture, promotes its product, imports its opening stock, finds it through POS, completes a sale, and verifies the posted stock movement and reduced balance.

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
# Snapshot refresh concurrency and movement protection

Opening-stock imports take the same `stock_identities` row locks as ordinary inventory posting, in stable identity order, after obtaining the transaction-scoped source-lineage advisory lock. They then reload and require the latest source backup baseline. An older backup cannot refresh a balance.

If a later snapshot changes expiry or source stock identity after the original identity has posted modern movements, the importer preserves the posted identity and balance, does not create a second opening position, and marks source reconciliation discrepant for review. This is covered by PostgreSQL integration tests for row-lock serialization, expiry identity change after a POS sale, stale snapshot rejection, and exact balance preservation.
