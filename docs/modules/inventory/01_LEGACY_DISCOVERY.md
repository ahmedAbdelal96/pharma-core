# Inventory Legacy Discovery and Profiling

| Field | Value |
|---|---|
| Status | REVIEWED — READY FOR OWNER REVIEW WITH PROFILING LIMITATION |
| Evidence date | 2026-11-17 |
| Source | Dated isolated SQL Server analysis represented by repository inventory, safe aggregates, and candidate joins |
| Runtime boundary | No live SQL Server connection; no raw records or backup content added |
| Classification | `VERIFIED` schema/observations; `INFERRED` interpretation; `UNKNOWN` behavior; `PROPOSED` PharmaCore rule |

## Evidence availability

The repository contains authoritative schema inventory, safe aggregate findings, and candidate joins from a prior dated isolated restore. The LocalDB restore instance is not currently available in this workspace, so a new targeted SQL aggregate run could not be executed for this assignment. This is an explicit limitation, not a reason to fabricate distributions.

Available evidence is sufficient to establish table shape, row counts, primary keys, null counts, candidate joins, and several anomaly counts. The additional quantity-sign, precision, distinct-value, expiry-pattern, and parent-link queries listed in [the profiling gate](#required-follow-up-profile) remain `NOT RUN` until an isolated read-only restore is supplied.

## In-scope source tables

| Source table | Rows | Schema facts | Candidate owner | Meaning status |
|---|---:|---|---|---|
| `Product_Amount` | 9,692 | Composite PK `store_id`, `product_id`, `counter_id`; `amount` decimal(18,3); supplier, buy/sell/tax price, `exp_date`, actors, update flags, `pa_id` | Inventory | Product/store quantity-position shape is VERIFIED; current-balance and batch semantics UNKNOWN |
| `Product_amount_Change` | 55,465 | PK `id`; product/store/counter; `old_amount`/`new_amount` float; expiry; form/type/note; price, supplier, actor/date | Inventory | Quantity-change record shape VERIFIED; complete movement ledger versus correction/history UNKNOWN |
| `Product_amount_update` | 689 | PK `id`; old/new amount/expiry; prices, supplier, `product_unit`, note, store date, actor/date | Inventory | Update/correction candidate VERIFIED; operation semantics UNKNOWN |
| `Product_amount_reg_update` | 2,996 | PK `id`; `paru_id`; old/new amount/expiry; prices, supplier, `product_unit`, notes, store date, actor/date | Inventory | Registration/update candidate VERIFIED; parent/lifecycle semantics UNKNOWN |
| `Stores` | 2 | Store ID/code/Arabic-English names, active flag, dates/actor | Inventory/Platform boundary | Store master VERIFIED; `active='0'` meaning UNKNOWN |
| `Shortcoming` | 6,437 | Product/store/vendor/amount, class/general, notes, actor/date | Inventory | Shortage candidate VERIFIED; product/vendor namespace and business status UNKNOWN |
| `Start_stock_header` | 0 | Header ID, store, product count, total money, cashier/actor, notes/dates | Inventory | Opening-stock workflow shape VERIFIED; zero-row operational use UNKNOWN |
| `Start_stock_details` | 0 | Composite header/detail key; product/counter/expiry/amount/prices; `unit_id`, `unit_change` | Inventory | Opening line shape VERIFIED; no live opening rows in evidence |
| `Store_convert_header` | 0 | Transfer ID, from/to store, totals, product count, notes, actor/date | Inventory | Transfer header shape VERIFIED; zero-row workflow use UNKNOWN |
| `Store_convert_details` | 0 | Composite header/detail key; product/counter/amount/expiry/`unit_id`, prices, actor/date | Inventory | Transfer line shape VERIFIED; no live transfer rows in evidence |
| `Products` | 33,551 | Product ID, names/codes, product unit-like fields, lifecycle flags and prices | ProductsCatalog | Product identity only; no Inventory write ownership |
| `Product_units` | 47 | Unit ID/code/Arabic-English names, deleted/date/actor | ProductsCatalog | Unit vocabulary VERIFIED; conversion meaning UNKNOWN |
| `Purchase_header` / `Purchase_details` | 811 / 13,555 | Purchase headers/lines with product, amount, bonus, expiry, prices, returns, store/vendor | Purchases | Purchase history VERIFIED; posting and stock effect semantics UNKNOWN |
| `Back_purchase_header` / `Back_purchase_details` | 3 / 61 | Purchase return headers/details with product/amount/unit/expiry/price fields | Purchases | Return evidence VERIFIED; stock reversal semantics UNKNOWN |
| `Sales_header` / `Sales_details` | 24,667 / 39,768 | Sale headers/lines with product, amount, sale unit, expiry, prices, discounts, returns, actor | Sales | Sale history VERIFIED; 39,747 detail rows matched in candidate join and 21-row count gap requires reconciliation |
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
| Shortcoming product anomalies | 6,433 non-null product candidates; 2,450 matched; 3,983 orphan candidates | VERIFIED candidate join; namespace/corruption status UNKNOWN |
| Shortcoming vendor anomalies | 4,849 non-null vendor candidates; 0 matched to `Vendor` | VERIFIED candidate join; alternate namespace/snapshot possibility UNKNOWN |
| Purchase/sales expiry nulls | Purchase details 644 null; sales details 2,479 null | VERIFIED source nulls; no default expiry allowed |
| Product/line references | Purchase detail product 13,555/13,555 matched; Sales detail candidate set 39,747/39,747 matched | VERIFIED recorded joins; sales table total mismatch requires follow-up |
| Source numeric storage is mixed | Inventory amounts use decimal(18,3) in `Product_Amount` but float in change/update and transaction lines | VERIFIED; target must use explicit decimal policy, not copy float |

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

The previously unavailable LocalDB capability is now restored for this study as `PharmaCoreLegacyAnalysis_20261117` and is read-only. The Suppliers/Purchases profile ran successfully against it. Inventory-specific quantity/change-history and Sales reconciliation queries below remain NOT RUN unless their result is explicitly recorded in the Inventory study; the purchase-specific results must not be generalized to all stock history.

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
10. Reconcile the 39,768 Sales_details rows versus 39,747 candidate-join rows and quantify the exact missing/duplicate cause.

Until this profile is run, all quantity distribution, negative-stock, fractional-unit, batch, movement-completeness, and historical-reconstruction conclusions remain UNKNOWN.
