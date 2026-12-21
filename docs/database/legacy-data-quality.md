# Legacy Data-Quality Findings

Only safe aggregates are recorded here. Password, token, identity, customer, supplier, and financial values were not selected or written to the repository.

Exact aggregate profilers supersede stale SQL Server metadata row counts. The 2026-11-18 Inventory profiler verified `Sales_header=24,656`, `Sales_details=39,747`, `Shortcoming=6,433`, and `Gedo_Financial=25,866`; earlier metadata values are retained only as historical analyzer observations, not migration totals.

The isolated R5 refresh harness reads the backup's two dated sets with `Shortcoming=6,431` at position 1 and `Shortcoming=6,433` at position 2. The later set matches the 2026-11-18 aggregate profile. Preserve both populations; the two-row change is snapshot chronology, not a parser or target omission.

## Profiled tables

| table_name | row_count | columns_with_nulls | candidate_columns_with_duplicate_excess |
| --- | --- | --- | --- |
| co_inf | 1 | auto_unsaved=1 |  |
| Companys | 1221 | mobile=925 |  |
| Employee | 5 | insert_uid=4, emp_del_vendor=5, emp_del_product=5 |  |
| EMP_CONTROL | 5 | G31=1 |  |
| user_login | 2065 | end_time=494 |  |
| Jobs | 8 | update_date=6, update_uid=6 |  |
| Products | 33551 | up_date=4940, up_uid=10787, notes=27376, product_int_code1=4719, product_int_code2=4719, product_int_code3=4719, product_int_code4=4719, product_int_code5=33551, product_int_code6=33551, product_int_code7=33551, product_int_code8=33551, product_int_code9=33551, product_int_code10=33551, product_int_code11=33551, product_int_code12=33551, product_int_code13=33551, product_int_code14=33551 | product_fast_code=33122, product_int_code=13026, product_print_barcode=0, product_int_code1=27184, product_int_code2=28491, product_int_code3=28705, product_int_code4=28771 |
| Product_Amount | 9692 | exp_date=241, update_uid=1063, update_date=1063, Product_update_date=8257 |  |
| Product_Vendor | 6092 | PV_code=6092 |  |
| Product_description | 412 |  |  |
| Product_groups | 250 |  |  |
| Product_units | 47 |  |  |
| Vendor | 161 | vendor_code=15, vendor_name_ar=15, vendor_name_en=15, tel=15, mobile=15, address=15, company_code=15, insert_uid=15, update_uid=151, update_date=151, emp_tel=15, emp_tel_details=15, emp_area_manegar=15, emp_area_manegar_details=15, emp_deliv=15, emp_deliv_details=15, emp_get_money=15, emp_get_money_details=15, ven_notes=15, ven_return=15 | company_code=145 |
| Gedo_Vendors | 833 |  |  |
| Purchase_header | 811 | update_uid=810, man_back_details=811, customer_id=811 | bill_number=1 |
| Purchase_details | 13555 | exp_date=644, update_uid=13532 |  |
| Sales_header | 24656 | bill_number=24616, bill_date=24656, update_uid=23512, update_date=23512, cust_name=24656, ticket_name=24616, ticket_id=24616, ticket_num=24616 | bill_number=39 |
| Sales_details | 39747 | exp_date=2479, back_unit=38371, back_gf_id=38371, update_uid=38371, update_date=38371 |  |
| Shortcoming | 6433 | update_uid=5899, vendor_id=1584 |  |
| Stores | 2 | store_name_en=2 |  |
| Customer | 25 | update_uid=17, update_date=19 | customer_insurance_code=24 |
| Customer_Class | 2 | insert_uid=2 |  |
| Gedo_Financial | 25866 | gf_code=25866, update_uid=25866 |  |
| Account_Tree | 114 | account_name_en=114, update_uid=102 |  |

## Evidence-backed findings

- VERIFIED: the `Employee` table contains non-empty legacy password-field values. No value was read into the output, and none may be copied into the new authentication system.
- VERIFIED: legacy employee permission columns are many opaque one-character flags; their meanings are not a safe basis for the new permission catalog without application/code review.
- VERIFIED: the analyzed `Employee` rows have five populated `emp_id` values, Arabic and English name fields, and all `active` and `deleted` values are `0`. The target `employees.is_active` default of `true` is for newly authored PostgreSQL records only and must never be used as an import default.
- VERIFIED: the company/profile source has one row; `tel` and `address` are non-null but blank, while `com_name_en`, `owner`, and `manegar` are missing. These states must not be collapsed into invented defaults.
- VERIFIED: the isolated aggregate profile observed `s_print_type='0'`, `s_cust='1'`, `s_emp='1'`, `p_bar_name='1'`, `p_bar_tel='1'`, `bar_type='1'`, `bar_size='0'`, `no_decimal='1'`, `no_exp='1'`, `mini_money=9.0000`, and `auto_unsaved=NULL`; these are source values, not decoded meanings.
- VERIFIED: product rows contain missing barcode-like values and mixed active/deleted flags; barcode identity and deletion semantics need explicit mapping rules.
- VERIFIED: sales history includes a large default/sentinel customer value and many rows without a date; customer and reporting reconciliation must not assume every header is complete.
- INFERRED: legacy numeric `float` and SQL Server `money` fields require decimal/precision decisions in PostgreSQL; do not port their storage types blindly.
- UNKNOWN: whether rows marked deleted are historical records, soft-deleted operational records, or both; preserve source evidence only through an approved import policy.

## Suppliers/Purchases profile — 2026-11-18

The reusable aggregate profile [`scripts/profile-legacy-suppliers-purchases.sql`](../../scripts/profile-legacy-suppliers-purchases.sql) ran against the isolated, read-only database `PharmaCoreLegacyAnalysis_20261117` restored from backup set `FILE=2`. It recorded no source values or private contact/financial content.

- VERIFIED: `Vendor` 161, `Companys` 1,221, `Product_Vendor` 6,092, `Gedo_Vendors` 833, `Purchase_header` 811, `Purchase_details` 13,555, `Back_purchase_header` 3, `Back_purchase_details` 61, `Order_header`/`Order_details` 0/0, `Temp_Purchase_header`/`Temp_Purchase_details` 3/79, `Products` 33,551, `Product_Amount` 9,692, `Stores` 2, `Employee` 5, and `Gedo_Financial` 25,866 exact (25,877 stale metadata).
- VERIFIED: the restored database declares zero foreign keys. `Purchase_details` has 13,555 rows but only 239 distinct `details_id` values; its composite source identity includes `purchase_id`. `Back_purchase_details` has 61 rows and 45 distinct `details_id` values; its composite source identity includes `back_purchase_id`.
- VERIFIED: `Purchase_header.bill_number` is non-blank in all 811 rows, with 810 distinct values and one duplicate excess row; it is not a global unique key without business scope.
- VERIFIED: all 13,555 `Purchase_details.amount` values are positive; 257 are fractional, range `0.16`–`527`. `bouns` is zero in 13,554 rows and positive once, maximum `10`. No explicit purchase-unit column exists in the verified detail schema.
- VERIFIED: `Purchase_details.exp_date` is null in 644 rows; non-null values are midnight timestamps in the observed range `2025-03-01`–`2082-06-01`. Return detail expiry is populated for all 61 rows and also midnight.
- VERIFIED: the simple diagnostic `SUM(amount * buy_price)` is within `0.01` of the purchase header total for 742/811 headers and outside it for 69, maximum difference `1,027`; this is not an approved formula.
- VERIFIED: the purchase discrepancy bucket diagnostic found all 15 non-zero-`bill_other_expenses` headers outside the simple formula (maximum `1,027`), plus 54 zero-expense/class-2/non-return headers outside it (maximum `30.30`); the one class-1 row and one class-2 return row reconcile within `0.01`. This narrows follow-up only and does not approve a formula.
- VERIFIED: all purchase/return product, supplier, store, actor, and internal header/detail candidate joins matched. `Gedo_Vendors.gf_id` matched `Gedo_Financial` for 232/833 rows; `Purchase_header.gf_id` matched for 1/811. These are not accounting semantics.
- UNKNOWN: operational meaning of `class`, `back`, `sell_back`, `bouns`, `counter_id`, `gain_price`, tax-like fields, `gf_id`, and financial type codes. Preserve raw values and require owner decisions.

## Customers and customer accounts profile — 2026-11-18

The reusable aggregate profile [`scripts/profile-legacy-customers.sql`](../../scripts/profile-legacy-customers.sql) ran against `PharmaCoreLegacyAnalysis_20261117` after verifying the database was `ONLINE` and `READ_ONLY=True`. The top inventory table counts remain metadata counts; this profile adds exact `COUNT_BIG(*)` evidence where stale metadata was detected.

- VERIFIED exact source names/counts: `Customer=25`, `Customer_Class=2`, `Customer_Area=1`, `customer_contracts=0`, `Gedo_customers=78`, `Account_Tree=114`, `Gedo_Financial=25,866`, `Sales_header=24,656`, `Sales_details=39,747`, and `Back_sales_header=1,183`. Inventory metadata reports `Gedo_Financial=25,877`, `Sales_header=24,667`, and `Sales_details=39,768`; the differences are stale metadata, not source rows.
- VERIFIED: `Customer.customer_id` and `customer_code` are unique/nonblank across 25 rows; Arabic names are present for all 25, English names are blank for all 25, mobile is nonblank in 3, telephone in 2, and address/insurance code are blank for all 25. Duplicate candidate groups for nonblank code/mobile/telephone are zero in this restore.
- VERIFIED: all Customer class and area candidate references match their 2-row/1-row parents. All customer contract IDs are zero-like, the contract table is empty, and no populated contract capability is evidenced.
- VERIFIED: Customer `active` is zero-like for all rows and `deleted` is one-like for 2/25; operational lifecycle meaning remains UNKNOWN. Customer money fields contain zero, negative, and fractional distributions; these are not approved debt, limit, opening balance, or payment semantics.
- VERIFIED: all 78 `Gedo_customers.customer_id` references match Customer, and all 78 nonblank `Gedo_customers.gf_id` values text-match `Gedo_Financial`. `Gedo_Financial.gf_from_id` and `gf_to_id` overlap Customer IDs, but type fields have no verified codebook and do not prove ledger direction.
- VERIFIED: exact Sales customer attribution is 24,616 raw `customer_id=0` headers and 40 registered-customer headers; exact return attribution is 1,183 raw `customer_id=0` headers. Walk-in/sentinel rows are not fabricated Customer records.
- UNKNOWN: meaning of `customer_pay_type`, `customer_rate_pay`, `customer_disc_*`, `sell_price_buy`, `customer_current_money`, `customer_max_money`, `customer_start_money`, `Gedo_customers.total`, `gf_*_type`, contracts, insurance-like fields, and source lifecycle flags.

## CashFinancial profile — 2026-11-18

The reusable aggregate profile [`scripts/profile-legacy-cash-financial.sql`](../../scripts/profile-legacy-cash-financial.sql) ran against the isolated LocalDB database `PharmaCoreLegacyAnalysis_20261117` after verifying the exact database/server identity and `READ_ONLY`. It emitted 43 aggregate result sets and no source records.

- VERIFIED: exact counts are `Gedo_Financial=25,866`, `Gedo_customers=78`, `Gedo_Vendors=833`, `Account_Tree=114`, `Cash_depots=5`, `Co_bank=2`, `Sales_header=24,656`, `Back_sales_header=1,183`, `Purchase_header=811`, and `Back_purchase_header=3`; the current source declares zero foreign keys.
- VERIFIED: `Gedo_Financial.gf_id` is unique/non-null; all 25,866 `gf_value` values are positive/non-zero; raw combinations are 12, with the dominant `7/10/1/11` combination containing 24,616 rows. No codebook was verified.
- VERIFIED: Sales header financial references match 24,616/24,656; Purchase header references match 1/811; sales-return references match 1,183/1,183; purchase-return references match 3/3. Three purchase-return financial IDs overlap the Sales reference family.
- VERIFIED: 25,855 distinct matched financial IDs were referenced across the profiled families; 254 appeared in multiple families. This blocks global `gf_id` ownership and automatic posting from joins.
- VERIFIED: all 78 customer-history financial text references match; supplier-history financial text references match 222/833. Hypothetical customer/supplier balance formulas produce mixed/non-universal matches and remain unapproved.
- VERIFIED: `Account_Tree` has 114 rows with 113/113 non-zero parent candidates matching an account ID, while `Cash_depots` has 5 rows and 0/5 bank references matching the 2-row `Co_bank` table. This does not prove a chart of accounts or physical drawers.
- VERIFIED: `network_money` is zero across Sales; `money_change` has an extreme outlier; tested cash/total formulas are inconsistent. Payment method and change semantics remain UNKNOWN.

### Phase-zero correction — 2026-11-18

The earlier CashFinancial source-interpretation sentence claiming that all `gf_code` values were present and distinct was incorrect. The authoritative rerun against `PharmaCoreLegacyAnalysis_20261117` found: total rows `25,866`; SQL NULL `25,866`; non-NULL `0`; nonblank `0`; blank non-NULL `0`; distinct nonblank `0`; duplicate excess `0`. The older inventory/data-quality row `gf_code=25866` under null counts was correct; it was not a stale source observation. The field must remain a nullable raw source field and cannot be used as an identity/report key.

The complete type grouping has 12 combinations and sums to exactly 25,866, with no NULL-containing combination. The previously omitted combination is `(gf_gedo_type=4, gf_from_type=2, gf_to_type=15, gf_form_type=18)` with 3 rows.

## Sales/POS profile — 2026-11-18

The reusable aggregate profile [`scripts/profile-legacy-sales-pos.sql`](../../scripts/profile-legacy-sales-pos.sql) ran against the isolated, read-only database `PharmaCoreLegacyAnalysis_20261117` restored from the approved backup. It emitted aggregate diagnostics only; no customer, invoice, payment, or credential values were selected.

- VERIFIED: exact counts are `Sales_header=24,656`, `Sales_details=39,747`, `Back_sales_header=1,183`, and `Back_Sales_details=1,388`. The earlier `sys.partitions` metadata values `24,667` and `39,768` are stale metadata, not source rows.
- VERIFIED: all 39,747 exact sales detail rows match a sales header and a product. There are no null/missing header keys, no orphan details, and no duplicate rows introduced by the candidate joins. The apparent 21-row detail gap is therefore a metadata-count discrepancy.
- VERIFIED: all exact sales headers have `bill_number` and `bill_date` missing, while `insert_date` is populated for all rows (`2025-01-15` through `2026-11-14`). Header `class` contains 24,616 rows with raw value `0` and 40 with raw value `1`; `sale_class` is `0` for all rows. These are preserved as opaque source values.
- VERIFIED: `customer_id` is non-null on all exact headers, but 24,616 rows use raw value `0` and do not match `Customer`; only 40 rows match the 25-row Customer table. Sales must represent this as walk-in/sentinel evidence, never as a fabricated customer.
- VERIFIED: all 24,656 headers match `Stores` by `store_id` and `Employee` by both `cashier_id` and `insert_uid`. All 39,747 header/detail/counter/product keys match `Product_Amount`; this proves a candidate snapshot join only, not a stock deduction history.
- VERIFIED: line amounts are positive and 89 are fractional; `sale_unit` has multiple opaque raw buckets; `counter_id` has 18 distinct values; `exp_date` is null for 2,479 lines. No unit conversion, batch identity, or expiry rule is proven.
- VERIFIED: line discount money and network money are zero throughout the observed sales rows; `money_change` has an extreme maximum and several total/cash values are negative or zero. Simple header/line arithmetic agrees for some populations but fails for others, including 1,144 headers where `total_bill` exceeds summed line totals. No payment or total formula is approved.
- VERIFIED: return rows match return headers, sales headers, products, employees, and financial-reference candidates. The original `(sales_id, details_id)` pair matches all 1,388 return lines, but 12 pair groups are duplicated; `details_id` alone is ambiguous for every return line. No automatic reversal may be inferred.
- UNKNOWN: exact meaning of `class`, `sale_class`, `back`, `sale_unit`, `counter_id`, financial type buckets, shift/drawer/payment structures, receipt fields, and print lifecycle. Preserve raw values and require owner decisions.

## Identity and Employees profile — 2026-11-18

The isolated aggregate-only identity profiler completed through ADO.NET with 18 result sets against `PharmaCoreLegacyAnalysis_20261117` after verifying `ONLINE` and `READ_ONLY`. Exact counts are `Employee=5`, `Jobs=8`, `EMP_CONTROL=5`, `user_login=2,065`, `Employee_daily_time=10`, and zero rows in the profiled employee salary/commission/deduction/absence/work-time auxiliary tables and `Gedo_employee`. `Sales_header=24,656`, `Purchase_header=811`, and `Gedo_Financial=25,866` have 100% candidate actor coverage and matched employee joins.

- VERIFIED: all five raw Employee `active` and `deleted` values are `0`; their target lifecycle meaning is UNKNOWN and must not be defaulted.
- VERIFIED: all five employees have a job match, username presence, and password-field presence; no credential values were selected or stored. English name is present for 4/5; mobile, home telephone, and address are present for 0/5.
- VERIFIED: `EMP_CONTROL` contains 197 columns: one key, 194 non-key `char(1)` fields, and `f26`/`f27` as `char(10)` outliers; five rows match Employee. These fields are evidence only and grant no target permission.
- VERIFIED: `user_login` has 2,065 rows, five actors, 2,065 matched actor references, 1,571 end times, and 494 null end times. It is historical session evidence, not a credential store.
- VERIFIED: the target relationship is `employees.user_account_id -> user_accounts.id`, optional unique one-to-one with `ON DELETE SET NULL`; a job never grants a role and an unknown actor is never mapped to an administrator.
