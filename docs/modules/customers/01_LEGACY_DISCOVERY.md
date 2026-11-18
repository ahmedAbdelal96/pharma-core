# Customers — Legacy Discovery and Aggregate Evidence

| Field | Value |
|---|---|
| Status | REVIEWED — evidence-backed, implementation blocked |
| Evidence date | 2026-11-18 |
| Analysis source | `PharmaCoreLegacyAnalysis_20261117`, isolated LocalDB, `ONLINE`, `READ_ONLY=True` |
| Query definition | [`scripts/profile-legacy-customers.sql`](../../../scripts/profile-legacy-customers.sql) |
| Safety boundary | Aggregate-only output; no names, phones, addresses, notes, account values, credentials, or invoice content were exported. |

## 1. Corrected source names and exact counts

The existing Customers brief incorrectly named `Customer_class` and `Customer_Contract`. The verified source names are listed exactly as they appear in the inventory:

| Source table | Metadata count | Exact `COUNT_BIG(*)` | Classification and decision |
|---|---:|---:|---|
| `Customer` | 25 | 25 | VERIFIED customer master shape; preserve all source IDs and fields. |
| `Customer_Class` | 2 | 2 | VERIFIED classification structure; usage semantics UNKNOWN. |
| `Customer_Area` | 1 | 1 | VERIFIED area structure; location/business meaning UNKNOWN. |
| `customer_contracts` | 0 | 0 | VERIFIED empty contract structure; no active contract capability is evidenced by rows. |
| `Gedo_customers` | 78 | 78 | VERIFIED customer-linked financial/history candidate; posting meaning UNKNOWN. |
| `Gedo_Financial` | 25,877 | 25,866 | Metadata is stale by 11 rows; exact profile count is the migration evidence for this restore. |
| `Account_Tree` | 114 | 114 | VERIFIED account structure; no customer balance authority inferred. |
| `Sales_header` | 24,667 | 24,656 | Metadata is stale by 11 rows; exact Sales profile governs historical counts. |
| `Sales_details` | 39,768 | 39,747 | Metadata is stale by 21 rows; exact Sales profile found no orphan details. |
| `Back_sales_header` | 1,183 | 1,183 | VERIFIED non-zero return-header history. |

Related structures are empty in this restore: `Branches_customer`, `Branches_sales_header`, `Branches_purchase_header`, `Gedo_installment`, `installment`, `installment_state`, `Tuning_accounts`, `Cash_disk_close`, `Branches_Cash_disk_close`, and `Checks` are all zero rows. `Cash_depots` has 5 rows, but no customer ownership or payment semantics are inferred.

The database declares zero foreign keys. Every relationship below is an aggregate candidate join, not database-enforced truth.

## 2. Schema and key evidence

- `Customer.customer_id` is a non-null decimal primary key candidate: 25 rows, 25 distinct, no null/zero/negative values.
- `Customer.customer_code` is nonblank on all 25 rows, with 25 distinct values and zero duplicate groups. This is a source identifier candidate, not automatically a global target uniqueness rule.
- `Gedo_customers.gc_id` is non-null and unique across 78 rows.
- `Customer_Class.customer_class_id`, `Customer_Area.area_id`, and `customer_contracts.contract_id` are non-null primary-key-shaped columns. The latter has zero rows.
- The target must preserve `(source_system, source_table, source_id)` mappings. A legacy decimal ID is not reused as the target primary key without an explicit identity decision.

## 3. Identity and privacy-safe quality findings

| Evidence | Result | Classification and decision |
|---|---:|---|
| Arabic name completeness | 25/25 present | VERIFIED source coverage; not proof of uniqueness. |
| English name completeness | 0/25 present | VERIFIED absence; preserve null/blank, do not translate or invent. |
| Mobile completeness | 3 nonblank, 22 blank | VERIFIED aggregate only; no phone value is exported. |
| Telephone completeness | 2 nonblank, 23 blank | VERIFIED aggregate only; no value is exported. |
| Address completeness | 0/25 present | VERIFIED absence; no target address default is allowed. |
| Duplicate nonblank customer codes | 0 groups / 0 excess | VERIFIED candidate quality. |
| Duplicate nonblank mobiles | 0 groups / 0 excess | VERIFIED candidate quality only; not an identity proof. |
| Duplicate nonblank telephones | 0 groups / 0 excess | VERIFIED candidate quality only; not an identity proof. |
| Insurance-like code | 0/25 nonblank | VERIFIED no populated evidence in this restore; do not build insurance workflow from the column alone. |

No automatic merge is justified. Name, phone, mobile, address, and code remain duplicate-review signals, not deterministic identity keys.

## 4. Lifecycle, classifications, and contract references

- `Customer.active`: all 25 rows are in the observed zero-like bucket; operational active/inactive meaning is UNKNOWN.
- `Customer.deleted`: 23 rows are zero-like and 2 are one-like; this is raw lifecycle evidence, not permission to delete or hide history.
- All 25 customers have nonzero `customer_class_id` and nonzero `area_id`; all 25 match the 2-row `Customer_Class` and 1-row `Customer_Area` tables.
- Both Customer_Class rows have Arabic and English labels and insert dates. The one Customer_Area row has code and Arabic label, but its English label is blank; preserve that absence and do not translate it.
- All 25 `contract_id` values are zero-like; `customer_contracts` is empty, so there is no populated customer-to-contract relationship to migrate.
- `Customer.customer_pay_type` is non-null and has one distinct value; its meaning is UNKNOWN.
- `sell_price_buy` has two nonblank raw buckets; `customer_disc_local` is nonzero in 3 rows with a maximum aggregate range of 20, while `customer_disc_import` is zero for all rows. These are commercial snapshots, not approved discount rules.

## 5. Monetary and financial-reference evidence

The profiler reports distributions only, never individual customer rows:

- `customer_max_money`: nonzero and nonnegative across all 25 rows, range `500` to `10,000,000`.
- `customer_current_money`: 6 zero, 3 negative, 16 positive; range `-208` to `6,473.10`; 2 fractional values.
- `customer_start_money`: zero for all 25 rows.
- `customer_rate_pay`: value distribution is one nonzero bucket, range `100` to `100`.
- `Gedo_customers.gc_for_him`, `gc_for_me`, and `total` contain zero, negative, and fractional distributions. `total` ranges from `-375` to `6,473.10`.
- `Gedo_Financial.gf_value` is non-null, positive, and nonzero for all exact 25,866 rows; type fields have 3, 5, and 6 distinct buckets. No codebook or posting direction is verified.
- `Account_Tree.account_start_money` is zero for all 114 rows in this restore.

These values do not prove opening balance, current debt, credit limit, payment eligibility, refund, or ledger meaning. Customers must not maintain an independently editable balance.

## 6. Candidate relationships

| Child | Parent | Observed coverage | Safe conclusion |
|---|---|---:|---|
| `Customer.customer_class_id` | `Customer_Class.customer_class_id` | 25/25 | Preserve candidate classification reference; meaning remains UNKNOWN. |
| `Customer.area_id` | `Customer_Area.area_id` | 25/25 | Preserve candidate area reference; not a branch/territory rule. |
| `Customer.contract_id` | `customer_contracts.contract_id` | 0 nonzero source refs; parent table 0 | No populated contract mapping exists in this restore. |
| `Gedo_customers.customer_id` | `Customer.customer_id` | 78/78 | Strong source-key coverage; does not prove financial semantics. |
| `Gedo_customers.gf_id` text | `Gedo_Financial.gf_id` text comparison | 78/78 | Candidate financial reference coverage; type/amount meaning UNKNOWN. |
| `Gedo_Financial.gf_from_id` | `Customer.customer_id` | 1,248/25,866 | Candidate ID overlap only; `gf_from_type` is not decoded. |
| `Gedo_Financial.gf_to_id` | `Customer.customer_id` | 24,671/25,866 | Candidate ID overlap only; `gf_to_type` is not decoded. |

The `Gedo_customers` text `gf_id` values are digits-only candidates in all 78 rows. This is a format observation, not a validated accounting relationship beyond the exact string match count.

## 7. Sales and return history

- Exact Sales history has 24,656 headers: 24,616 raw `customer_id=0` walk-in/sentinel candidates and 40 headers matching a Customer row. There are no null or unmatched nonzero customer references.
- Those 40 registered-customer headers contain 73 detail rows; the 24,616 walk-in/sentinel headers contain 39,674 detail rows.
- `customer_disc_per` and `major_customer_part` are zero for all sale headers in both attribution populations; this does not decode historical pricing or credit behavior.
- Exact return history has 1,183 `Back_sales_header` rows, all with raw `customer_id=0`; none matches `Customer`.
- Registered-customer sales have insertion actor/date populated but update actor/date missing on all 40 rows; this is historical audit evidence, not a reason to invent update actors.

## 8. Evidence limits

The profile establishes schema, counts, key coverage, data-quality categories, and candidate references. It does not establish application behavior for `active`, `deleted`, `customer_pay_type`, `customer_current_money`, `customer_max_money`, `customer_rate_pay`, discounts, contracts, insurance, `Gedo_customers`, or financial type fields. Those remain explicit owner decisions.
