# Suppliers and Purchases — Legacy Discovery and Profiling

| Field | Value |
|---|---|
| Status | REVIEWED — evidence-backed; historical evidence importer and archive implemented |
| Evidence date | 2026-11-18 |
| Analysis source | `PharmaCoreLegacyAnalysis_20261117`, restored from approved backup set `FILE=2` |
| Query definition | [`scripts/profile-legacy-suppliers-purchases.sql`](../../../scripts/profile-legacy-suppliers-purchases.sql) |

## 1. Restore and evidence boundary

`RESTORE HEADERONLY` found two full backup sets for database `stock`. Set 1 finished at `2026-11-14 16:00:03`; set 2 finished at `2026-11-14 18:58:54`. `RESTORE FILELISTONLY` verified logical files `stock_Data` and `stock_Log`. Set 2 was restored to a new LocalDB database named `PharmaCoreLegacyAnalysis_20261117`; the database is `ONLINE`, compatibility level `100`, and `READ_ONLY=True`.

The original `.bak` was not modified. Profiling was executed through aggregate-only `SqlClient` queries. The output contains counts, distributions, key coverage, and arithmetic diagnostics only; no invoice content, supplier contact values, notes, credentials, or individual financial records were exported.

## 2. Required source scope and observed counts

| Source table | Rows | Primary key observed | Classification | Migration decision |
|---|---:|---|---|---|
| `Vendor` | 161 | `vendor_id` | VERIFIED structure; supplier role INFERRED | Preserve as supplier-source candidates; do not equate to `Companys`. |
| `Companys` | 1,221 | `company_id` | VERIFIED structure; manufacturer/company role INFERRED | Preserve as separate company-source candidates; resolve role before merge. |
| `Product_Vendor` | 6,092 | `(PV_id, product_id, vendor_id)` | VERIFIED product/vendor association | Preserve association and raw commercial fields; no automatic price-history claim. |
| `Gedo_Vendors` | 833 | `gv_id` | VERIFIED financial/vendor reference shape; meaning UNKNOWN | Preserve as historical candidate records; do not call balances payable yet. |
| `Purchase_header` | 811 | `purchase_id` | VERIFIED purchase-document shape; posting meaning UNKNOWN | Preserve full header snapshot and raw flags; do not infer receipt/payment. |
| `Purchase_details` | 13,555 | `(details_id, purchase_id)` | VERIFIED line shape; unit/posting meaning UNKNOWN | Preserve all line fields and source identifiers; reject unsafe stock conversion. |
| `Back_purchase_header` | 3 | `back_purchase_id` | VERIFIED return-document shape; linkage semantics UNKNOWN | Preserve as historical returns; link only when evidence proves it. |
| `Back_purchase_details` | 61 | `(back_purchase_id, details_id)` | VERIFIED return-line shape; original-line linkage UNKNOWN | Preserve raw `details_id`; never fabricate original purchase-line links. |
| `Order_header` | 0 | `order_id` | VERIFIED zero-row order structure | Preserve schema classification and defer migration; no operational history. |
| `Order_details` | 0 | `(details_id, order_id)` | VERIFIED zero-row order structure | Preserve schema classification and defer migration. |
| `Temp_Purchase_header` | 3 | `temp_purchase_id` | VERIFIED exact count and temporary/staging shape; lifecycle UNKNOWN | Preserve as quarantined historical staging evidence; never post automatically. |
| `Temp_Purchase_details` | 79 | `(details_id, temp_purchase_id)` | VERIFIED exact count and temporary/staging shape; lifecycle UNKNOWN | Preserve as quarantined staging evidence; not an approved purchase. |
| `Products` | 33,551 | `product_id` | VERIFIED catalog identity source | Products owns identity; Purchases keeps historical line snapshots. |
| `Product_Amount` | 9,692 | `(store_id, product_id, counter_id)` | VERIFIED stock snapshot candidate | Inventory owns interpretation; Purchases does not write balances. |
| `Stores` | 2 | `store_id` | VERIFIED location source | Preserve source store IDs and require mapped target location. |
| `Employee` | 5 | `emp_id` | VERIFIED actor source | Preserve actor IDs; do not import passwords or default actors. |
| `Gedo_Financial` | 25,866 exact; 25,877 stale metadata | `gf_id` | VERIFIED financial event/reference shape; accounting meaning UNKNOWN | CashFinancial owns interpretation and posting; raw source mapping remains separate. |
| `company_Owner` | 0 | `coow_id` | VERIFIED zero-row ownership structure | Defer; no evidence of active ownership rows. |

The restored database declares zero foreign keys. All relationships below are candidate joins validated by aggregate queries, not database-enforced facts.

## 3. Verified candidate relationships

| Candidate join | Observed result | Classification | Decision |
|---|---:|---|---|
| `Product_Vendor.product_id` → `Products.product_id` | 6,092/6,092 matched | VERIFIED join coverage | Preserve as product/vendor association. |
| `Product_Vendor.vendor_id` → `Vendor.vendor_id` | 6,092/6,092 | VERIFIED join coverage | Vendor is the observed supplier association target. |
| `Products.company_id` → `Companys.company_id` | 33,551/33,551 non-null candidates matched | VERIFIED join coverage; role UNKNOWN | Preserve separate company identity; do not merge with Vendor. |
| `Gedo_Vendors.vendor_id` → `Vendor.vendor_id` | 833/833 | VERIFIED join coverage | Strong source link, but financial meaning remains UNKNOWN. |
| `Gedo_Vendors.gf_id` → `Gedo_Financial.gf_id` | 232/833 | VERIFIED partial coverage | Preserve unmatched 601 as unresolved financial references. |
| `Purchase_details.purchase_id` → `Purchase_header.purchase_id` | 13,555/13,555 | VERIFIED join coverage | Header/detail migration can be deterministic. |
| `Purchase_details.product_id` → `Products.product_id` | 13,555/13,555 | VERIFIED join coverage | Product identity is available for every observed line. |
| `Purchase_header.vendor_id` → `Vendor.vendor_id` | 811/811 | VERIFIED join coverage | Header supplier mapping is deterministic to Vendor. |
| `Purchase_header.store_id` → `Stores.store_id` | 811/811 | VERIFIED join coverage | Store mapping is deterministic for observed headers. |
| `Purchase_header.insert_uid` → `Employee.emp_id` | 811/811 parseable/matched | VERIFIED candidate actor coverage | Preserve source actor reference; do not infer authorization. |
| `Purchase_header.gf_id` → `Gedo_Financial.gf_id` | 1/811 | VERIFIED partial coverage | Do not infer financial posting for the other 810 headers. |
| `Purchase_header.order_id` → `Order_header.order_id` | 0/811 | VERIFIED no matches | `order_id` is not a usable order link in this backup. |
| `Back_purchase_details.back_purchase_id` → `Back_purchase_header.back_purchase_id` | 61/61 | VERIFIED join coverage | Return header/detail migration is deterministic. |
| `Back_purchase_details.product_id` → `Products.product_id` | 61/61 | VERIFIED join coverage | Return product identity is available. |
| `Back_purchase_header.vendor_id` → `Vendor.vendor_id` | 3/3 | VERIFIED join coverage | Return supplier mapping is deterministic to Vendor. |
| `Back_purchase_header.gf_id` → `Gedo_Financial.gf_id` | 3/3 | VERIFIED candidate join | Still not proof of accounting semantics. |
| purchase line + header store/product/counter → `Product_Amount` | 13,555/13,555 | VERIFIED snapshot-key match | Useful for investigation only; not proof that the purchase posted stock. |
| return line + header store/product/counter → `Product_Amount` | 61/61 | VERIFIED snapshot-key match | Useful for reconciliation only; not proof of reversal. |

## 4. Key and identifier findings

- `Vendor.vendor_id`, `Companys.company_id`, `Product_Vendor.PV_id`, `Purchase_header.purchase_id`, and `Back_purchase_header.back_purchase_id` are unique and non-null in the profile.
- `Purchase_details.details_id` is not globally unique: 239 distinct values across 13,555 rows. Its declared composite key includes `purchase_id`; target identity must preserve the composite source key.
- `Back_purchase_details.details_id` is not globally unique: 45 distinct values across 61 rows. Its declared composite key includes `back_purchase_id`.
- `Purchase_header.bill_number` is non-null/non-blank for all 811 headers, with 810 distinct values and one duplicate excess row. It is not a safe global unique key without supplier/store/period policy.
- `Purchase_header.back_number` had no numeric match to `Back_purchase_header.back_purchase_id`; it cannot be treated as a proven return foreign key.

## 5. Profiling results that affect design

### Dates and audit

- All 811 purchase headers have both `bill_date` and `insert_date`; every observed `bill_date` is earlier than `insert_date`. They are distinct business events and must not be collapsed.
- `Purchase_header.update_uid` is missing for 810 rows; `Purchase_details.update_uid` is missing for 13,532 rows. Missing update actors are preserved as missing, not replaced with a default employee.
- All observed purchase headers and details have insert timestamps in the profile; this does not prove the timestamps are business posting dates.

### Quantity and unit evidence

- `Purchase_details.amount`: 13,555 non-null and positive; 257 fractional values; range `0.16` to `527`.
- `Purchase_details.bouns`: 13,554 zero, one positive row, maximum `10`; the spelling is preserved as the source field name. Its business meaning is UNKNOWN although a free quantity is plausible.
- `Back_purchase_details.amount`: 61 positive integer values, range `1` to `5`.
- The verified `Purchase_details` schema has no explicit purchase-unit column. `counter_id` exists but is not proven to be a batch or unit identifier.
- Therefore no box/strip/tablet/base-unit conversion is safe for historical stock posting without approved Products/Inventory evidence.

### Prices, discounts, tax-like fields, and totals

- `Purchase_details.buy_price` is non-null, positive for all 13,555 rows, range `0.99` to `1,343.70`; `sell_price` is also positive for all rows.
- Header `bill_disc_per`, `bill_disc_money`, and `bill_tax` are zero for all 811 rows in this backup. `bill_other_expenses` is non-zero in 15 rows, maximum `1,027`.
- `Purchase_details.tax_price` is zero in 13,480 rows and non-zero in 75; `co_tax_price` and `back_tax_price` are zero in all observed detail rows. These are distributions only; legal tax meaning is UNKNOWN.
- `Product_Vendor` has non-zero discount fields in 6,072 of 6,092 rows, while line-level purchase discounts are not represented by a clearly named dedicated field. Commercial relationship values and historical invoice snapshots must remain separate.
- A diagnostic of `SUM(amount * buy_price)` against `Purchase_header.total_bill` is within `0.01` for 742 headers and differs for 69; maximum absolute difference is `1,027`. This is not a formula approval. It proves header reconciliation needs explicit discount/expense/status analysis.
- All three return headers reconcile within `0.01` under the diagnostic `SUM(amount * buy_price)`; this is not evidence that the same formula is valid for every purchase document.

### Expiry and opaque flags

- `Purchase_details.exp_date` is populated for 12,911/13,555 rows; 644 are null. All non-null values are midnight timestamps in the observed profile, ranging from `2025-03-01` to `2082-06-01`.
- `Back_purchase_details.exp_date` is populated for all 61 rows, also at midnight, ranging from `2026-02-01` to `2029-08-01`.
- Raw buckets were observed but not decoded: `Purchase_header.class` = `2` for 810 rows and `1` for 1; `Purchase_header.back` = `0` for 810 and `1` for 1; `Purchase_header.sell_back` = `0` for all; `Purchase_details.back` = `0` for 13,532 and `1` for 23; `Back_purchase_header.class` = `2` for all 3. These remain UNKNOWN semantics.

### Financial candidates

`Gedo_Financial.gf_gedo_type`, `gf_from_type`, and `gf_to_type` have low-cardinality raw integer distributions, but no verified codebook or operational trace was found. `Gedo_Vendors.gf_id` matches only 232/833 rows and `Purchase_header.gf_id` only 1/811. CashFinancial must not create payable/payment effects from these columns without business validation.

## 6. Evidence limits

The profile verifies structure, relationships, value distributions, and reconciliation candidates. It does not prove what `class`, `back`, `sell_back`, `bouns`, `gain_price`, `tax_price`, `gf_*_type`, `counter_id`, or `gf_id` did operationally. It also does not prove whether a legacy purchase row changed stock, created a payable, or was later reversed. Those decisions remain explicit owner gates.

The reproducible discrepancy bucket diagnostic explains the 69 simple-formula mismatches: all 15 headers with non-zero `bill_other_expenses` differ (maximum `1,027`); among zero-expense/class-2/non-return headers, 54 differ (maximum `30.30`); the one class-1 row and one class-2 return row reconcile within `0.01`. These buckets narrow investigation but do not establish a purchase formula. Numeric-text relationship checks remain candidate coverage diagnostics only: parsing does not upgrade a text field into a verified identifier or business relationship. `company_Owner` is an exact zero-row structure in this restore and remains deferred.
