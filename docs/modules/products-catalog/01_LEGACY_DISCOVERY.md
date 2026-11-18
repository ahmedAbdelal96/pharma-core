# Products and Catalog Legacy Discovery

| Field | Value |
|---|---|
| Status | REVIEWED — READY FOR OWNER REVIEW |
| Evidence date | 2026-11-17 |
| Source | Dated isolated SQL Server restore represented by the repository legacy inventory and safe aggregates |
| Classification | `VERIFIED` describes schema/observed counts; `INFERRED` is a working interpretation; `UNKNOWN` requires application or owner evidence; `PROPOSED` is target design |
| No-go boundary | No runtime SQL Server connection, raw record publication, or production import |

## Evidence rules

The legacy database has 113 user tables, 87 primary-key constraints, and zero declared foreign keys. The candidate joins in [`legacy-relationships.md`](../../database/legacy-relationships.md) are read-only evidence, not source constraints. Column names establish a schema fact; they do not establish the business meaning of a flag, code, unit, price, or lifecycle value.

The exact source-table inventory remains centralized in [`legacy-schema-inventory.md`](../../database/legacy-schema-inventory.md). This study summarizes only the Products/Catalog slice and links back to that authority.

## In-scope source inventory

| Source table | Rows | Verified schema evidence | Candidate disposition | Operational meaning |
|---|---:|---|---|---|
| `Products` | 33,551 | `product_id` PK; Arabic/English names; scientific name; code fields; `company_id`, `site_id`, `group_id`, `pd_id`; unit-like and price-like fields; active/deleted/flags | ProductsCatalog transform | Product master shape is verified; each flag, code, unit, and price meaning remains partly UNKNOWN |
| `Product_units` | 47 | `unit_id` PK; code; Arabic/English names; deleted/date/actor | ProductsCatalog reference candidate | Unit vocabulary is verified; whether it is global, product-specific, or display-only is UNKNOWN |
| `Product_groups` | 250 | `group_id` PK; code; Arabic/English names; deleted/date/actor | ProductsCatalog reference candidate | Group reference is verified; category/therapeutic meaning is UNKNOWN |
| `Product_description` | 412 | `pd_id` PK; code; Arabic/English names; deleted/date/actor | ProductsCatalog reference candidate | Description reference is verified; it is not assumed to be a long-form product description |
| `Product_Dose` | 13 | `dose_id` PK; code; Arabic/English names; deleted/date/actor | ProductsCatalog reference candidate | Dose vocabulary is verified; dosage/form semantics and product links are UNKNOWN |
| `Product_Vendor` | 6,092 | Composite PK includes `PV_id`, `product_id`, `vendor_id`; supplier code and money/discount fields | ProductsCatalog association input; Purchases owns supplier business | Product/supplier join is verified by exact candidate join; price effective history is UNKNOWN |
| `Product_Amount` | 9,692 | Composite PK `store_id`, `product_id`, `counter_id`; quantity, supplier, prices, expiry, actors, update flags | Inventory-owned stock source; Products validates identity | Product/store join is verified; `counter_id`, price authority, batch and expiry meaning are UNKNOWN |
| `Product_amount_Change` | 55,465 | Product/store/counter, old/new quantity, expiry, price, supplier, type, actor/date | Inventory-owned history candidate | Quantity-change record shape is verified; whether it is complete movement history is UNKNOWN |
| `Product_amount_update` | 689 | Product/store/counter, old/new quantity/expiry, price, supplier, product unit, note, actor/date | Inventory-owned correction/history candidate | Update shape is verified; operational lifecycle is UNKNOWN |
| `Product_amount_reg_update` | 2,996 | Similar quantity/expiry/price fields plus `paru_id`, store date, unit, notes | Inventory-owned correction/history candidate | Registration/update meaning is UNKNOWN; do not merge with the other change tables by name |
| `Product_Changes` | 4,993 | Product, old/new prices, old/new unit ratios, class, actor/date | ProductsCatalog history candidate | Catalog-change shape is verified; whether it is complete price/unit history is UNKNOWN |
| `Product_price_change` | 0 | Product/store/counter, old/new buy/tax price, amount, unit, actor/date | ProductsCatalog/Inventory deferred history | Zero-row structure is verified; runtime use is UNKNOWN |
| `Product_online_Changes` | 0 | Product, old/new prices/ratios, class, actor/date | LegacyImport + ProductsCatalog deferred history | Online synchronization meaning is UNKNOWN |
| `Products_online` | 0 | Product-like copy with names, codes, company/site, unit/price fields | LegacyImport + ProductsCatalog deferred copy | Zero-row copy/sync structure; not a second product master without proof |
| `Companys` | 1,221 | `company_id` PK; code, Arabic/English names, contacts, active/deleted | Purchases/ProductsCatalog shared source; separate target ownership pending | Company/manufacturer/distributor role is UNKNOWN; never equate it with `Vendor` by name |
| `Vendor` | 161 | `vendor_id` PK; code/names/contact; company code; balance-like money; active/deleted; contact-role text | Purchases-owned supplier source | Supplier identity is verified; distributor/company/employee contact semantics are UNKNOWN |
| `barcode_temp` | 2 | Denormalized multi-slot barcode/name/code/expiry/price print buffer | SystemSettings/LegacyImport evidence | Temporary print staging is inferred from shape and existing settings study; not catalog master data |
| `Sites` | 1 | `site_id` PK; code/names; `site_major`; active/deleted | ProductsCatalog + Platform candidate | Location/classification relationship is UNKNOWN; not assumed to be a branch |
| `Shortcoming` | 6,437 | Product/vendor/store/amount/notes/class/general/actor/date | Inventory-owned shortage source | Product key matching is partial and vendor matching is orphaned in the documented join |
| `Purchase_details` | 13,555 | Product/counter/expiry/amount/bonus/prices/tax/returns/actors | Purchases-owned historical lines | Product reference join is complete for observed non-null keys; transaction snapshot meaning is preserved |
| `Sales_details` | 39,768 | Product/counter/expiry/amount/sale unit/prices/discount/total/returns/actors | Sales-owned historical lines | Product reference join is complete for 39,747 observed candidate rows; remaining row/line reconciliation is required |
| `Back_Sales_details` | 1,388 | Return header/sale/product/detail keys, return amount/unit/price/discount, expiry, actor/date | Sales-owned historical return lines | Schema supports a return-detail candidate; parent and original-line linkage must be quantified before posting effects |
| `Sale_classes` | 2 | Class ID/code/name/actor/date | Sales candidate reference, deferred | Usage is not evidenced; do not map to product groups, legal classes, or pricing tiers |

`Product_Unit` and `Product_Company` are not exact table names in the inventory. The verified names are `Product_units` and the `Products.company_id`→`Companys.company_id` candidate; no separate `Product_Company` table is evidenced.

## Products column facts versus meaning

| Schema fact | Observed evidence | Safe interpretation | Not yet safe to claim |
|---|---|---|---|
| `product_id` | Decimal PK on `Products` | Stable legacy source identifier | New PostgreSQL identity or a merge key across databases |
| `product_code`, `product_fast_code`, `product_int_code`, `product_int_code1..14` | Multiple varchar code fields; profiler reports duplicate excess for `product_fast_code`, `product_int_code`, and code slots; code slots 5..14 are null for all 33,551 rows | Preserve each raw field with provenance; profile blank/duplicate/nonblank separately | Which code is internal, fast lookup, manufacturer, barcode, or unique |
| `product_print_barcode` | Non-null `int`; no duplicate excess reported by the profiler | Preserve as a source field and investigate its use | That it is the sale barcode or that numeric uniqueness is a business invariant |
| `product_name_ar`, `product_name_en`, `product_scientific_name` | Arabic/English/name fields; names have indexes | Searchable names and scientific-name candidate | That scientific name is a normalized active ingredient or that names identify a product uniquely |
| `company_id`, `group_id`, `pd_id`, `site_id` | Nullable decimal references by name/type | Candidate references requiring mapping | Manufacturer, category, description, location, or branch semantics |
| `product_unit1..3`, `product_unit1_2`, `product_unit1_3`, `product_sale_unit` | Nullable decimal fields with unit-like names | Preserve raw numeric values and investigate against `Product_units` and transaction fields | Box/strip/tablet ratios, base unit, sale unit, or allowed fractions |
| `sell_price`, `buy_price`, `tax_price`, unit-specific sell prices, discounts | SQL Server `money`, decimal, and float fields | Catalog commercial inputs and source snapshots | Current authoritative sale price, tax law, discount precedence, or valuation method |
| `active`, `deleted`, `product_has_expire`, `product_drug`, `product_made`, `product_minus`, `amount_zero` | One-character/integer flags with defaults and mixed nullability | Preserve raw flags and audit values | Active/deleted lifecycle, expiry eligibility, controlled medicine status, or negative-stock permission |
| `insert_date`, `up_date`, actor IDs, `notes` | Audit-like fields; many update/notes values are null | Preserve source audit evidence where populated | A complete product history or an authoritative last-write record |

## Verified candidate relationships and quality findings

- `Product_Amount.product_id`→`Products.product_id`: 9,692 child keys, 9,692 matched, 0 orphan in the documented join.
- `Product_Amount.store_id`→`Stores.store_id`: 9,692 matched, 0 orphan; this supports an Inventory relationship, not Products ownership of store balances.
- `Product_Vendor.product_id`→`Products.product_id` and `vendor_id`→`Vendor.vendor_id`: 6,092/6,092 matched for both candidate joins.
- `Purchase_details.product_id`→`Products.product_id`: 13,555/13,555 matched.
- `Sales_details.product_id`→`Products.product_id`: 39,747/39,747 matched in the recorded candidate set; reconcile the difference from the 39,768 table count.
- `Shortcoming.product_id` matched only 2,450 of 6,433 non-null candidate keys; 3,983 are orphan candidates. `Shortcoming.vendor_id` had 4,849 candidate keys and 0 matches to `Vendor` in the recorded join.
- `Products` has missing values in update/audit/optional code fields. The profiler reports duplicate excess in code-like fields; it does not by itself prove barcode collisions or distinguish blank from repeated nonblank values.
- `Product_Amount.exp_date` is null for 241 rows; `Purchase_details.exp_date` is null for 644; `Sales_details.exp_date` is null for 2,479. This is evidence for a nullable source field, not permission to infer non-expiring products.
- SQL Server `float` and `money` are observed storage types. PostgreSQL target precision, rounding, currency, and valuation remain decisions.

## Investigation limits and next evidence

The existing dated restore evidence is sufficient to establish the source boundary and safe candidate relationships. It is not sufficient to decode operational semantics. Before implementation, a read-only targeted profile must produce only aggregate evidence for:

1. nonblank/blank/duplicate counts for every product code and barcode candidate;
2. distinct values and cross-products for `product_unit*`, `product_sale_unit`, transaction `sale_unit`, `counter_id`, and `Product_units.unit_id`;
3. distribution and precision of quantities, unit changes, prices, discounts, and expiry dates;
4. usage of `company_id`, `group_id`, `pd_id`, `site_id`, `product_drug`, `product_has_expire`, and active/deleted flags in product and transaction populations;
5. `Back_Sales_details` parent/detail joins and `Sale_classes` consumers;
6. duplicate product candidates by names/codes without auto-merging any records.

Until those aggregates and owner decisions exist, the target must preserve raw values and keep conversion, uniqueness, and lifecycle decisions open.

## Inventory cross-study delta

The Inventory investigation adds verified cross-table facts without upgrading their meaning: `Product_Amount.amount` is `decimal(18,3)`; change/update and transaction quantities commonly use `float`; `Sales_details` exposes `sale_unit` and `sale_unit_change`; sales returns expose `back_unit` and `back_unit_change`; opening/transfer structures expose `unit_id`/`unit_change` but contain zero rows; and the documented `Purchase_details` schema has no explicit unit column. `counter_id` appears across these structures but remains an opaque legacy dimension, not a Products packaging or batch definition.

The safe Products conclusion is unchanged and more specific: ProductsCatalog owns the unit vocabulary and approved product-specific packaging definition, while Inventory owns stock quantity and conversion validation at posting. Products must not maintain a second stock or conversion authority. A future target cannot enable a conversion until the Inventory aggregate profile and pharmacy owner decision establish source/target units, exact factor, precision, rounding, and effective validity.

## Suppliers/Purchases profile delta — 2026-11-18

The isolated Suppliers/Purchases profile confirmed that every non-null `Products.company_id` candidate (33,551 rows) matches `Companys.company_id`, while `Product_Vendor.vendor_id` matches `Vendor.vendor_id` for all 6,092 associations. This strengthens source-key coverage but does not prove that `Companys` and `Vendor` are the same role. Products must expose company/manufacturer identity separately from the Purchases supplier contract until owner review.

The profile also found no explicit purchase-unit column in `Purchase_details`; `amount` is fractional in 257/13,555 rows and `bouns` is positive in only one row. Products must provide approved unit/conversion evidence before Purchases can submit normalized stock intent to Inventory. No product-unit ratio may be inferred from field names alone.

The Sales/POS profile adds 39,747 exact sale detail rows with 89 fractional `amount` values, multiple raw `sale_unit` buckets, and 18 distinct `counter_id` values. These fields are transaction evidence only; they do not establish a product packaging ratio, barcode authority, batch identity, or permission to sell fractions. Product identifiers remain candidate resolution inputs until duplicate and scope decisions are approved.
