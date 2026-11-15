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

## Domain interpretation

- VERIFIED by data joins: employee control and login history point to `Employee.emp_id`; product amount, product/vendor, purchase detail, and sales detail rows point to their product/header/store/vendor keys where the key names and joins agree.
- INFERRED: `co_inf` is a one-row pharmacy/company configuration source because it has one row and identity/contact/configuration columns; its opaque flags and image columns require product decisions before mapping.
- INFERRED/UNKNOWN: customer, financial, branch, delivery, and historical tables contain sentinel values and legacy semantics that cannot be made authoritative from schema alone.
