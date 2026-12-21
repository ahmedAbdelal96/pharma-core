# Inventory Legacy Discovery and Profiling

| Field | Value |
|---|---|
| Status | VERIFIED AGGREGATE RESULTS — READY FOR OWNER DECISION REVIEW |
| Evidence date | 2026-11-18 |
| Source | Dated isolated SQL Server analysis plus aggregate-only Inventory profiler |
| Runtime boundary | No live SQL Server connection; no raw records or backup content added |
| Classification | `VERIFIED` schema/observations; `INFERRED` interpretation; `UNKNOWN` behavior; `PROPOSED` PharmaCore rule |

## Evidence availability

The aggregate-only profiler [`scripts/profile-legacy-inventory.sql`](../../../scripts/profile-legacy-inventory.sql) and guarded unit validation both executed through ADO.NET against `PharmaCoreLegacyAnalysis_20261117` on LocalDB after verifying `ONLINE` and `READ_ONLY`. The nine inventory CSV result sets and eleven unit-validation CSV result sets were replayed against the scripts and matched exactly. No source records were selected. Operation codes, parent semantics, and movement completeness remain unresolved.

Available evidence is sufficient to establish table shape, row counts, primary keys, null counts, candidate joins, and the aggregate quantity/sign/expiry distributions recorded below. Duplicate-key diagnostics, operation/type distributions, parent-link semantics, actor ordering, and business interpretation remain open.

## In-scope source tables

| Source table | Rows | Schema facts | Candidate owner | Meaning status |
|---|---:|---|---|---|
| `Product_Amount` | 9,692 | Composite PK `store_id`, `product_id`, `counter_id`; `amount` decimal(18,3); supplier, buy/sell/tax price, `exp_date`, actors, update flags, `pa_id` | Inventory | Product/store quantity-position shape is VERIFIED; current-balance and batch semantics UNKNOWN |
| `Product_amount_Change` | 55,465 | PK `id`; product/store/counter; `old_amount`/`new_amount` float; expiry; form/type/note; price, supplier, actor/date | Inventory | Quantity-change record shape VERIFIED; complete movement ledger versus correction/history UNKNOWN |
| `Product_amount_update` | 689 | PK `id`; old/new amount/expiry; prices, supplier, `product_unit`, note, store date, actor/date | Inventory | Update/correction candidate VERIFIED; operation semantics UNKNOWN |
| `Product_amount_reg_update` | 2,996 | PK `id`; `paru_id`; old/new amount/expiry; prices, supplier, `product_unit`, notes, store date, actor/date | Inventory | Registration/update candidate VERIFIED; parent/lifecycle semantics UNKNOWN |
| `Stores` | 2 | Store ID/code/Arabic-English names, active flag, dates/actor | Inventory/Platform boundary | Store master VERIFIED; `active='0'` meaning UNKNOWN |
| `Shortcoming` | 6,433 | Product/store/vendor/amount, class/general, notes, actor/date | Inventory | Shortage candidate VERIFIED; product/vendor namespace and business status UNKNOWN |
| `Start_stock_header` | 0 | Header ID, store, product count, total money, cashier/actor, notes/dates | Inventory | Opening-stock workflow shape VERIFIED; zero-row operational use UNKNOWN |
| `Start_stock_details` | 0 | Composite header/detail key; product/counter/expiry/amount/prices; `unit_id`, `unit_change` | Inventory | Opening line shape VERIFIED; no live opening rows in evidence |
| `Store_convert_header` | 0 | Transfer ID, from/to store, totals, product count, notes, actor/date | Inventory | Transfer header shape VERIFIED; zero-row workflow use UNKNOWN |
| `Store_convert_details` | 0 | Composite header/detail key; product/counter/amount/expiry/`unit_id`, prices, actor/date | Inventory | Transfer line shape VERIFIED; no live transfer rows in evidence |
| `Products` | 33,551 | Product ID, names/codes, product unit-like fields, lifecycle flags and prices | ProductsCatalog | Product identity only; no Inventory write ownership |
| `Product_units` | 47 | Unit ID/code/Arabic-English names, deleted/date/actor | ProductsCatalog | Unit vocabulary VERIFIED; conversion meaning UNKNOWN |
| `Purchase_header` / `Purchase_details` | 811 / 13,555 | Purchase headers/lines with product, amount, bonus, expiry, prices, returns, store/vendor | Purchases | Purchase history VERIFIED; posting and stock effect semantics UNKNOWN |
| `Back_purchase_header` / `Back_purchase_details` | 3 / 61 | Purchase return headers/details with product/amount/unit/expiry/price fields | Purchases | Return evidence VERIFIED; stock reversal semantics UNKNOWN |
| `Sales_header` / `Sales_details` | 24,656 / 39,747 | Sale headers/lines with product, amount, sale unit, expiry, prices, discounts, returns, actor | Sales | Exact population verified; prior 24,667/39,768 values were stale metadata counts |
| `Back_sales_header` / `Back_Sales_details` | 1,183 / 1,388 | Sales return headers/details with product, return amount/unit, expiry, prices, discounts | Sales | Return evidence VERIFIED; parent/original-line and stock re-entry semantics UNKNOWN |

## Available safe aggregate findings

| Finding | Evidence | Classification |
|---|---|---|
| Legacy database has zero declared foreign keys | Relationship document | VERIFIED; candidate joins are not source constraints |
| `Product_Amount.product_id` and `.store_id` candidate joins | 9,692 child keys, 9,692 matched, 0 orphan for Products and Stores | VERIFIED join evidence |
| `Product_Amount.exp_date` nulls | 241 rows have null expiry in safe profile | VERIFIED nullable source field; not proof of non-expiring stock |
| `Product_amount_Change` is much larger than `Product_Amount` | 55,465 change rows versus 9,692 current-position-shaped rows | VERIFIED count; not proof of complete movement history |
| `Product_amount_update` and `Product_amount_reg_update` are non-empty | 689 and 2,996 rows with old/new quantities | VERIFIED history candidates; semantics UNKNOWN |
| Stores have only two rows | `Stores` row count 2; `store_name_en` null for both | VERIFIED; branch/multi-store meaning UNKNOWN |
| Shortcoming product anomalies | 6,433 rows; 2,450 matched; 3,983 orphan candidates | VERIFIED candidate join; namespace/corruption status UNKNOWN |
| Shortcoming vendor anomalies | 1,584 null vendor keys; 4,849 non-null candidates; 0 matched to `Vendor` | VERIFIED candidate join; alternate namespace/snapshot possibility UNKNOWN |

Snapshot reconciliation: the read-only backup used by the isolated refresh harness contains 6,431 `Shortcoming` rows at backup-set position 1 and 6,433 at position 2. The newer set matches the 2026-11-18 aggregate profile; both counts are retained with their source chronology rather than treating snapshot drift as import loss.
| Purchase/sales expiry nulls | Purchase details 644 null; sales details 2,479 null | VERIFIED source nulls; no default expiry allowed |
| Product/line references | Purchase detail product 13,555/13,555 matched; Sales detail 39,747/39,747 matched | VERIFIED recorded joins; prior 39,768 metadata value is stale |
| Source numeric storage is mixed | Inventory amounts use decimal(18,3) in `Product_Amount` but float in change/update and transaction lines | VERIFIED; target must use explicit decimal policy, not copy float |

## Inventory profiler results — 2026-11-18

| Evidence | Aggregate result | Classification |
|---|---:|---|
| `Product_Amount` population | 9,692 rows; 1 store; 3,779 products; 19 counters | VERIFIED shape; counter/batch meaning UNKNOWN |
| Snapshot quantity distribution | 0 negative; 6,307 zero; 3,385 positive; 859 fractional; min `0.000`; max `526.000`; aggregate sum `7,693.044` | VERIFIED distribution; not a posting/balance approval |
| Snapshot expiry | 241 null; all observed timestamps at midnight; range 2025-02-01 through 2082-06-01 | VERIFIED source values; expiry policy UNKNOWN |
| Change transitions | 55,465 rows: 2 unchanged, 15,048 increases, 40,415 decreases, 1 negative-to-nonnegative, 11,276 zero transitions, 8 rows with a negative endpoint | VERIFIED aggregate; not proof of movement semantics |
| Update transitions | 689 rows: 2 unchanged, 105 increases, 582 decreases, 22 zero transitions, no negative endpoint | VERIFIED aggregate; update meaning UNKNOWN |
| Registration/update transitions | 2,996 rows: 2,994 unchanged, 2 decreases | VERIFIED aggregate; registration meaning UNKNOWN |
| Change/update expiry | Change: 3,188 null; update: 0 null; registration/update: 117 null; all observed timestamps at midnight | VERIFIED source shape; no expiry defaults |
| Product/store candidate coverage | All rows in snapshot and all three change families matched Products and Stores; each family has one distinct store | VERIFIED candidate joins; source does not enforce business semantics |
| `Shortcoming` | 6,433 rows; 2,450 product matches; 3,983 product candidates unmatched; 1,584 vendor keys null and 4,849 non-null vendor candidates unmatched; 6,422 zero amounts; no negative amounts | VERIFIED guarded aggregate; do not invent product/vendor links |
| Opening/transfer workflows | Start stock and store conversion header/detail tables are all zero | VERIFIED population; operational meaning UNKNOWN |

## What the schema does and does not prove

### `Product_Amount`

The composite key and presence of store/product/counter, amount, expiry, supplier, prices, and audit fields make it the strongest candidate for a product/store quantity position or snapshot. It does not prove whether one row is the current available balance, whether multiple rows represent batches or counters, whether `counter_id` is a batch, or whether historical rows were overwritten.

### Change/update tables

`Product_amount_Change` records old/new quantities and a type field. `Product_amount_update` and `Product_amount_reg_update` record old/new values and unit-like fields. Their keys and shapes prove change/update evidence exists; they do not prove a complete, ordered, lossless movement ledger. No future migration may replay them as movements until operation codes, ordering, parent references, and coverage are profiled.

### Opening and transfer tables

`Start_stock_header/details` and `Store_convert_header/details` are real schema structures but have zero rows in the available evidence. They are preserved as deferred workflow evidence, not treated as proof that opening or transfer history exists.

### `counter_id`

`counter_id` appears in stock, purchase, sale, return, opening, and transfer lines. It is not declared as a foreign key, is not named `batch_id`, and no evidence currently proves it identifies a batch, expiry lot, shelf, terminal, or unit. It must remain an opaque legacy dimension until targeted profiling and application evidence establish its meaning.

## Required follow-up profile

The inventory profiler has now run against `PharmaCoreLegacyAnalysis_20261117` and is read-only. The remaining follow-up questions below are deliberately narrower: duplicate-key diagnostics, operation/type value distributions, parent-link semantics, actor coverage/order, and the exact business interpretation of source timestamps remain open.

Run only against a dated isolated read-only restore and store aggregate output, never raw pharmacy rows:

1. Count total/non-null/null/blank values and duplicate composite keys for every major table key.
2. For each quantity field, count positive/zero/negative values; calculate min/max/sum, decimal scale, and fractional-value distribution without float-to-decimal fabrication.
3. Count distinct `store_id`, `product_id`, `counter_id`, `vendor_id`, `unit_id`, and their combinations; compare duplicate combinations against declared primary keys.
4. Profile expiry min/max, null count, sentinel dates, time-of-day, and date precision across stock, purchase, sale, return, and change tables.
5. Compare old/new quantities: unchanged, increase, decrease, negative-to-positive, zero transitions, and impossible/null pairs.
6. Profile operation/type fields (`form_type`, `in_type`, `class`, flags) with counts and cross-table usage; do not decode values by frequency alone.
7. Quantify parent-child matches for opening, transfer, purchase returns, sales returns, and change/update parent candidates.
8. Compare product/unit fields across Products, Product_units, stock, purchase, sale, return, and change records.
9. Profile actor/date coverage and ordering; identify whether timestamps can establish a reliable movement sequence.
10. Reconcile the exact 39,747 `Sales_details` rows against candidate joins and document any future source-snapshot discrepancy without treating stale metadata counts as rows.

The quantity distributions and sign/fraction observations above are now VERIFIED aggregates. Batch identity, unit conversion, operation meaning, movement completeness, historical reconstruction, and target posting behavior remain UNKNOWN until owner/source evidence resolves them.
