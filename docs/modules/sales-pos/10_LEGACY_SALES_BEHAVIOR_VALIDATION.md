# Sales/POS Legacy Behavior Validation

Status: `VERIFIED SOURCE EVIDENCE — HISTORICAL ARCHIVE IMPLEMENTED; OPERATIONAL EFFECTS DEFERRED`

Evidence revalidation: 2026-11-24 (Africa/Cairo)

This document is the source-of-truth validation record for the future Sales/POS design. It separates facts observed in the isolated SQL Server restore from interpretations and proposed target behavior. It does not authorize LegacyImport, stock replay, payment replay, or a runtime SQL Server connection.

## 1. Protected evidence boundary

| Evidence item | Verified value | Classification |
|---|---|---|
| Backup | `docs/old_database/stock_backup_2026_11_14_160000.bak` | VERIFIED path; the backup remains unmodified and is not tracked by Git |
| Backup SHA-256 | `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358` | VERIFIED |
| Backup size | `125,996,544` bytes | VERIFIED |
| Backup set used | `FILE=2`, database `stock`, type `Database`, finish `2026-11-14 18:58:54` | VERIFIED by `RESTORE HEADERONLY` |
| Logical files | `stock_Data` (`D`), `stock_Log` (`L`) | VERIFIED by `RESTORE FILELISTONLY` |
| Analysis server | `DESKTOP-JRN8307\LOCALDB#CFC3262A` | VERIFIED |
| Analysis database | `PharmaCoreLegacyAnalysis_20261117` | VERIFIED |
| Database state | `ONLINE`, `MULTI_USER`, `is_read_only=True`, `Updateability=READ_ONLY` | VERIFIED before the bounded profile |

The first independent state check on 2026-11-24 found the analysis database temporarily writable because an earlier profile session was still running. The session was identified as the agent's own `Core .Net SqlClient Data Provider` session, terminated after it became suspended on `RESOURCE_SEMAPHORE`, and no other database sessions remained. The isolated analysis database was then set back to `READ_ONLY` and verified again. No source rows, schema, backup file, operational database, or PharmaCore runtime database were modified.

The existing [`profile-legacy-sales-pos.sql`](../../../scripts/profile-legacy-sales-pos.sql) remains the full aggregate study. The new [`profile-legacy-sales-pos-bounded.sql`](../../../scripts/profile-legacy-sales-pos-bounded.sql) adds the same safety guards and a smaller set of deterministic existence checks for constrained LocalDB reruns. Its 2026-11-24 execution returned 10 aggregate result sets and 10 rows.

## 2. Exact counts and relationships

The bounded read-only run and the previously recorded full profile agree on these exact counts:

| Check | Evidence | Classification | Target consequence |
|---|---:|---|---|
| `Sales_header` | 24,656 | VERIFIED exact `COUNT_BIG(*)` | Preserve every source header and its source ID |
| `Sales_details` | 39,747 | VERIFIED exact `COUNT_BIG(*)` | Preserve every source line |
| `Back_sales_header` | 1,183 | VERIFIED | Preserve every return header |
| `Back_Sales_details` | 1,388 | VERIFIED | Preserve every return line |
| Sales detail → header | 39,747/39,747 | VERIFIED bounded `EXISTS` match | No orphan sale line is evidenced |
| Sales detail → product | 39,747/39,747 | VERIFIED bounded `EXISTS` match | Product mapping is a prerequisite but not a price/unit approval |
| Sales detail → `Product_Amount` snapshot key | 39,747/39,747 | VERIFIED candidate match | This is snapshot coverage, not proof that a sale deducted stock |
| Sales header → store | 24,656/24,656 | VERIFIED candidate match | Preserve source store ID |
| Sales header → cashier employee | 24,656/24,656 | VERIFIED candidate match | Preserve actor evidence; does not grant current permission |
| Sales header → insert actor employee | 24,656/24,656 | VERIFIED candidate match | Preserve actor evidence |
| Return detail → return header | 1,388/1,388 | VERIFIED | Preserve parent identity |
| Return detail → original sale line `(sales_id, details_id)` | 1,388/1,388 | VERIFIED | Use the composite pair only |
| Return original pairs | 1,376 distinct pairs; 12 duplicate-pair excess rows in 12 groups | VERIFIED | Aggregate/review before any target effect |
| `details_id`-only return lookup | Ambiguous for all 1,388 return lines | VERIFIED full profile | Never use `details_id` alone |

The previous approximate `sys.partitions` values `24,667` headers and `39,768` details are stale metadata. The difference is not 21 orphan rows: the exact table scan has 39,747 details, all linked to a header and product.

## 3. Schema, key, and index evidence

The legacy database declares zero foreign keys. The following are candidate relationships established by aggregate joins, not source constraints.

| Table | Key/index evidence | Relevant storage facts | Meaning safe to carry forward |
|---|---|---|---|
| `Sales_header` | Clustered PK `PK_Sales_trans_h(sales_id)` | `sales_id` is `decimal(18,0)`; `bill_number` is `varchar(50)`; `bill_date` is `datetime` | Source header identity is stable; invoice/date completeness is not |
| `Sales_details` | Clustered PK `PK_Sales_details(sales_id, details_id)` | `amount` is `float`; `sale_unit` is `int`; `sale_unit_change` is `decimal(18,0)`; `sell_price`/`total_sell` are `money`; `sales_details_id` is an additional non-null decimal candidate ID | Preserve composite line identity and the additional source ID; do not copy `float` as authoritative quantity |
| `Back_sales_header` | `back_sales_id` is the clustered PK | `sales_id`, `customer_id`, cashier, `gf_id`, money-like fields, and `insert_date` are present | Return header lineage is available; refund effect is not proven |
| `Back_Sales_details` | No declared composite PK in the observed index set; `back_sales_details_id` is a source ID | `back_sales_id`, `sales_id`, `details_id`, `back_amount`, `back_unit`, `back_unit_change`, prices, expiry, and `back_gf_id` exist | Preserve return-line identity and original composite attribution; do not invent uniqueness by `details_id` |
| `Products` | Clustered PK `PK_Products(product_id)`; nonclustered name indexes | Product IDs and unit/price/code fields are source candidates | ProductsCatalog owns target identity and approved definitions |
| `Product_units` | PK `PK_Product_units(unit_id)`; 47 rows | Code and Arabic/English labels | Unit vocabulary evidence only until approved target mapping |
| `Product_Amount` | Composite clustered PK `(store_id, product_id, counter_id)`; 9,692 rows | `amount` is `decimal(18,3)`; expiry, supplier, buy/sell/tax price fields exist | Inventory snapshot candidate; `counter_id` is not a proven batch |
| `Product_Changes` | PK `product_change_id`; 4,993 rows | Old/new price and old/new unit-ratio candidates | Historical change evidence; never rewrite transaction snapshots |
| `Stores` | PK `store_id`; 2 rows | `active` is a raw `char(1)` | Preserve source store identity; activation policy is modern |
| `Customer` | PK `customer_id`; 25 rows | Customer class, money, active/deleted, contract and insurance-like fields | Customers owns identity and credit policy |
| `Employee` | PK `emp_id`; 5 rows | `active/deleted` flags and credentials exist in source | Preserve actor IDs only; never reuse legacy credentials or flags as permissions |
| `Gedo_Financial` | PK `gf_id`; exact count 25,866 | Raw type fields have no verified codebook | CashFinancial owns classification; no automatic ledger effect |
| `Cash_depots` | PK `cash_depot_id`; 5 rows | Current-money and account-like fields exist | Cash/drawer semantics remain UNKNOWN |
| `Cash_disk_close` | Structure exists, exact row count 0 | No observed close evidence | Do not invent a shift-close workflow from the table name |
| `Sales_header_Temp` / `Sales_details_Temp` | Structures exist, both exact counts 0 | Temporary shapes differ in some actor types | Preserve as staging evidence; do not treat as posted sales |

## 4. Header and document behavior

| Observation | Result | Classification |
|---|---:|---|
| `bill_number` blank/null | 24,656/24,656 | VERIFIED |
| `bill_date` null | 24,656/24,656 | VERIFIED |
| `insert_date` populated | All exact headers; range `2025-01-15` through `2026-11-14` | VERIFIED |
| `class=0` / `class=1` | 24,616 / 40 | VERIFIED raw buckets; meaning UNKNOWN |
| `sale_class=0` | 24,656/24,656 | VERIFIED raw bucket; meaning UNKNOWN |
| `back=0` / `back=1` | 23,512 / 1,144 | VERIFIED raw bucket; meaning UNKNOWN |
| `Sales_header` has at least one line | 24,656/24,656 | VERIFIED |
| Single-line/multi-line headers | 16,643 / 8,013; maximum 51 lines | VERIFIED |

The modern document must therefore carry an explicit date basis. For legacy reporting, `insert_date` may be displayed as source insertion time only; it must not be relabeled as business sale date. A missing bill number is a historical data-quality state, not a reason to fabricate a number or reject the row.

## 5. Unit, quantity, expiry, and historical packaging evidence

The source has strong product-specific packaging evidence but not a universal transaction conversion rule.

### Verified transaction distributions

- `Sales_details.amount` is positive for all exact sale lines; 89 are fractional; observed range is `0.05`–`54`.
- `Back_Sales_details.back_amount` is positive for all return lines; 4 are fractional; observed range is `0.5`–`38`.
- `sale_unit` and `back_unit` contain opaque integer buckets. `counter_id` has 18 distinct values in sales lines.
- `sale_unit_change` is positive for every sale line, with observed range `1`–`1,000`.
- `exp_date` is null for 2,479 sale lines and for 64 return lines. Non-null values are source timestamps, not automatically approved batch/expiry identities.

### Product-specific packaging cross-evidence

The guarded unit validation evidence records:

- `Products.product_unit1`, `product_unit2`, `product_unit3` are unit candidates.
- `product_unit1_2` and `product_unit1_3` behave as product-specific factor candidates. Among 166 product definitions with two valid factors, 164 are divisible and 2 are exceptions: `(3,4)` and `(25,270)`.
- 39,685/39,747 sale lines match one current product packaging level and its recorded factor; 36 do not match a current unit; 26 have a unit match but a factor mismatch.
- 1,381/1,388 return lines match one current factor; 7 require review.
- `Product_Changes` contains 4,993 rows; 81 rows show a `unit1_2` change, 94 show a `unit1_3` change, and 65 show both in the same row.
- Unit-price comparisons are directionally consistent but not a proof of historical price calculation: `unit2_sell_price` matched `sell_price / product_unit1_2` for 32,749/33,547 eligible rows and `unit3_sell_price` matched `sell_price / product_unit1_3` for 32,741/33,548 eligible rows at the study tolerance.

Classification: the relationship between product-level factors and package pricing is `INFERRED/STRONG EVIDENCE`; the meaning of every legacy transaction unit, effective date, rounding policy, and historical factor is still `UNKNOWN`. The target must preserve the factor and unit snapshot captured at posting/import time and never recalculate an old line from today's packaging definition.

## 6. Pricing and money behavior

The source stores price-like values in `money`, `decimal`, and `float` fields. The following are observations, not formulas:

- `sell_price`, `buy_price`, `total_sell`, `disc_money`, and percentage fields exist at line level.
- `network_money` is zero for all 24,656 exact headers.
- `bill_cash` is negative in 3 headers; `total_bill` is negative in 1; `total_bill_net` is negative in 3.
- `money_change` has a maximum of `6,224,000,396,145.0000`; it is not safe to adopt as a normal change formula.
- The simple comparison of summed `total_sell` to header totals agrees for some populations and fails for others. The previous aggregate diagnostic found 1,144 class-0 headers outside the simple `total_bill` comparison, with a maximum difference of 758.

No legacy column is promoted to tax, discount precedence, tender, customer credit, change, profit, or cash-drawer meaning. The modern contract must use PostgreSQL `numeric`/C# `decimal`, preserve source money snapshots, and require an owner-approved formula and rounding policy.

## 7. Customer, cashier, financial, and operational evidence

- `customer_id=0` appears on 24,616 sale headers and all 1,183 return headers. Only 40 sale headers match the 25-row `Customer` table. This is `VERIFIED sentinel evidence`; it is not permission to create 24,616 customer records.
- All exact sale headers match `Stores`, `Employee.cashier_id`, and `Employee.insert_uid` candidate joins. This proves source attribution coverage only; it does not prove current identity authorization.
- `Sales_header.gf_id` matches `Gedo_Financial` for 24,616 headers; 40 do not. `gf_id` is a source reference, not a payment-posting command.
- `Cash_disk_close` has zero rows. The exact names `Shift`, `Safe`, `Payments`, and `CashierSessions` were not present in the profiled table inventory. CashFinancial and Operations must approve any modern shift/drawer model.
- `Sales_delivery_header` and `Sales_delivery_details` both have zero rows in this source.

## 8. Source behavior classification

| Claim | Classification | Why |
|---|---|---|
| Sale and return header/detail structures exist with the counts above | VERIFIED | Exact aggregate scan |
| Sale details use `(sales_id, details_id)` as the safe composite source key | VERIFIED | PK/index and complete joins |
| Return details refer to the original sale through `(sales_id, details_id)` | VERIFIED candidate relationship | Complete aggregate match; no declared FK |
| `customer_id=0` is a walk-in/default sentinel | INFERRED/strong evidence | Dominant unmatched value and all return headers; owner still approves target representation |
| `product_unit1_2`/`product_unit1_3` are packaging factors | INFERRED/strong evidence | Product, price, and transaction cross-evidence; source application semantics not present |
| `counter_id` is a batch number | UNKNOWN | No verified batch relation or codebook |
| `back=1` means a completed return or stock reversal | UNKNOWN | Raw distribution only |
| `class`/`sale_class` identify a sale lifecycle | UNKNOWN | Values are not decoded |
| `bill_cash` is the collected cash tender | UNKNOWN | Negative/zero anomalies and no codebook |
| `money_change` is the change due to the customer | UNKNOWN/unsafe | Extreme outlier and no universal formula |
| `Product_Amount` proves sales deducted stock | UNKNOWN | Snapshot join only |
| `Cash_disk_close` proves shift closing | UNKNOWN | Zero rows |

## 9. Implementation safety conclusion

LegacyImport must stage every source row with its source tuple, raw values, source snapshot, and reconciliation status. A historical sale/return remains `HistoricalUnclassified` or `HistoricalUnposted` unless both Inventory and CashFinancial lineage are proven and explicitly approved. No source row may create a live stock movement, payment, refund, customer balance, or receipt merely because a matching ID exists.

The historical evidence archive is implemented in the Sales module; see [08_MIGRATION_AND_RECONCILIATION.md](08_MIGRATION_AND_RECONCILIATION.md) for local reconciliation. The owner decisions in D-026 through D-035 still govern interpretation and operational posting. Historical rows do not authorize stock replay, payment/refund creation, customer balances, or decoding of raw class values. The original SQL Server backup remains unchanged.
