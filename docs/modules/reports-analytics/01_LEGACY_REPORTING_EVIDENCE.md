# Legacy Reporting Evidence

This file documents legacy-source meaning and remains separate from current operational report contracts. Modern posted Sales totals and CashFinancial balances are available under the metric dictionary; their availability does not reclassify or combine legacy rows.

**Classification:** evidence record; not an implementation specification
**Restore:** `PharmaCoreLegacyAnalysis_20261117`
**Observed state:** `ONLINE`, `READ_ONLY`
**Profiler:** `scripts/profile-legacy-reports.sql`, aggregate-only, 24 result sets, completed successfully on 2026-11-18

## Exact source populations

| Source | Exact rows | Reporting interpretation |
|---|---:|---|
| `Products` | 33,551 | Product population candidate; owned by ProductsCatalog |
| `Product_Amount` | 9,692 | Current stock snapshot candidate only |
| `Product_amount_Change` | 55,465 | Change evidence; not a complete movement ledger |
| `Product_amount_update` | 689 | Change/update evidence; semantics unresolved |
| `Product_amount_reg_update` | 2,996 | Change/update evidence; semantics unresolved |
| `Shortcoming` | 6,433 | Shortage candidate; product match is incomplete |
| `Start_stock_header/details` | 0 / 0 | No observed opening-stock workflow rows |
| `Store_convert_header/details` | 0 / 0 | No observed transfer workflow rows |
| `Stores` | 2 | Store scope candidate |
| `Employee` | 5 | Actor/cashier candidate |
| `Vendor` | 161 | Supplier identity candidate |
| `Companys` | 1,221 | Company/manufacturer candidate; do not merge with Vendor |
| `Product_Vendor` | 6,092 | Product-supplier association candidate |
| `Sales_header/details` | 24,656 / 39,747 | Sale document evidence |
| `Back_sales_header/details` | 1,183 / 1,388 | Return document evidence |
| `Purchase_header/details` | 811 / 13,555 | Purchase document evidence |
| `Back_purchase_header/details` | 3 / 61 | Purchase return evidence |
| `Customer` | 25 | Registered customer identity candidate |
| `Gedo_customers` | 78 | Customer financial-history reference candidate |
| `Gedo_Financial` | 25,866 | Unclassified financial evidence; not a ledger by itself |
| `Account_Tree` | 114 | Account candidate; codebook not verified |
| `Cash_depots` / `Co_bank` | 5 / 2 | Cash/bank candidates; drawer semantics not verified |

## Sales evidence

- All 24,656 exact sales headers have missing `bill_date` and missing `bill_number`; `insert_date` is populated from 2025-01-15 through 2026-11-14. `insert_date` is source chronology, not an approved business date.
- Raw `customer_id=0` appears on 24,616 headers; 40 headers match a registered Customer. The sentinel is not a customer row and must remain an explicit walk-in outcome.
- All 39,747 sales details match a header and product in the isolated restore. Amounts are positive; 89 are fractional; 2,479 expiry values are null; 18 raw counter values occur. Unit, batch, and expiry semantics are not proven.
- All exact headers match a store and both cashier/insert actor candidates. This proves reference coverage, not permission to infer posting state.
- Return details match return headers, original sale headers, products, and the composite `(sales_id, details_id)` candidate. There are 12 duplicate composite-pair groups, and `details_id` alone is ambiguous for every return line. Automatic reversal is blocked.
- Header/line/payment arithmetic is inconsistent in the observed population. No revenue, tender, cash, discount, or change formula is approved.

## Purchase evidence

- There are 811 purchase headers and 13,555 details; all observed amounts are positive and 257 are fractional. No explicit purchase-unit field is proven.
- `bill_date` and `insert_date` are both populated in the source but represent different date candidates. A report must expose which date basis it uses.
- `SUM(amount * buy_price)` is within 0.01 for 742/811 headers and outside for 69, with a maximum difference of 1,027. This is a diagnostic, not an approved total formula.
- Purchase returns contain 3 headers and 61 details. Candidate product, supplier, store, actor, and internal header/detail joins match, but posting and financial reversal semantics remain unresolved.

## Inventory and expiry evidence

- `Product_Amount` is a 9,692-row snapshot candidate. It has 241 null expiry values. It must not be presented as a historical as-of balance without a timestamp and baseline decision.
- Change/update sources are populated but do not prove a complete, replayable movement ledger. Start-stock and store-transfer structures are empty in this restore.
- `Shortcoming` has 6,433 exact rows; the inventory profiler found 2,450 product matches and 3,983 unmatched product candidates, with no vendor matches among 4,849 non-null vendor candidates. Earlier 6,437 values were stale metadata counts.
- Purchase expiry is null in 644 details; sales expiry is null in 2,479 details. Expiry, FEFO, batch, and unit conversions require pharmacy-owner decisions.

## Customers, actors, and financial boundary

- Customer reports must distinguish 25 registered identities from walk-in/sentinel sale attribution. Customer source money columns are not an approved balance.
- Employee reporting may use authorized actor references and must not expose credentials or infer permission from opaque legacy flags.
- `Gedo_Financial.gf_value` is positive/non-zero in the exact 25,866 rows, but raw type buckets have no verified direction/codebook. Sales references match 24,616/24,656 headers; purchases match 1/811; returns match 1,183/1,183 sales-return and 3/3 purchase-return headers. Three purchase-return IDs overlap the Sales family.
- `gf_id` is not a global report ownership key: 254 of 25,855 distinct matched IDs are referenced by multiple source families. Reports must consume classified CashFinancial facts only.

## Evidence classes

| Class | Meaning | Allowed report behavior |
|---|---|---|
| `VERIFIED` | Exact aggregate or exact structural/reference observation | Show as source evidence with provenance and scope |
| `INFERRED` | Reasonable candidate relationship, not source-enforced | Show only as diagnostic and label it |
| `UNKNOWN` | Meaning, lifecycle, direction, or codebook not established | Do not turn into a KPI or posting |
| `BLOCKED` | A legacy-source metric depends on unresolved evidence/owner decision | Keep that legacy metric unavailable; modern contracts may report independently verified facts |
