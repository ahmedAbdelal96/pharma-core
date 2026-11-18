# CashFinancial — Legacy Discovery and Exact Aggregate Profile

| Field | Value |
|---|---|
| Status | REVIEWED — evidence-backed, implementation blocked |
| Evidence date | 2026-11-18 |
| Analysis source | `PharmaCoreLegacyAnalysis_20261117`, `(localdb)\MSSQLLocalDB` |
| Restore/source | Approved `stock` backup, set `FILE=2`; original `.bak` unchanged |
| Profiler | [`scripts/profile-legacy-cash-financial.sql`](../../../scripts/profile-legacy-cash-financial.sql) |

## Safety and provenance

The analysis connection was verified against the LocalDB instance, the exact database name, `ONLINE`, and `READ_ONLY`. The profiler refuses another database, a non-LocalDB instance, or a writable target. It selects counts, distributions, date ranges, candidate-reference coverage, and arithmetic diagnostics only. It does not select source names, notes, addresses, account numbers, cheque numbers, contact values, credentials, or individual financial records.

The inventory metadata was generated from an older restore snapshot and reports `Gedo_Financial=25,877`. The exact `COUNT_BIG(*)` profile on the current approved restore reports **25,866**. The exact profile is the migration baseline; the 11-row discrepancy is retained as historical evidence and must not be silently corrected in the inventory.

## Exact source counts

| Table | Exact rows | Role in this study | Evidence classification |
|---|---:|---|---|
| `Gedo_Financial` | 25,866 | Financial-reference/event-shaped source | Structure VERIFIED; accounting meaning UNKNOWN |
| `Gedo_customers` | 78 | Customer financial-history candidate | Join VERIFIED; direction/meaning UNKNOWN |
| `Gedo_Vendors` | 833 | Supplier financial-history candidate | Vendor join VERIFIED; direction/meaning UNKNOWN |
| `Account_Tree` | 114 | Account hierarchy candidate | Structure VERIFIED; chart-of-accounts meaning UNKNOWN |
| `Cash_depots` | 5 | Cash/bank-location candidate | Structure VERIFIED; physical drawer meaning UNKNOWN |
| `Co_bank` | 2 | Bank master candidate | Structure VERIFIED; role/links UNKNOWN |
| `Cash_disk_close` | 0 | Cash-session/close candidate | Empty structure; operational history absent |
| `Branches_Cash_disk_close` | 0 | Branch cash-close candidate | Empty structure; branch behavior absent |
| `Checks` | 0 | Cheque candidate | Empty structure; no cheque history |
| `Tuning_accounts` | 0 | Manual account adjustment candidate | Empty structure; no adjustment history |
| `Tuning_accounts_reason` | 6 | Adjustment reason master candidate | Rows exist; usage/meaning UNKNOWN |
| `Gedo_employee` | 0 | Employee financial-history candidate | Empty structure |
| `Employee_cash_advance` | 0 | Employee cash advance candidate | Empty structure |
| `Gedo_installment` | 0 | Installment history candidate | Empty structure |
| `installment` | 0 | Installment master candidate | Empty structure |
| `installment_state` | 0 | Installment payment-state candidate | Empty structure |
| `Sales_header` | 24,656 | Commercial sale header | Exact count; posting meaning UNKNOWN |
| `Sales_details` | 39,747 | Commercial sale lines | Exact count; payment meaning UNKNOWN |
| `Back_sales_header` | 1,183 | Sales-return header | Exact count; refund effect UNKNOWN |
| `Back_Sales_details` | 1,388 | Sales-return lines | Exact count; refund effect UNKNOWN |
| `Purchase_header` | 811 | Purchase document header | Exact count; payable/payment meaning UNKNOWN |
| `Purchase_details` | 13,555 | Purchase lines | Exact count; posting meaning UNKNOWN |
| `Back_purchase_header` | 3 | Purchase-return header | Exact count; settlement effect UNKNOWN |
| `Back_purchase_details` | 61 | Purchase-return lines | Exact count; settlement effect UNKNOWN |
| `Customer` | 25 | Customer identity and snapshots | Identity VERIFIED; balance meaning UNKNOWN |
| `Vendor` | 161 | Supplier identity and snapshots | Supplier join VERIFIED; balance meaning UNKNOWN |

No declared foreign keys were found. All relationships in this package are aggregate candidate joins, not source-enforced constraints.

## Investigated financial columns

`Gedo_Financial`: `gf_id`, `gf_code`, `gf_gedo_type`, `gf_value`, `gf_from_type`, `gf_from_id`, `gf_to_type`, `gf_to_id`, `gf_form_type`, `gf_actual_cashier`, `gf_computer`, `insert_uid`, `insert_date`, `update_uid`, `update_date` (plus `gf_notes`, retained in the source inventory but never exported).

Related fields were profiled in `Gedo_customers`, `Gedo_Vendors`, `Customer`, `Vendor`, `Account_Tree`, `Cash_depots`, `Co_bank`, Sales/Purchases headers and return headers, including `gf_id`, total/amount snapshots, `bill_cash`, `network_money`, `money_change`, actor/date fields, and raw status/type fields. Field names were not treated as business definitions.

## Safe query inventory

The reusable profiler executes: provenance guards; exact row counts; null and uniqueness distributions; signs/zero/fractional money shape; min/max and aggregate amount diagnostics; date coverage; raw type buckets and type combinations; candidate endpoint overlap; customer/supplier history links; account parent candidates; cash-depot/bank coverage; document financial-reference coverage/cardinality; amount/date candidate reconciliation; payment-shaped field distributions; and actor coverage. It ends with an explicit `profile_completed` marker.

## Limitations

The legacy executable was not available for this study. The database contains no declared foreign keys and no verified codebook for the integer/character types. Aggregate matching can establish coverage and anomalies, but cannot prove whether a row is a payment, customer debt, supplier payable, transfer, adjustment, journal entry, or report snapshot. Those meanings remain owner decisions and migration gates.
