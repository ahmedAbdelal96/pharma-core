# Sales and POS — Legacy Discovery and Aggregate Profiling

| Field | Value |
|---|---|
| Status | REVIEWED — evidence-backed, implementation blocked; revalidated 2026-11-24 |
| Evidence date | 2026-11-18 original aggregate profile; 2026-11-24 bounded revalidation |
| Analysis source | `PharmaCoreLegacyAnalysis_20261117`, isolated LocalDB, `READ_ONLY=True` |
| Query definition | [`scripts/profile-legacy-sales-pos.sql`](../../../scripts/profile-legacy-sales-pos.sql) and bounded rerun [`scripts/profile-legacy-sales-pos-bounded.sql`](../../../scripts/profile-legacy-sales-pos-bounded.sql) |

## 1. Restore boundary

The approved `.bak` was inspected with `RESTORE HEADERONLY` and `RESTORE FILELISTONLY`. Backup set `FILE=2` is the full `stock` database backup finishing at `2026-11-14 18:58:54`; logical files are `stock_Data` and `stock_Log`. The existing analysis database was reused, verified on LocalDB (`DESKTOP-B96D9QN\LOCALDB#11EDABCA`), and set to `is_read_only=True` before profiling. No runtime application connection or live pharmacy database was used.

The profile ran 70 aggregate result sets. It stores no customer names, phone numbers, invoice text, notes, passwords, or individual financial transactions.

On 2026-11-24 the backup fingerprint, `FILE=2` metadata, analysis database identity, `ONLINE` state, and `READ_ONLY` state were reverified. A bounded guarded profile returned 10 aggregate result sets; it confirmed the exact counts and key join/quality findings below. The full profile is intentionally retained as the broader historical study, while the bounded profile avoids resource-heavy joins on constrained LocalDB.

## 2. Exact counts versus prior metadata

`sys.partitions.rows` returned the earlier approximate values `Sales_header=24,667` and `Sales_details=39,768`. Exact `COUNT(*)` returned `Sales_header=24,656` and `Sales_details=39,747`. The 11-header and 21-detail differences are metadata-count discrepancies in the restored database, not missing/orphan source rows in the actual table scan.

| Source table | Exact rows | Metadata/brief count | Classification |
|---|---:|---:|---|
| `Sales_header` | 24,656 | 24,667 | VERIFIED exact count; prior metadata count stale/approximate. |
| `Sales_details` | 39,747 | 39,768 | VERIFIED exact count; prior candidate set was the actual table count. |
| `Back_sales_header` | 1,183 | 1,183 | VERIFIED exact count. |
| `Back_Sales_details` | 1,388 | 1,388 | VERIFIED exact count. |
| `Sales_delivery_header` | 0 | 0 | VERIFIED zero-row structure. |
| `Sales_delivery_details` | 0 | 0 | VERIFIED zero-row structure. |
| `Sale_classes` | 2 | 2 | VERIFIED source lookup shape; values not decoded. |
| `Customer` | 25 | 25 | VERIFIED current customer master source. |
| `Customer_Class` | 2 | 2 | VERIFIED source classification table. |
| `Gedo_customers` | 78 | 78 | VERIFIED customer-financial/history candidate. |
| `Products` | 33,551 | 33,551 | VERIFIED product source. |
| `Product_Amount` | 9,692 | 9,692 | VERIFIED Inventory snapshot candidate. |
| `Stores` | 2 | 2 | VERIFIED store source. |
| `Employee` | 5 | 5 | VERIFIED actor source. |
| `Cash_disk_close` | 0 | 0 | VERIFIED zero-row cash-close structure. |
| `Gedo_Financial` | 25,877 | 25,866 | Metadata is stale by 11 rows; exact customer profile count governs financial-reference reconciliation. |
| `Cash_depots` | 5 | 5 | VERIFIED cash-depot structure; ownership/semantics UNKNOWN. |
| `Checks` | 0 | 0 | VERIFIED zero-row check structure. |
| `Account_Tree` | 114 | 114 | VERIFIED account structure; accounting semantics UNKNOWN. |
| `user_login` | 2,065 | 2,065 | VERIFIED login/session history; security semantics UNKNOWN. |

Exact table names `Sales_header_Temp` and `Sales_details_Temp` exist; the profile did not add them to the primary scope because this assignment's authoritative inventory already classifies temporary structures separately. No invented `Shift`, `Safe`, `Payments`, or `CashierSessions` table was used; none of those exact names appeared in the source table inventory query.

## 3. Keys and relationships

| Candidate | Result | Classification | Decision |
|---|---:|---|---|
| `Sales_header.sales_id` | 24,656 rows and 24,656 distinct values | VERIFIED | Preserve source header ID. |
| `Sales_details.(sales_id, details_id)` | 39,747 rows and 39,747 distinct composite values | VERIFIED | Preserve composite source line identity. |
| `Sales_details.sales_details_id` | 39,747 distinct values | VERIFIED candidate identity | Preserve as an additional source identifier, not a replacement for the composite key. |
| `Back_sales_header.back_sales_id` | 1,183 distinct values | VERIFIED | Preserve return header ID. |
| `Back_Sales_details.(back_sales_id, details_id)` | 1,388 distinct composite values | VERIFIED | Preserve return-line composite key. |
| `Sales_details` → `Sales_header` | 39,747/39,747 matched; 0 orphan | VERIFIED join coverage | The apparent 21-row gap is not an orphan category. |
| `Sales_details` → `Products` | 39,747/39,747 matched; 0 orphan | VERIFIED join coverage | Product source mapping is complete for exact rows. |
| `Sales_header.store_id` → `Stores` | 24,656/24,656 matched | VERIFIED join coverage | Preserve store source ID. |
| `Sales_header.cashier_id` → `Employee` | 24,656/24,656 matched | VERIFIED candidate actor coverage | Preserve source cashier; does not prove authorization. |
| `Sales_header.insert_uid` → `Employee` | 24,656/24,656 matched | VERIFIED candidate actor coverage | Preserve source actor; does not prove posting state. |
| Sale line + header store/product/counter → `Product_Amount` | 39,747/39,747 matched | VERIFIED snapshot-key match | Does not prove the sale deducted stock. |

The database declares zero foreign keys. These are observed candidate joins, not source constraints.

## 4. The 21-row reconciliation gap

The exact reconciliation is:

| Category | Rows |
|---|---:|
| Exact `COUNT(*)` source `Sales_details` | 39,747 |
| Details with non-null `sales_id` | 39,747 |
| Details matched to `Sales_header` | 39,747 |
| Details missing a sale header | 0 |
| Details with null `sales_id` | 0 |
| Duplicate join rows | 0 |
| Other/excluded rows | 0 |

Therefore `39,768 - 39,747 = 21` comes from comparing a stale/approximate metadata count to the exact table count. The 21 records do not exist in the current table scan and must not be reported as 21 orphan details.

## 5. Sales-header quality

The new aggregate profile corrects the older summary for this restored source:

- All exact 24,656 headers have `bill_number` null/blank and `bill_date` null.
- All 24,656 have a non-null `insert_date`, from `2025-01-15 10:49:46` through `2026-11-14 18:39:44` in the aggregate min/max output.
- `update_uid` and `update_date` are missing for 23,512 rows.
- All exact headers have at least one detail; 16,643 have one line and 8,013 have multiple lines, with a maximum of 51 lines.
- `class` is `0` for 24,616 rows and `1` for 40 rows. `sale_class` is `0` for all exact headers. These raw buckets are not decoded.
- `back` is `0` for 23,512 rows and `1` for 1,144 rows. This is a raw distribution, not proof of completion or return semantics.
- The exact source has no trustworthy business-date or invoice-number coverage in this snapshot, but rows have valid insertion timestamps. Reports must label date basis as insertion time unless business owners establish another source.

Missing invoice/date fields do not invalidate the rows. They are historical records with incomplete document metadata and must be preserved with an explicit data-quality state.

## 6. Customer and walk-in evidence

- All 24,656 exact headers have a non-null `customer_id`.
- `customer_id=0` accounts for 24,616 rows; only 40 rows match one of the 25 `Customer` rows.
- There are 12 distinct customer ID values overall, and the unmatched bucket is entirely source key `0` in the aggregate profile.
- All headers are `sale_class=0`, so no relationship between customer sentinel behavior and another sale class was observed.
- `Customer.customer_class_id` candidates match `Customer_Class` for all 25 customer rows with a non-null class.
- `Gedo_customers.customer_id` matches `Customer` for all 78 non-null candidate rows.
- All 1,183 `Back_sales_header.customer_id` values are `0` and match no `Customer` row.

The safe interpretation is a walk-in/default customer sentinel, not 24,616 corrupted customer records and not 24,616 new customer identities. Customers owns the future walk-in representation and credit/contract policy.

## 7. Payment and financial candidates

Observed aggregate distributions are evidence only:

- `network_money` is zero in all 24,656 exact sale headers.
- `major_customer_part` and `total_disc_money` are zero in all exact headers.
- `bill_cash` is negative in 3 rows, zero in 591, and ranges from `-1.15` to `2,949.35`.
- `money_change` is non-zero in all but 40 rows and has an extreme maximum of `6,224,000,396,145`, so it cannot be trusted as a normal change amount without source/business investigation.
- `total_bill` and `total_after_disc` are negative in 1 row and zero in 596; `total_bill_net` is negative in 3 rows.
- `Sales_header.gf_id` is non-null for all exact headers; 24,616 match `Gedo_Financial`, while 40 do not.
- `Sales_details.back_gf_id` matches `Gedo_Financial` for all 1,376 non-null detail references.
- `Gedo_Financial` raw type buckets are present, but no codebook was verified.

No field is promoted to cash, card, debt, refund, tender, or ledger meaning from its name. CashFinancial owns that interpretation.

## 8. Quantity, units, expiry, and returns

- `Sales_details.amount` is positive in all 39,747 exact rows; 89 are fractional; range `0.05`–`54`.
- `sale_unit` has many raw integer buckets (including 5, 10, 13, 21, and others); values are not decoded into علبة/شريط/قرص.
- `sale_unit_change` is non-null and positive for all exact detail rows, range `1`–`1,000`.
- `counter_id` has 18 distinct values, range `1`–`18`; it is not proven to be a batch.
- `Sales_details.exp_date` is null in 2,479 rows; all observed non-null values are midnight timestamps, ranging `2025-05-01`–`2082-06-01`.
- `Sales_details.back` is `1` for 1,376 rows and `0` for 38,371; `back_amount` is positive in the same 1,376-row population and `back_unit` is null in the other 38,371 rows. Semantics remain UNKNOWN.
- `Back_Sales_details.back_amount` is positive in all 1,388 rows, with 4 fractional values, range `0.5`–`38`.

The source gives strong evidence that sale/return unit fields exist, but no safe conversion rule. Products supplies approved units; Inventory validates and owns stock effects.

## 9. Return linkage

- All 1,388 return details match one of 1,183 return headers.
- All return `sales_id` values match a sale header.
- All return products match `Products`.
- All 1,388 return lines match an original `Sales_details` row by the composite pair `(sales_id, details_id)`.
- The 1,388 return rows contain 1,376 distinct original line pairs; 12 duplicate pair excess rows exist. This requires return-quantity aggregation and duplicate-effect protection.
- Joining by `details_id` alone is ambiguous for all 1,388 return rows; it is not a safe source link.
- Return headers have `customer_id=0` for all 1,183 rows; no return customer maps to `Customer`.
- Return cashier and financial references match Employee/Gedo_Financial in the aggregate profile, but this does not prove refund or stock posting.

## Evidence limitations

The profile establishes exact source counts, joins, data quality, value distributions, and arithmetic diagnostics. It does not prove what raw class/status/payment/unit fields did operationally, whether a sale deducted stock, whether a payment was collected, or whether a return re-entered sellable stock. Those remain owner decisions.

## Customer-domain delta — 2026-11-18

The Customer profile verified `Customer=25`, `Customer_Class=2`, `Customer_Area=1`, `customer_contracts=0`, and `Gedo_customers=78`. All 40 nonzero Sales customer references match Customer rows; the remaining 24,616 headers use raw `customer_id=0`. All 1,183 return headers use the same raw sentinel. `customer_disc_per` and `major_customer_part` are zero for both attribution populations; this does not prove old payment, credit, or discount behavior.
