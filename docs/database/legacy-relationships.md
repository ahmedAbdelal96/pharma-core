# Verified Legacy Entity Relationship Map

The source database has no declared foreign keys. Rows below are evidence-based candidate relationships produced by exact key-name matching and read-only joins; they are not source constraints. A relationship is VERIFIED only when the join semantics are supported by column names, compatible types, and observed matches. Naming-only candidates remain INFERRED.

## Source constraint result

- VERIFIED: 0 foreign-key constraints were declared in the restored database.
- VERIFIED: primary keys exist on the tables listed in the inventory; several tables have no primary key.
- UNKNOWN: application code may enforce additional relationships that are not represented in the backup schema.

## Candidate join evidence

| child_table | child_column | parent_table | parent_column | non_null_child_keys | matched_rows | orphan_rows |
| --- | --- | --- | --- | --- | --- | --- |
| EMP_CONTROL | emp_id | Employee | emp_id | 5 | 5 | 0 |
| user_login | u_id | Employee | emp_id | 2065 | 2065 | 0 |
| Employee | job_id | Jobs | job_id | 5 | 5 | 0 |
| Product_Amount | product_id | Products | product_id | 9692 | 9692 | 0 |
| Product_Amount | store_id | Stores | store_id | 9692 | 9692 | 0 |
| Product_Vendor | product_id | Products | product_id | 6092 | 6092 | 0 |
| Product_Vendor | vendor_id | Vendor | vendor_id | 6092 | 6092 | 0 |
| Purchase_details | purchase_id | Purchase_header | purchase_id | 13555 | 13555 | 0 |
| Purchase_details | product_id | Products | product_id | 13555 | 13555 | 0 |
| Purchase_header | vendor_id | Vendor | vendor_id | 811 | 811 | 0 |
| Purchase_header | store_id | Stores | store_id | 811 | 811 | 0 |
| Purchase_header | insert_uid | Employee | emp_id | 811 | 811 | 0 |
| Sales_details | sales_id | Sales_header | sales_id | 39747 | 39747 | 0 |
| Sales_details | product_id | Products | product_id | 39747 | 39747 | 0 |
| Sales_header | store_id | Stores | store_id | 24656 | 24656 | 0 |
| Sales_header | customer_id | Customer | customer_id | 24656 | 40 | 24616 |
| Sales_header | cashier_id | Employee | emp_id | 24656 | 24656 | 0 |
| Sales_header | insert_uid | Employee | emp_id | 24656 | 24656 | 0 |
| Shortcoming | product_id | Products | product_id | 6433 | 2450 | 3983 |
| Shortcoming | vendor_id | Vendor | vendor_id | 4849 | 0 | 4849 |

## Suppliers/Purchases aggregate relationship extensions — 2026-11-18

The following joins were executed against `PharmaCoreLegacyAnalysis_20261117` in read-only mode. They remain candidate relationships because the source declares zero foreign keys.

| child_table | child_column | parent_table | parent_column | non_null_child_keys | matched_rows | orphan_rows |
| --- | --- | --- | --- | --- | --- | --- |
| Products | company_id | Companys | company_id | 33551 | 33551 | 0 |
| Gedo_Vendors | vendor_id | Vendor | vendor_id | 833 | 833 | 0 |
| Gedo_Vendors | gf_id | Gedo_Financial | gf_id | 833 | 232 | 601 |
| Purchase_header | gf_id | Gedo_Financial | gf_id | 811 | 1 | 810 |
| Purchase_header | order_id | Order_header | order_id | 811 | 0 | 811 |
| Back_purchase_details | back_purchase_id | Back_purchase_header | back_purchase_id | 61 | 61 | 0 |
| Back_purchase_details | product_id | Products | product_id | 61 | 61 | 0 |
| Back_purchase_header | vendor_id | Vendor | vendor_id | 3 | 3 | 0 |
| Back_purchase_header | store_id | Stores | store_id | 3 | 3 | 0 |
| Back_purchase_header | insert_uid | Employee | emp_id | 3 | 3 | 0 |
| Back_purchase_header | gf_id | Gedo_Financial | gf_id | 3 | 3 | 0 |

`Purchase_header.back_number` produced zero numeric matches to `Back_purchase_header.back_purchase_id`. The purchase/return detail IDs are not globally unique, so neither field is a safe original-document/link key without additional verified evidence.

## Domain interpretation

- VERIFIED by data joins: employee control and login history point to `Employee.emp_id`; product amount, product/vendor, purchase detail, and sales detail rows point to their product/header/store/vendor keys where the key names and joins agree.
- INFERRED: `co_inf` is a one-row pharmacy/company configuration source because it has one row and identity/contact/configuration columns; its opaque flags and image columns require product decisions before mapping.
- INFERRED/UNKNOWN: customer, financial, branch, delivery, and historical tables contain sentinel values and legacy semantics that cannot be made authoritative from schema alone.

## Sales/POS aggregate relationship extensions — 2026-11-18

The following candidate relationships were profiled against the isolated, read-only analysis database. The source declares zero foreign keys, so matched counts establish migration evidence, not database-enforced semantics.

| child_table | child_column | parent_table | parent_column | non_null_child_keys | matched_rows | orphan_rows |
| --- | --- | --- | --- | --- | --- | --- |
| Sales_details | sales_id | Sales_header | sales_id | 39747 | 39747 | 0 |
| Sales_details | product_id | Products | product_id | 39747 | 39747 | 0 |
| Sales_header | store_id | Stores | store_id | 24656 | 24656 | 0 |
| Sales_header | cashier_id | Employee | emp_id | 24656 | 24656 | 0 |
| Sales_header | insert_uid | Employee | emp_id | 24656 | 24656 | 0 |
| Sales_header | customer_id | Customer | customer_id | 24656 | 40 | 24616 |
| Sales_header | gf_id | Gedo_Financial | gf_id | 24656 | 24616 | 40 |
| Back_Sales_details | back_sales_id | Back_sales_header | back_sales_id | 1388 | 1388 | 0 |
| Back_Sales_details | sales_id | Sales_header | sales_id | 1388 | 1388 | 0 |
| Back_Sales_details | product_id | Products | product_id | 1388 | 1388 | 0 |
| Back_Sales_details | (sales_id,details_id) | Sales_details | (sales_id,details_id) | 1388 | 1388 | 0 |
| Back_sales_header | cashier_id | Employee | emp_id | 1183 | 1183 | 0 |

The composite original-line pair is the only observed complete return-line candidate. It has 12 duplicate pair groups, while a `details_id`-only join is ambiguous for all 1,388 return rows. The `customer_id=0` bucket is a sentinel/walk-in migration decision, not an orphan person to repair by creating a Customer row.

## Customers aggregate relationship extensions — 2026-11-18

These candidate joins were profiled against the isolated read-only restore. The source declares zero foreign keys; matched rows are migration evidence only.

| child_table | child_column | parent_table | parent_column | non_null_child_keys | matched_rows | orphan_rows |
|---|---|---|---|---:|---:|---:|
| `Customer` | `customer_class_id` | `Customer_Class` | `customer_class_id` | 25 | 25 | 0 |
| `Customer` | `area_id` | `Customer_Area` | `area_id` | 25 | 25 | 0 |
| `Customer` | `contract_id` nonzero | `customer_contracts` | `contract_id` | 0 | 0 | 0 |
| `Gedo_customers` | `customer_id` | `Customer` | `customer_id` | 78 | 78 | 0 |
| `Gedo_customers` | `gf_id` text | `Gedo_Financial` | `gf_id` text | 78 | 78 | 0 |
| `Gedo_Financial` | `gf_from_id` | `Customer` | `customer_id` | 25,866 | 1,248 | 24,618 |
| `Gedo_Financial` | `gf_to_id` | `Customer` | `customer_id` | 25,866 | 24,671 | 1,195 |
| `Sales_header` | `customer_id` nonzero | `Customer` | `customer_id` | 40 | 40 | 0 |
| `Back_sales_header` | `customer_id` | `Customer` | `customer_id` | 1,183 | 0 | 1,183 |

The financial ID overlaps cannot be promoted to customer debt/payment relationships because `gf_from_type`, `gf_to_type`, and `gf_gedo_type` have no verified codebook. The raw return `customer_id=0` population is explicitly preserved as historical sentinel/walk-in evidence.

## CashFinancial aggregate relationship extensions — 2026-11-18

The financial profiler found no declared foreign keys and therefore records these as candidate evidence only:

| Relationship family | Aggregate evidence | Classification |
|---|---:|---|
| `Sales_header.gf_id` → `Gedo_Financial.gf_id` | 24,616/24,656 matched; 40 zero/null | Candidate document reference |
| `Purchase_header.gf_id` → `Gedo_Financial.gf_id` | 1/811 matched; 810 zero/null | Partial candidate reference |
| `Back_sales_header.gf_id` → `Gedo_Financial.gf_id` | 1,183/1,183 matched | Candidate return reference |
| `Back_purchase_header.gf_id` → `Gedo_Financial.gf_id` | 3/3 matched | Candidate return reference; overlaps Sales IDs |
| `Gedo_customers.gf_id` text → `Gedo_Financial.gf_id` | 78/78 matched | Candidate history reference |
| `Gedo_Vendors.gf_id` text → `Gedo_Financial.gf_id` | 222/833 matched | Partial candidate history reference |

Across these families, 25,855 distinct matched financial IDs were observed and 254 were referenced by multiple source families. No relationship is promoted to a posting, balance, payable, receivable, or journal link without type-aware codebook evidence and owner approval.
