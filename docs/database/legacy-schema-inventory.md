# Legacy SQL Server Schema Inventory

This document was generated from an isolated, read-only LocalDB restore. It contains metadata and aggregate counts only; it intentionally contains no source records or credential values.

The object/column inventory metadata was generated from the dated `PharmaCoreLegacyAnalysis_20261115b` restore shown below. Current module profiling reuses the approved isolated `PharmaCoreLegacyAnalysis_20261117` database and runs exact `COUNT_BIG(*)` checks; where `sys.partitions` metadata differs, the exact profile is the migration evidence and the discrepancy is recorded rather than silently replacing this inventory snapshot.

## Database metadata

| database_name | compatibility_level | collation_name | recovery_model_desc | state_desc | create_date |
| --- | --- | --- | --- | --- | --- |
| PharmaCoreLegacyAnalysis_20261115b | 100 | Arabic_CI_AS | SIMPLE | ONLINE | 11/15/2026 16:53:05 |

## Object counts

| type_desc | object_count |
| --- | --- |
| DEFAULT_CONSTRAINT | 794 |
| PRIMARY_KEY_CONSTRAINT | 87 |
| USER_TABLE | 113 |

The restore contains 113 user tables. The source declares 0 foreign keys. Primary keys, indexes, defaults, identity columns, and nullability are inventoried below.

### Reconciliation check (2026-12-15)

The 2026-12-15 exact restore of backup SHA-256 `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358` contained 113 non-system tables (`sys.tables`, `is_ms_shipped = 0`). `Account_Tree` is one table with 114 rows; that row count is not a table count. The coverage checker still confirms all 113 source tables occur exactly once in the matrix.

### Latest backup-set verification — 2026-12-21

The same immutable backup file contains two backup sets. `RESTORE HEADERONLY` identifies position 1 at source-server time 2026-11-14 16:00 and position 2 at source-server time 2026-11-14 18:58:51 (SQL Server records these as timezone-naive values). Both sets were restored to separately named LocalDB databases and marked `READ_ONLY`; position 2 is the latest source snapshot. SHA-256 before and after the reads remained `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358`.

The 114 value is the unfiltered `sys.tables` object count. It consists of 113 non-system pharmacy tables and one Microsoft-shipped `dbo.dtproperties` database-diagram metadata table with zero rows. `dtproperties` is not a pharmacy source table and does not belong in the migration coverage matrix, so the 113-table checker remains correct.

Exact `COUNT_BIG(*)` queries against backup set position 2 confirm the covered source counts: `Gedo_Financial=25,866`, `Sales_header=24,656`, `Sales_details=39,747`, `Back_sales_header=1,183`, `Back_Sales_details=1,388`, `Purchase_header=811`, `Purchase_details=13,555`, `Product_Amount=9,692`, `Gedo_customers=78`, and `Gedo_Vendors=833`. These match the earlier domain evidence. A first inspection of `sys.partitions.rows` appeared higher for some sales/financial tables; direct counts showed those metadata row estimates were stale, not newer source changes. Use direct counts for reconciliation.

Backup set position 1 is an earlier snapshot and has different exact counts (including `Gedo_Financial=25,857`, `Sales_header=24,648`, `Sales_details=39,739`, `Back_sales_header=1,182`, and `Back_Sales_details=1,386`). The latest-source count differences are therefore explained by selecting position 2, not by the 114-table diagram object.

## Tables

| schema_name | table_name | approximate_rows | create_date | modify_date |
| --- | --- | --- | --- | --- |
| dbo | Account_Tree | 114 | 12/21/2010 20:40:55 | 12/21/2010 20:40:55 |
| dbo | Back_purchase_details | 61 | 07/30/2024 17:17:34 | 07/30/2024 17:17:34 |
| dbo | Back_purchase_header | 3 | 07/30/2024 17:17:57 | 07/30/2024 17:18:33 |
| dbo | Back_Sales_details | 1388 | 02/01/2024 15:01:22 | 02/01/2024 15:01:22 |
| dbo | Back_sales_header | 1183 | 02/01/2024 15:01:22 | 02/01/2024 15:01:22 |
| dbo | barcode_temp | 2 | 12/21/2010 12:34:55 | 12/21/2010 12:34:55 |
| dbo | Branch_money_convert | 0 | 08/03/2024 16:25:06 | 08/03/2024 16:25:06 |
| dbo | Branch_money_order | 0 | 08/03/2024 16:25:24 | 08/03/2024 16:25:24 |
| dbo | Branch_order_details | 0 | 08/03/2024 16:25:58 | 08/03/2024 16:25:58 |
| dbo | Branch_order_header | 0 | 08/03/2024 16:26:21 | 08/03/2024 16:26:21 |
| dbo | Branches | 0 | 08/03/2024 16:24:28 | 08/03/2024 16:24:28 |
| dbo | Branches_back_purchase_details | 0 | 08/03/2024 16:27:01 | 08/03/2024 16:27:01 |
| dbo | Branches_back_purchase_header | 0 | 08/03/2024 16:27:22 | 08/03/2024 16:27:22 |
| dbo | Branches_cash_depots | 0 | 08/03/2024 16:27:55 | 08/03/2024 16:27:55 |
| dbo | Branches_Cash_disk_close | 0 | 08/03/2024 16:28:13 | 08/03/2024 16:28:13 |
| dbo | Branches_company_edit | 0 | 07/30/2024 16:57:34 | 07/30/2024 16:57:34 |
| dbo | Branches_convert_details | 0 | 08/03/2024 16:29:06 | 08/03/2024 16:29:06 |
| dbo | Branches_convert_header | 0 | 07/30/2024 16:58:29 | 07/30/2024 16:58:30 |
| dbo | Branches_customer | 0 | 08/03/2024 16:29:53 | 08/03/2024 16:29:53 |
| dbo | Branches_description_edit | 0 | 07/30/2024 16:59:53 | 07/30/2024 16:59:53 |
| dbo | Branches_employee_edit | 0 | 08/03/2024 16:31:07 | 09/29/2025 23:14:12 |
| dbo | Branches_group_edit | 0 | 08/03/2024 16:32:07 | 08/03/2024 16:32:07 |
| dbo | Branches_mail | 0 | 05/12/2024 14:45:53 | 05/12/2024 14:45:53 |
| dbo | Branches_Product_Amount | 0 | 08/03/2024 16:33:18 | 08/03/2024 16:33:18 |
| dbo | Branches_Product_amount_Change | 0 | 08/03/2024 16:33:01 | 08/03/2024 16:33:01 |
| dbo | Branches_products_edit | 0 | 08/03/2024 16:33:51 | 08/03/2024 16:33:51 |
| dbo | Branches_purchase_details | 0 | 07/30/2024 17:10:18 | 07/30/2024 17:10:18 |
| dbo | Branches_purchase_header | 0 | 08/03/2024 16:34:42 | 08/03/2024 16:34:42 |
| dbo | Branches_sales_details | 0 | 08/03/2024 16:35:13 | 08/03/2024 16:35:13 |
| dbo | Branches_sales_header | 0 | 07/30/2024 17:13:10 | 07/30/2024 17:14:29 |
| dbo | Branches_shortcoming | 0 | 08/03/2024 16:36:01 | 08/03/2024 16:36:01 |
| dbo | Branches_stores | 0 | 08/03/2024 16:36:25 | 08/03/2024 16:36:25 |
| dbo | Branches_unit_edit | 0 | 08/03/2024 16:36:40 | 08/03/2024 16:36:40 |
| dbo | Branches_Vendor | 0 | 07/30/2024 17:16:06 | 07/30/2024 17:16:22 |
| dbo | Cash_depots | 5 | 09/20/2011 19:37:04 | 09/20/2011 19:37:04 |
| dbo | Cash_disk_close | 0 | 03/08/2011 12:40:57 | 02/01/2024 15:01:23 |
| dbo | Checks | 0 | 12/25/2010 20:26:44 | 12/25/2010 20:26:44 |
| dbo | Co_bank | 2 | 09/06/2010 15:57:50 | 09/06/2010 15:57:50 |
| dbo | co_inf | 1 | 05/05/2010 21:40:03 | 02/01/2024 15:01:17 |
| dbo | company_Owner | 0 | 12/12/2020 11:48:36 | 12/12/2020 11:48:36 |
| dbo | Companys | 1221 | 06/30/2024 00:32:13 | 09/19/2024 18:06:19 |
| dbo | Customer | 25 | 06/29/2024 23:39:33 | 06/29/2024 23:39:33 |
| dbo | Customer_Area | 1 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | Customer_Class | 2 | 10/06/2010 12:23:35 | 10/06/2010 12:23:35 |
| dbo | customer_contracts | 0 | 11/05/2010 10:46:58 | 08/06/2024 17:39:05 |
| dbo | DB_online_update_Error | 13 | 02/01/2024 15:01:17 | 02/01/2024 15:01:18 |
| dbo | EMP_CONTROL | 5 | 02/01/2024 14:16:32 | 12/29/2024 19:31:35 |
| dbo | Employee | 5 | 06/30/2024 00:32:30 | 09/29/2025 23:14:12 |
| dbo | Employee_absence_money | 0 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | Employee_cash_advance | 0 | 02/01/2024 15:01:18 | 02/01/2024 15:01:18 |
| dbo | Employee_commission | 0 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | Employee_custody_money | 0 | 05/12/2024 14:39:54 | 05/12/2024 14:39:54 |
| dbo | Employee_daily_time | 10 | 12/26/2010 20:13:46 | 12/26/2010 20:13:46 |
| dbo | Employee_deduction | 0 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | Employee_over_commission | 0 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | Employee_perks | 0 | 05/12/2024 14:39:56 | 05/12/2024 14:39:56 |
| dbo | Employee_salary | 0 | 09/11/2012 15:06:29 | 02/01/2024 15:01:18 |
| dbo | Employee_work_time | 0 | 12/27/2010 19:55:37 | 12/27/2010 19:55:37 |
| dbo | Flag | 55 | 12/23/2010 13:10:38 | 12/23/2010 13:10:38 |
| dbo | Gedo_branches | 0 | 08/03/2024 17:30:20 | 08/03/2024 17:30:20 |
| dbo | Gedo_customers | 78 | 04/09/2011 13:16:03 | 02/01/2024 15:01:18 |
| dbo | Gedo_Dividends_paied | 0 | 12/12/2020 11:48:36 | 12/12/2020 11:48:36 |
| dbo | Gedo_employee | 0 | 09/11/2012 15:06:29 | 02/01/2024 15:01:18 |
| dbo | Gedo_Financial | 25866 | 04/17/2011 20:19:53 | 04/17/2011 20:19:53 |
| dbo | Gedo_Fixed_Assets | 0 | 05/12/2024 14:39:56 | 05/12/2024 14:39:56 |
| dbo | Gedo_installment | 0 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | Gedo_Vendors | 833 | 12/10/2010 16:03:35 | 02/01/2024 15:01:18 |
| dbo | installment | 0 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | installment_state | 0 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | Jobs | 8 | 11/08/2010 11:13:16 | 11/08/2010 11:13:16 |
| dbo | News_bar | 0 | 09/11/2012 15:07:06 | 09/11/2012 15:07:06 |
| dbo | Order_details | 0 | 10/02/2011 14:52:12 | 02/13/2024 08:41:40 |
| dbo | Order_header | 0 | 04/21/2011 17:20:28 | 02/01/2024 15:01:23 |
| dbo | Product_Amount | 9692 | 12/24/2024 18:47:27 | 09/29/2025 23:14:11 |
| dbo | Product_amount_Change | 55465 | 11/03/2025 21:21:02 | 11/03/2025 21:21:02 |
| dbo | Product_amount_reg_update | 2996 | 10/15/2019 12:49:24 | 10/15/2019 12:49:24 |
| dbo | Product_amount_update | 689 | 10/02/2011 14:51:48 | 10/02/2011 14:51:48 |
| dbo | Product_Changes | 4993 | 12/29/2010 18:03:53 | 12/29/2010 18:03:53 |
| dbo | Product_description | 412 | 06/30/2024 00:32:45 | 09/19/2024 18:06:44 |
| dbo | Product_Dose | 13 | 07/24/2023 14:04:50 | 07/24/2023 14:04:50 |
| dbo | Product_groups | 250 | 06/30/2024 00:33:54 | 09/19/2024 18:07:29 |
| dbo | Product_online_Changes | 0 | 11/17/2015 11:53:56 | 11/17/2015 11:53:56 |
| dbo | Product_price_change | 0 | 01/03/2011 19:21:34 | 01/03/2011 19:21:34 |
| dbo | Product_units | 47 | 06/30/2024 00:34:07 | 09/19/2024 18:07:50 |
| dbo | Product_Vendor | 6092 | 05/13/2019 22:55:55 | 05/13/2019 22:55:55 |
| dbo | Products | 33551 | 09/19/2024 14:55:23 | 12/24/2024 18:48:13 |
| dbo | Products_online | 0 | 11/17/2015 11:53:54 | 11/17/2015 11:53:54 |
| dbo | Purchase_details | 13555 | 07/30/2024 17:10:04 | 07/30/2024 17:10:04 |
| dbo | Purchase_header | 811 | 02/14/2011 20:37:14 | 02/14/2011 20:37:14 |
| dbo | Run_Backup | 1 | 05/11/2011 04:49:42 | 05/11/2011 04:49:42 |
| dbo | Sale_classes | 2 | 09/11/2012 15:06:29 | 09/11/2012 15:06:29 |
| dbo | Sales_delivery_del_details | 0 | 02/01/2024 14:18:36 | 02/01/2024 14:18:36 |
| dbo | Sales_delivery_del_header | 0 | 02/01/2024 14:18:36 | 02/01/2024 14:18:36 |
| dbo | Sales_delivery_details | 0 | 10/02/2011 14:53:16 | 10/02/2011 14:53:16 |
| dbo | Sales_delivery_header | 0 | 11/06/2010 10:38:15 | 07/24/2023 14:05:35 |
| dbo | Sales_details | 39747 | 07/30/2024 17:12:06 | 07/30/2024 17:12:06 |
| dbo | Sales_details_Temp | 0 | 06/12/2012 15:51:09 | 06/12/2012 15:51:09 |
| dbo | Sales_header | 24656 | 07/30/2024 17:13:52 | 09/29/2025 23:14:12 |
| dbo | Sales_header_Temp | 0 | 06/12/2012 15:51:09 | 07/24/2023 14:03:59 |
| dbo | Shortcoming | 6433 | 01/08/2011 13:20:09 | 01/08/2011 13:20:09 |
| dbo | Sites | 1 | 07/12/2016 04:18:50 | 07/12/2016 04:18:50 |
| dbo | Start_stock_details | 0 | 08/22/2016 12:28:18 | 08/22/2016 12:28:18 |
| dbo | Start_stock_header | 0 | 08/22/2016 12:28:18 | 08/22/2016 12:28:18 |
| dbo | Store_convert_details | 0 | 10/02/2011 14:53:57 | 10/02/2011 14:53:57 |
| dbo | Store_convert_header | 0 | 01/17/2011 19:34:03 | 01/17/2011 19:34:03 |
| dbo | Stores | 2 | 06/30/2024 00:20:24 | 06/30/2024 00:20:24 |
| dbo | Temp_Purchase_details | 79 | 04/27/2011 21:51:17 | 04/27/2011 21:51:17 |
| dbo | Temp_Purchase_header | 3 | 04/27/2011 21:46:57 | 04/27/2011 21:46:57 |
| dbo | Tuning_accounts | 0 | 12/26/2010 16:00:55 | 12/26/2010 16:00:55 |
| dbo | Tuning_accounts_reason | 6 | 12/26/2010 16:21:20 | 12/26/2010 16:21:20 |
| dbo | user_login | 2065 | 12/27/2010 22:07:02 | 12/27/2010 22:07:02 |
| dbo | Vendor | 161 | 09/19/2024 14:03:49 | 09/19/2024 14:03:49 |
| dbo | versions | 16 | 09/19/2011 22:29:46 | 09/19/2011 22:29:46 |

## Columns

| schema_name | table_name | column_id | column_name | sql_type | max_length | precision | scale | is_nullable | is_identity | default_definition | is_primary_key |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| dbo | Account_Tree | 1 | account_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Account_Tree | 2 | account_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Account_Tree | 3 | account_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Account_Tree | 4 | account_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Account_Tree | 5 | account_major | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Account_Tree | 6 | account_start_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Account_Tree | 7 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Account_Tree | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Account_Tree | 9 | update_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Account_Tree | 10 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Back_purchase_details | 1 | back_purchase_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Back_purchase_details | 2 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Back_purchase_details | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Back_purchase_details | 4 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Back_purchase_details | 5 | amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Back_purchase_details | 6 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Back_purchase_details | 7 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Back_purchase_details | 8 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_purchase_details | 9 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_purchase_details | 10 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_purchase_details | 11 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Back_purchase_header | 1 | back_purchase_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Back_purchase_header | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_purchase_header | 3 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_purchase_header | 4 | total | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Back_purchase_header | 5 | class | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Back_purchase_header | 6 | bill_number | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Back_purchase_header | 7 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_purchase_header | 8 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Back_purchase_header | 9 | notes | text | 16 | 0 | 0 | True | False |  | 0 |
| dbo | Back_purchase_header | 10 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_purchase_header | 11 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Back_Sales_details | 1 | back_sales_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Back_Sales_details | 2 | sales_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Back_Sales_details | 3 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_Sales_details | 4 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Back_Sales_details | 5 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Back_Sales_details | 6 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Back_Sales_details | 7 | sell_price | money | 8 | 19 | 4 | False | False |  | 0 |
| dbo | Back_Sales_details | 8 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_Sales_details | 9 | back_amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Back_Sales_details | 10 | back_unit_change | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Back_Sales_details | 11 | back_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_Sales_details | 12 | back_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Back_Sales_details | 13 | back_gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_Sales_details | 14 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_Sales_details | 15 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Back_Sales_details | 16 | disc_per | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Back_Sales_details | 17 | disc_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_Sales_details | 18 | details_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_Sales_details | 19 | back_sales_details_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Back_sales_header | 1 | back_sales_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Back_sales_header | 2 | sales_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Back_sales_header | 3 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 4 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 5 | class | int | 4 | 10 | 0 | True | False | ('0') | 0 |
| dbo | Back_sales_header | 6 | r_money_befor | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Back_sales_header | 7 | s_money_befor | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Back_sales_header | 8 | r_total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Back_sales_header | 9 | s_total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Back_sales_header | 10 | total_bill_net | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Back_sales_header | 11 | total_disc_per | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Back_sales_header | 12 | bill_cash | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_sales_header | 13 | cashier_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 14 | notes | varchar | 200 | 0 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 15 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 16 | contract_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Back_sales_header | 17 | major_customer_part | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_sales_header | 18 | compu_name | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 19 | cashier_disk_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 20 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 21 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Back_sales_header | 22 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Back_sales_header | 23 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Back_sales_header | 24 | network_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Back_sales_header | 25 | network_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_sales_header | 26 | money_change | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Back_sales_header | 27 | delivery_man_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Back_sales_header | 28 | cashier_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | barcode_temp | 1 | co_tel1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 2 | co_name1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 3 | barcode1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 4 | name1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 5 | code1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 6 | exp1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 7 | sell1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 8 | co_tel2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 9 | co_name2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 10 | barcode2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 11 | name2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 12 | code2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 13 | exp2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 14 | sell2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 15 | co_tel3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 16 | co_name3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 17 | barcode3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 18 | name3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 19 | code3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 20 | exp3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 21 | sell3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 22 | co_tel4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 23 | co_name4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 24 | barcode4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 25 | name4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 26 | code4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 27 | exp4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 28 | sell4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 29 | co_tel5 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 30 | co_name5 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 31 | barcode5 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 32 | name5 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 33 | code5 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 34 | exp5 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 35 | sell5 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 36 | co_tel6 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 37 | co_name6 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 38 | barcode6 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 39 | name6 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 40 | code6 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 41 | exp6 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | barcode_temp | 42 | sell6 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branch_money_convert | 1 | branch_money_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branch_money_convert | 2 | from_branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branch_money_convert | 3 | from_cash_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branch_money_convert | 4 | to_branch_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_money_convert | 5 | to_cash_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_money_convert | 6 | class | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branch_money_convert | 7 | amount | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branch_money_convert | 8 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branch_money_convert | 9 | is_open | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branch_money_convert | 10 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_money_convert | 11 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branch_money_order | 1 | branch_money_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Branch_money_order | 2 | bill_id | decimal | 9 | 18 | 0 | False | False | ((0)) | 1 |
| dbo | Branch_money_order | 3 | from_branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branch_money_order | 4 | from_cash_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branch_money_order | 5 | to_branch_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_money_order | 6 | to_cash_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_money_order | 7 | class | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branch_money_order | 8 | amount | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branch_money_order | 9 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branch_money_order | 10 | is_open | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branch_money_order | 11 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_money_order | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branch_order_details | 1 | from_branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branch_order_details | 2 | branch_order_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branch_order_details | 3 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branch_order_details | 4 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_order_details | 5 | counter_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_order_details | 6 | amount | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Branch_order_details | 7 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branch_order_details | 8 | unit_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_order_details | 9 | vendor_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branch_order_details | 10 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branch_order_details | 11 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branch_order_details | 12 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_order_details | 13 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branch_order_details | 14 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branch_order_details | 15 | is_open | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branch_order_details | 16 | unit_change | float | 8 | 53 | 0 | True | False | ((1)) | 0 |
| dbo | Branch_order_header | 1 | branch_order_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Branch_order_header | 2 | bill_id | decimal | 9 | 18 | 0 | False | False | ((0)) | 1 |
| dbo | Branch_order_header | 3 | from_branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branch_order_header | 4 | from_store_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branch_order_header | 5 | to_branch_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_order_header | 6 | to_store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_order_header | 7 | class | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branch_order_header | 8 | total_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branch_order_header | 9 | total_buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branch_order_header | 10 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branch_order_header | 11 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branch_order_header | 12 | is_open | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branch_order_header | 13 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branch_order_header | 14 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 1 | branch_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Branches | 2 | branch_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 3 | branch_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 4 | branch_address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 5 | branch_tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 6 | branch_mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 7 | active | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches | 8 | branch_ip1 | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 9 | branch_ip2 | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 10 | rep_last_sales_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 11 | rep_sales_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 12 | rep_last_purchase_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 13 | rep_purchase_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 14 | rep_last_shortcoming_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 15 | rep_shortcoming_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 16 | rep_last_product_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 17 | rep_last_product_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 18 | rep_last_cash_disk_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 19 | rep_cash_disk_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 20 | rep_back_purchase_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 21 | rep_back_purchase_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 22 | rep_store_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 23 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 24 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches | 25 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches | 26 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches | 27 | rep_last_unit_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 28 | rep_last_group_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 29 | rep_last_pd_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 30 | rep_last_company_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 31 | rep_last_unit_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 32 | rep_last_group_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 33 | rep_last_pd_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 34 | rep_last_company_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 35 | rep_last_pa_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 36 | rep_last_pa_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 37 | rep_last_customer_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 38 | rep_customer_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 39 | rep_last_vendor_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 40 | rep_vendor_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 41 | rep_last_cash_disk_close_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 42 | rep_cash_disk_close_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 43 | is_server | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 44 | barcode_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 45 | barcode_tel | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches | 46 | rep_last_master_pa_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 47 | rep_last_master_pa_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 48 | rep_last_emp_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches | 49 | rep_last_emp_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches | 50 | rep_last_pa_ch_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 51 | rep_last_master_pa_ch_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches | 52 | rep_last_sales_details_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_back_purchase_details | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_back_purchase_details | 2 | back_purchase_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_back_purchase_details | 3 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_back_purchase_details | 4 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_back_purchase_details | 5 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_back_purchase_details | 6 | amount | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Branches_back_purchase_details | 7 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_back_purchase_details | 8 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_back_purchase_details | 9 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_back_purchase_details | 10 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_back_purchase_details | 11 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_details | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_back_purchase_details | 13 | unit_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_back_purchase_details | 14 | unit_ch | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_back_purchase_header | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_back_purchase_header | 2 | back_purchase_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_back_purchase_header | 3 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 4 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 5 | total | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 6 | class | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 7 | bill_number | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 8 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 9 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 10 | notes | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 11 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_back_purchase_header | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_cash_depots | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_cash_depots | 2 | cash_depot_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_cash_depots | 3 | cash_depot_code | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_cash_depots | 4 | cash_depot_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_cash_depots | 5 | cash_depot_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_cash_depots | 6 | cash_depot_class | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_cash_depots | 7 | cash_depot_current_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_cash_depots | 8 | account_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_cash_depots | 9 | bank_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_cash_depots | 10 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_cash_depots | 11 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_cash_depots | 12 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_cash_depots | 13 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Cash_disk_close | 2 | cdc_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Cash_disk_close | 3 | cdc_cash_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 4 | cdc_emp_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 5 | cdc_shift_start_time | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 6 | cdc_start_cash | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 7 | cdc_curr_cash | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 8 | cdc_act_cash | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 9 | cdc_to_emp_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 10 | cdc_fcs_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_Cash_disk_close | 11 | cdc_trans_value | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_Cash_disk_close | 12 | cdc_notice | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 13 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 14 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Cash_disk_close | 15 | last_gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_company_edit | 1 | company_edit_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Branches_company_edit | 2 | insert_type | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_company_edit | 3 | company_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_company_edit | 4 | company_code | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_company_edit | 5 | co_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_company_edit | 6 | co_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_company_edit | 7 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_company_edit | 8 | tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_company_edit | 9 | address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_company_edit | 10 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_company_edit | 11 | active | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_company_edit | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_company_edit | 13 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_convert_details | 1 | from_branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_convert_details | 2 | branch_convert_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_convert_details | 3 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_convert_details | 4 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_convert_details | 5 | counter_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_convert_details | 6 | amount | decimal | 9 | 18 | 3 | True | False |  | 0 |
| dbo | Branches_convert_details | 7 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_convert_details | 8 | unit_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_convert_details | 9 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_convert_details | 10 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_convert_details | 11 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_convert_details | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_convert_details | 13 | vendor_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_convert_details | 14 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_convert_details | 15 | is_open | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_convert_details | 16 | unit_change | float | 8 | 53 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_convert_header | 1 | branch_convert_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_convert_header | 2 | from_branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_convert_header | 3 | to_branch_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_convert_header | 4 | from_store_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_convert_header | 5 | to_store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_convert_header | 6 | total_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_convert_header | 7 | total_buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_convert_header | 8 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_convert_header | 9 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_convert_header | 10 | is_open | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_convert_header | 11 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_convert_header | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_customer | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_customer | 2 | customer_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_customer | 3 | customer_code | varchar | 25 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 4 | customer_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 5 | customer_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 6 | job_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 7 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 8 | tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 9 | address | varchar | 250 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 10 | customer_class_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_customer | 11 | customer_major | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 12 | active | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_customer | 13 | start_work_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_customer | 14 | customer_max_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 15 | customer_current_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 16 | customer_rate_pay | float | 8 | 53 | 0 | True | False | ((100)) | 0 |
| dbo | Branches_customer | 17 | customer_house_no | varchar | 25 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 18 | customer_pay_type | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 19 | customer_start_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 20 | deleted | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_customer | 21 | contract_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 22 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 23 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_customer | 24 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_customer | 25 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_customer | 26 | area_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_customer | 27 | sales_man | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_customer | 28 | sale_class_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 29 | sell_price_buy | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 30 | customer_disc_local | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 31 | customer_disc_import | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_customer | 32 | customer_insurance_code | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_description_edit | 1 | pd_edit_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Branches_description_edit | 2 | insert_type | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_description_edit | 3 | pd_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_description_edit | 4 | pd_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_description_edit | 5 | pd_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_description_edit | 6 | pd_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_description_edit | 7 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_description_edit | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_description_edit | 9 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 1 | emp_edit_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Branches_employee_edit | 2 | insert_type | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 3 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_employee_edit | 4 | emp_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 5 | emp_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 6 | emp_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 7 | emp_gender | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 8 | job_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 9 | birth_date | smalldatetime | 4 | 16 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 10 | hire_date | smalldatetime | 4 | 16 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 11 | work_date | smalldatetime | 4 | 16 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 12 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 13 | home_tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 14 | address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 15 | card_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 16 | card_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_employee_edit | 17 | card_place | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 18 | active | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 19 | max_disc_per | decimal | 9 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_employee_edit | 20 | max_disc_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_employee_edit | 21 | show_buy | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 22 | show_cash_disk_history | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 23 | show_total_sales_report | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 24 | use_compu | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 25 | username | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 26 | pass | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 27 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 28 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_employee_edit | 29 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 30 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_employee_edit | 31 | deleted | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 32 | salary_typ | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 33 | basic_salary | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_employee_edit | 34 | more_salary | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_employee_edit | 35 | emp_cust_max_money | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 36 | emp_add_product | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 37 | emp_edit_product | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 38 | emp_r_sale_date | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 39 | emp_r_sale_bill_num | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 40 | emp_add_cust | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 41 | emp_edit_cust | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 42 | emp_del_cust | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_employee_edit | 43 | emp_commission1 | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 44 | emp_commission2 | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 45 | emp_edit_sell_price | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 46 | absence_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 47 | allaw_r_sale | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 48 | numof_customer | int | 4 | 10 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 49 | emp_show_money | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 50 | emp_change_cash_disk | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 51 | allaw_sale_credit | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 52 | allaw_un_sale | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 53 | allaw_sale_delivery | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 54 | cash_advance | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 55 | allaw_save_cash_credit | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_employee_edit | 56 | emp_del_vendor | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_employee_edit | 57 | emp_del_product | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_group_edit | 1 | group_edit_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Branches_group_edit | 2 | insert_type | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_group_edit | 3 | group_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_group_edit | 4 | group_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_group_edit | 5 | group_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_group_edit | 6 | group_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_group_edit | 7 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_group_edit | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_group_edit | 9 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_mail | 1 | mail_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Branches_mail | 2 | mail_address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_mail | 3 | mail_notes | text | 16 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_mail | 4 | is_read | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_mail | 5 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_mail | 6 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_mail | 7 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_mail | 8 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_mail | 9 | from_branch | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_mail | 10 | to_branch | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_Product_Amount | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Product_Amount | 2 | store_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Product_Amount | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Product_Amount | 4 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Product_Amount | 5 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 6 | amount | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Branches_Product_Amount | 7 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 8 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 9 | tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 10 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 11 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 12 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 13 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 14 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Product_Amount | 15 | pa_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_Product_Amount | 16 | branch_pa_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Branches_Product_amount_Change | 1 | ch_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Branches_Product_amount_Change | 2 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Product_amount_Change | 3 | id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Product_amount_Change | 4 | in_type | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 5 | counter_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 6 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 7 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 8 | amount | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Branches_Product_amount_Change | 9 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 10 | form_type | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 11 | form_notice | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 12 | sell_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_Product_amount_Change | 13 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_Product_amount_Change | 14 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_Product_amount_Change | 15 | vendor_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_Product_amount_Change | 16 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 17 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Product_amount_Change | 18 | stock | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 1 | product_edit_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Branches_products_edit | 2 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_products_edit | 3 | insert_type | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 4 | product_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 5 | product_fast_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 6 | product_int_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 7 | product_name_ar | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 8 | product_name_en | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 9 | product_scientific_name | nvarchar | 400 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 10 | product_drug | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_products_edit | 11 | company_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_products_edit | 12 | product_has_expire | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_products_edit | 13 | site_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_products_edit | 14 | product_buy_number | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 15 | product_big_number | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 16 | product_small_number | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 17 | sell_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 18 | product_disc1 | decimal | 9 | 10 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 19 | product_disc2 | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 20 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 21 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 22 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_products_edit | 23 | active | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_products_edit | 24 | product_unit1 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 25 | product_unit2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 26 | product_unit3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 27 | product_unit1_2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 28 | product_unit1_3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 29 | product_sale_unit | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 30 | group_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_products_edit | 31 | pd_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_products_edit | 32 | product_print_barcode | int | 4 | 10 | 0 | False | False |  | 0 |
| dbo | Branches_products_edit | 33 | product_allow_disc | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 34 | product_max_disc | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 35 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_products_edit | 36 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 37 | up_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_products_edit | 38 | up_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 39 | notes | varchar | 300 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 40 | product_minus | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_products_edit | 41 | product_made | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_products_edit | 42 | product_int_code1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 43 | product_int_code2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 44 | product_int_code3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 45 | product_int_code4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_products_edit | 46 | product_unit1_sale | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_products_edit | 47 | unit2_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_products_edit | 48 | unit3_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_products_edit | 49 | sell_clause | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 50 | unit2_sell_price_clause | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 51 | unit3_sell_price_clause | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 52 | amount_zero | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_products_edit | 53 | no_print_name | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_purchase_details | 2 | purchase_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_purchase_details | 3 | details_id | decimal | 9 | 18 | 0 | False | False | ((0)) | 1 |
| dbo | Branches_purchase_details | 4 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_purchase_details | 5 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_purchase_details | 6 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_purchase_details | 7 | amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 8 | bouns | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 9 | sell_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 10 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 11 | gain_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 12 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 13 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_purchase_details | 14 | back_amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 15 | back_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 16 | back_bouns | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 17 | back_tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_details | 18 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_details | 19 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_purchase_details | 20 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_details | 21 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_purchase_details | 22 | co_tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_header | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_purchase_header | 2 | purchase_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_purchase_header | 3 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 4 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 5 | order_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_header | 6 | class | varchar | 2 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 7 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 8 | total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_purchase_header | 9 | bill_disc_per | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 10 | bill_disc_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_purchase_header | 11 | bill_other_expenses | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_header | 12 | cashier_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 13 | bill_number | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 14 | bill_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_purchase_header | 15 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_purchase_header | 16 | total_back | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_header | 17 | total_after_back | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_header | 18 | notes | text | 16 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 19 | gf_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_purchase_header | 20 | back_number | varchar | 20 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_purchase_header | 21 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 22 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_purchase_header | 23 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 24 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_purchase_header | 25 | sell_back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_purchase_header | 26 | man_back_details | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 27 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_purchase_header | 28 | bill_tax | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_details | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_sales_details | 2 | sales_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_sales_details | 3 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_sales_details | 4 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_sales_details | 5 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_sales_details | 6 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_sales_details | 7 | amount | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Branches_sales_details | 8 | sale_unit_change | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_sales_details | 9 | sale_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_sales_details | 10 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_sales_details | 11 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_sales_details | 12 | disc_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_details | 13 | disc_per | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_sales_details | 14 | total_sell | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_sales_details | 15 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_sales_details | 16 | back_amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_sales_details | 17 | back_unit_change | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Branches_sales_details | 18 | back_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_details | 19 | back_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_sales_details | 20 | back_gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_details | 21 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_details | 22 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_sales_details | 23 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_details | 24 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_sales_details | 25 | sales_details_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_sales_header | 2 | sales_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_sales_header | 3 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 4 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 5 | class | int | 4 | 10 | 0 | True | False | ('0') | 0 |
| dbo | Branches_sales_header | 6 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 7 | bill_money_befor | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_sales_header | 8 | total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_sales_header | 9 | total_after_disc | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_sales_header | 10 | total_bill_net | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_sales_header | 11 | total_disc_per | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 12 | total_disc_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 13 | total_product_disc | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 14 | customer_disc_per | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 15 | bill_cash | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 16 | cashier_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 17 | notes | varchar | 200 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 18 | bill_other_expenses | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 19 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 20 | contract_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 21 | major_customer_part | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 22 | bill_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 23 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_sales_header | 24 | bill_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_sales_header | 25 | compu_name | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 26 | cashier_disk_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 27 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 28 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_sales_header | 29 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 30 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_sales_header | 31 | cust_name | varchar | 75 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 32 | sale_class | int | 4 | 10 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 33 | money_change | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 34 | network_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 35 | network_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 36 | delivery_man_id | decimal | 5 | 8 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_sales_header | 37 | ticket_name | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 38 | ticket_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_sales_header | 39 | ticket_num | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_shortcoming | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_shortcoming | 2 | store_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_shortcoming | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_shortcoming | 4 | id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Branches_shortcoming | 5 | class | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_shortcoming | 6 | general | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_shortcoming | 7 | notes | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_shortcoming | 8 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_shortcoming | 9 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_shortcoming | 10 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_shortcoming | 11 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_shortcoming | 12 | vendor_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_shortcoming | 13 | amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_stores | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_stores | 2 | store_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_stores | 3 | store_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_stores | 4 | store_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_stores | 5 | store_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_stores | 6 | active | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_stores | 7 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_stores | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_stores | 9 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_stores | 10 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_unit_edit | 1 | unit_edit_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Branches_unit_edit | 2 | insert_type | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Branches_unit_edit | 3 | unit_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_unit_edit | 4 | unit_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_unit_edit | 5 | unit_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_unit_edit | 6 | unit_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_unit_edit | 7 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_unit_edit | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Branches_unit_edit | 9 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 1 | branch_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Vendor | 2 | vendor_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Branches_Vendor | 3 | vendor_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 4 | vendor_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 5 | vendor_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 6 | tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 7 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 8 | address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 9 | company_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 10 | vendor_max_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Branches_Vendor | 11 | vendor_current_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_Vendor | 12 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Branches_Vendor | 13 | active | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Branches_Vendor | 14 | vendor_start_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Branches_Vendor | 15 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Vendor | 16 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 17 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 18 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Branches_Vendor | 19 | emp_tel | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 20 | emp_tel_details | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 21 | emp_area_manegar | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 22 | emp_area_manegar_details | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 23 | emp_deliv | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 24 | emp_deliv_details | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 25 | emp_get_money | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 26 | emp_get_money_details | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 27 | ven_notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Branches_Vendor | 28 | ven_return | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 1 | cash_depot_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Cash_depots | 2 | cash_depot_code | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 3 | cash_depot_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 4 | cash_depot_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 5 | cash_depot_class | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 6 | cash_depot_current_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Cash_depots | 7 | account_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 8 | bank_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 9 | insert_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 10 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Cash_depots | 11 | update_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_depots | 12 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Cash_disk_close | 1 | cdc_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Cash_disk_close | 2 | cdc_cash_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Cash_disk_close | 3 | cdc_emp_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Cash_disk_close | 4 | cdc_shift_start_time | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Cash_disk_close | 5 | cdc_start_cash | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Cash_disk_close | 6 | cdc_curr_cash | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Cash_disk_close | 7 | cdc_act_cash | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Cash_disk_close | 8 | cdc_to_emp_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Cash_disk_close | 9 | cdc_fcs_id | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Cash_disk_close | 10 | cdc_trans_value | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Cash_disk_close | 11 | cdc_notice | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_disk_close | 12 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Cash_disk_close | 13 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Cash_disk_close | 14 | last_gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Checks | 1 | ch_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Checks | 2 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Checks | 3 | Flag | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Checks | 4 | out_in | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Checks | 5 | ch_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Checks | 6 | ch_date_created | smalldatetime | 4 | 16 | 0 | True | False |  | 0 |
| dbo | Checks | 7 | ch_valid_date | smalldatetime | 4 | 16 | 0 | True | False |  | 0 |
| dbo | Checks | 8 | ch_status | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Checks | 9 | ch_status_change_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Checks | 10 | ch_expenses | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Checks | 11 | name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Checks | 12 | cashed | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Checks | 13 | gf_id_cash | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Checks | 14 | insert_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Checks | 15 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Checks | 16 | update_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Checks | 17 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Co_bank | 1 | bank_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Co_bank | 2 | bank_code | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Co_bank | 3 | bank_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Co_bank | 4 | bank_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Co_bank | 5 | bank_address | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Co_bank | 6 | bank_tel | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Co_bank | 7 | insert_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Co_bank | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Co_bank | 9 | update_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Co_bank | 10 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | co_inf | 1 | id | decimal | 9 | 10 | 0 | False | True |  | 0 |
| dbo | co_inf | 2 | com_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 3 | com_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 4 | idl | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 5 | ide | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 6 | owner | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 7 | manegar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 8 | tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 9 | fax | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 10 | address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 11 | up_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | co_inf | 12 | uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 13 | s_print_type | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | co_inf | 14 | s_intro | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 15 | s_co_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 16 | s_co_tel | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 17 | s_finish | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 18 | s_idl | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 19 | s_ide | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 20 | s_cust | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | co_inf | 21 | s_emp | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | co_inf | 22 | mini_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | co_inf | 23 | num_of_copy | int | 4 | 10 | 0 | True | False | (1) | 0 |
| dbo | co_inf | 24 | bar_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 25 | bar_tel | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 26 | p_bar_name | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | co_inf | 27 | p_bar_tel | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | co_inf | 28 | bar_type | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | co_inf | 29 | bar_size | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | co_inf | 30 | syndicate_id | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | co_inf | 31 | branch_id | int | 4 | 10 | 0 | True | False | (0) | 0 |
| dbo | co_inf | 32 | master_branch_id | int | 4 | 10 | 0 | True | False | (0) | 0 |
| dbo | co_inf | 33 | logo | image | 16 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 34 | main_eg1 | image | 16 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 35 | main_eg2 | image | 16 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 36 | online_product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | co_inf | 37 | product_price_update_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | co_inf | 38 | product_update_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | co_inf | 39 | no_decimal | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | co_inf | 40 | no_exp | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | co_inf | 41 | auto_unsaved | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | co_inf | 42 | trans_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | company_Owner | 1 | coow_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | company_Owner | 2 | coow_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | company_Owner | 3 | coow_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | company_Owner | 4 | coow_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | company_Owner | 5 | tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | company_Owner | 6 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | company_Owner | 7 | address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | company_Owner | 8 | coow_current_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | company_Owner | 9 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | company_Owner | 10 | active | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | company_Owner | 11 | coow_start_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | company_Owner | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | company_Owner | 13 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | company_Owner | 14 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | company_Owner | 15 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Companys | 1 | company_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Companys | 2 | company_code | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Companys | 3 | co_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Companys | 4 | co_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Companys | 5 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Companys | 6 | tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Companys | 7 | address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Companys | 8 | deleted | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Companys | 9 | active | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Companys | 10 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Companys | 11 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 1 | customer_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Customer | 2 | customer_code | varchar | 25 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 3 | customer_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 4 | customer_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 5 | job_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 6 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 7 | tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 8 | address | varchar | 250 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 9 | customer_class_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Customer | 10 | customer_major | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Customer | 11 | active | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Customer | 12 | start_work_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Customer | 13 | customer_max_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Customer | 14 | customer_current_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Customer | 15 | customer_rate_pay | float | 8 | 53 | 0 | True | False | ((100)) | 0 |
| dbo | Customer | 16 | customer_house_no | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 17 | customer_pay_type | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Customer | 18 | customer_start_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Customer | 19 | deleted | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Customer | 20 | contract_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Customer | 21 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 22 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Customer | 23 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Customer | 24 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Customer | 25 | area_id | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Customer | 26 | sales_man | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Customer | 27 | sale_class_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Customer | 28 | sell_price_buy | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Customer | 29 | customer_disc_local | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Customer | 30 | customer_disc_import | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Customer | 31 | customer_insurance_code | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Customer_Area | 1 | area_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Customer_Area | 2 | area_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Customer_Area | 3 | area_name_ar | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Customer_Area | 4 | area_name_en | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Customer_Area | 5 | deleted | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Customer_Area | 6 | insert_uid | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Customer_Area | 7 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Customer_Area | 8 | update_uid | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Customer_Area | 9 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Customer_Class | 1 | customer_class_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Customer_Class | 2 | class_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Customer_Class | 3 | class_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Customer_Class | 4 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Customer_Class | 5 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | customer_contracts | 1 | contract_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | customer_contracts | 2 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | customer_contracts | 3 | contract_code | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | customer_contracts | 4 | contract_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | customer_contracts | 5 | max_bill_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | customer_contracts | 6 | bill_disc | decimal | 9 | 18 | 2 | True | False |  | 0 |
| dbo | customer_contracts | 7 | customer_pay_rate | decimal | 9 | 18 | 2 | True | False |  | 0 |
| dbo | customer_contracts | 8 | customer_pay_value | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | customer_contracts | 9 | bill_disc_rule | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | customer_contracts | 10 | company_pay_rule | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | customer_contracts | 11 | active | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | customer_contracts | 12 | product_disc | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | customer_contracts | 13 | local_product_disc | decimal | 9 | 18 | 2 | True | False |  | 0 |
| dbo | customer_contracts | 14 | imported_product_disc | decimal | 9 | 18 | 2 | True | False |  | 0 |
| dbo | customer_contracts | 15 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | customer_contracts | 16 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | customer_contracts | 17 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | customer_contracts | 18 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | DB_online_update_Error | 1 | error_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | DB_online_update_Error | 2 | trans_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | DB_online_update_Error | 3 | table_id | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | DB_online_update_Error | 4 | trans_type | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | DB_online_update_Error | 5 | trans | text | 16 | 0 | 0 | True | False |  | 0 |
| dbo | DB_online_update_Error | 6 | ex | text | 16 | 0 | 0 | True | False |  | 0 |
| dbo | DB_online_update_Error | 7 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | EMP_CONTROL | 1 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | EMP_CONTROL | 2 | A | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | EMP_CONTROL | 3 | A1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 4 | A2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 5 | A3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 6 | A4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 7 | A5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 8 | A6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 9 | A7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 10 | A8 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 11 | A9 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 12 | B | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 13 | B1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 14 | B2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 15 | B3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 16 | B4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 17 | B5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 18 | B6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 19 | B7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 20 | B8 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 21 | B9 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 22 | B10 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 23 | B11 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 24 | B12 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 25 | B13 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 26 | B14 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 27 | B15 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 28 | B16 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 29 | B17 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 30 | B18 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 31 | B19 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 32 | B20 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 33 | B21 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 34 | B22 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 35 | B23 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 36 | B24 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 37 | B25 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 38 | B26 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 39 | B27 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 40 | B28 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 41 | C | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 42 | C1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 43 | C2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 44 | C3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 45 | C4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 46 | C5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 47 | C6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 48 | C7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 49 | D | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 50 | D1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 51 | D2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 52 | D3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 53 | D4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 54 | D5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 55 | D6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 56 | D7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 57 | D8 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 58 | D9 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 59 | E | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 60 | E1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 61 | E2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 62 | E3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 63 | E4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 64 | E5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 65 | F | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 66 | F1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 67 | F2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 68 | F3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 69 | F4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 70 | F5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 71 | F6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 72 | F7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 73 | F8 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 74 | F9 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 75 | F10 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 76 | F11 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 77 | F12 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 78 | F13 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 79 | F14 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 80 | F15 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 81 | F16 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 82 | F17 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 83 | G | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 84 | GA | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 85 | GA1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 86 | GA2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 87 | GA3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 88 | GA4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 89 | GA5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 90 | GA6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 91 | G1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 92 | G2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 93 | G3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 94 | G4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 95 | G5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 96 | G6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 97 | G7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 98 | G8 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 99 | G9 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 100 | G10 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 101 | G11 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 102 | G12 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 103 | G13 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 104 | G14 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 105 | G15 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 106 | G16 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 107 | G17 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 108 | G18 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 109 | G19 | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | EMP_CONTROL | 110 | G20 | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | EMP_CONTROL | 111 | H | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 112 | H1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 113 | H2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 114 | I | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 115 | I1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 116 | I2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 117 | I3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 118 | I4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 119 | I5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 120 | I6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 121 | G21 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 122 | G22 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 123 | F18 | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | EMP_CONTROL | 124 | E6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 125 | E7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 126 | F19 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 127 | F20 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 128 | F21 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 129 | I7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 130 | I8 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 131 | I9 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 132 | I10 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 133 | I11 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 134 | I12 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 135 | I13 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 136 | I14 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 137 | I15 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 138 | I16 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 139 | I17 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 140 | I18 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 141 | B29 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 142 | G23 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 143 | D10 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 144 | G24 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 145 | A10 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 146 | B0 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 147 | F22 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 148 | F23 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 149 | E8 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 150 | B30 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 151 | B31 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 152 | J | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 153 | J1 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 154 | J2 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 155 | J3 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 156 | J4 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 157 | J5 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 158 | J6 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 159 | J7 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 160 | J8 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 161 | J9 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 162 | J10 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 163 | J11 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 164 | J12 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 165 | J13 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 166 | J14 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 167 | J15 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 168 | J16 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 169 | J17 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 170 | J18 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 171 | F24 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 172 | J19 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 173 | J20 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 174 | J21 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 175 | J22 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 176 | J23 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 177 | J24 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 178 | B32 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 179 | G25 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 180 | B33 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 181 | F25 | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 182 | G26 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 183 | G27 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 184 | G28 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 185 | G29 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 186 | G30 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 187 | D11 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 188 | f26 | char | 10 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 189 | f27 | char | 10 | 0 | 0 | True | False |  | 0 |
| dbo | EMP_CONTROL | 190 | I19 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 191 | I20 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 192 | I21 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 193 | B34 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 194 | F28 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 195 | B35 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 196 | J25 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | EMP_CONTROL | 197 | G31 | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 1 | emp_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Employee | 2 | emp_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 3 | emp_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 4 | emp_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 5 | emp_gender | varchar | 20 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Employee | 6 | job_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Employee | 7 | birth_date | smalldatetime | 4 | 16 | 0 | True | False |  | 0 |
| dbo | Employee | 8 | hire_date | smalldatetime | 4 | 16 | 0 | True | False |  | 0 |
| dbo | Employee | 9 | work_date | smalldatetime | 4 | 16 | 0 | True | False |  | 0 |
| dbo | Employee | 10 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 11 | home_tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 12 | address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 13 | card_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 14 | card_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee | 15 | card_place | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 16 | active | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Employee | 17 | max_disc_per | decimal | 9 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Employee | 18 | max_disc_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Employee | 19 | show_buy | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Employee | 20 | show_cash_disk_history | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Employee | 21 | show_total_sales_report | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Employee | 22 | use_compu | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Employee | 23 | username | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 24 | pass | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 25 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee | 26 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 27 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee | 28 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee | 29 | deleted | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Employee | 30 | salary_typ | varchar | 20 | 0 | 0 | True | False | ('month') | 0 |
| dbo | Employee | 31 | basic_salary | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Employee | 32 | more_salary | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Employee | 33 | emp_cust_max_money | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 34 | emp_add_product | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 35 | emp_edit_product | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 36 | emp_r_sale_date | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 37 | emp_r_sale_bill_num | int | 4 | 10 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 38 | emp_add_cust | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 39 | emp_edit_cust | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 40 | emp_del_cust | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 41 | emp_commission1 | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 42 | emp_commission2 | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 43 | emp_edit_sell_price | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 44 | absence_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Employee | 45 | allaw_r_sale | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 46 | numof_customer | int | 4 | 10 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 47 | emp_show_money | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 48 | emp_change_cash_disk | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 49 | allaw_sale_credit | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Employee | 50 | allaw_un_sale | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Employee | 51 | allaw_sale_delivery | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Employee | 52 | cash_advance | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Employee | 53 | allaw_save_cash_credit | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee | 54 | emp_del_vendor | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Employee | 55 | emp_del_product | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Employee_absence_money | 1 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_absence_money | 2 | emp_absence_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_absence_money | 3 | month_salary | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_absence_money | 4 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_absence_money | 5 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_absence_money | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_cash_advance | 1 | cash_advance_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Employee_cash_advance | 2 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_cash_advance | 3 | cash_advance | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Employee_cash_advance | 4 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_cash_advance | 5 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_cash_advance | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_cash_advance | 7 | type | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Employee_commission | 1 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_commission | 2 | emp_commission | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_commission | 3 | month_salary | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_commission | 4 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_commission | 5 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_commission | 6 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_custody_money | 1 | custody_money_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_custody_money | 2 | type | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_custody_money | 3 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_custody_money | 4 | custody_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Employee_custody_money | 5 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_custody_money | 6 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_custody_money | 7 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_daily_time | 1 | emp_code | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_daily_time | 2 | start_end | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 3 | Saturday | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 4 | Sunday | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 5 | Monday | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 6 | Tuesday | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 7 | Wednesday | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 8 | Thursday | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 9 | Friday | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 10 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_daily_time | 11 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_daily_time | 12 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_daily_time | 13 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_deduction | 1 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_deduction | 2 | emp_deduction | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_deduction | 3 | month_salary | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_deduction | 4 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_deduction | 5 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_deduction | 6 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_over_commission | 1 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_over_commission | 2 | emp_over_commission | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_over_commission | 3 | month_salary | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_over_commission | 4 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_over_commission | 5 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_over_commission | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_perks | 1 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_perks | 2 | emp_perks | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Employee_perks | 3 | month_salary | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_perks | 4 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_perks | 5 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_perks | 6 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_perks | 7 | perks_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_salary | 1 | salary_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Employee_salary | 2 | emp_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Employee_salary | 3 | state | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_salary | 4 | basic_salary | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_salary | 5 | emp_commission | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_salary | 6 | emp_over_commission | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_salary | 7 | emp_deduction | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_salary | 8 | emp_absence_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_salary | 9 | total | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Employee_salary | 10 | month_salary | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_salary | 11 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_salary | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_salary | 13 | cash_advance | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Employee_work_time | 1 | id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Employee_work_time | 2 | employee_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Employee_work_time | 3 | day_start | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_work_time | 4 | daily_start | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_work_time | 5 | day_end | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_work_time | 6 | daily_end | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_work_time | 7 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Employee_work_time | 8 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_work_time | 9 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Employee_work_time | 10 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Employee_work_time | 11 | day_class | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Flag | 1 | f_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Flag | 2 | f_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Flag | 3 | f_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_branches | 1 | gb_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Gedo_branches | 2 | gf_id | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_branches | 3 | Flag | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_branches | 4 | gb_type | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Gedo_branches | 5 | branch_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_branches | 6 | gb_for_him | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Gedo_branches | 7 | gb_for_me | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Gedo_branches | 8 | total | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Gedo_branches | 9 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Gedo_branches | 10 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_customers | 1 | gc_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Gedo_customers | 2 | gf_id | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_customers | 3 | Flag | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_customers | 4 | gc_type | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Gedo_customers | 5 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_customers | 6 | gc_for_him | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_customers | 7 | gc_for_me | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_customers | 8 | total | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_customers | 9 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Gedo_customers | 10 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_customers | 11 | notes | varchar | 150 | 0 | 0 | True | False | ('-') | 0 |
| dbo | Gedo_Dividends_paied | 1 | dividends_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Gedo_Dividends_paied | 2 | coow_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_Dividends_paied | 3 | yaer_id | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_Dividends_paied | 4 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_Dividends_paied | 5 | paied_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_Dividends_paied | 6 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Dividends_paied | 7 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Gedo_employee | 1 | ge_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Gedo_employee | 2 | gf_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_employee | 3 | flag | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_employee | 4 | ge_type | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_employee | 5 | emp_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_employee | 6 | ge_for_him | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_employee | 7 | ge_for_me | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_employee | 8 | total | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_employee | 9 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_employee | 10 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Gedo_Financial | 1 | gf_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Gedo_Financial | 2 | gf_code | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 3 | gf_gedo_type | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 4 | gf_value | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Gedo_Financial | 5 | gf_from_type | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 6 | gf_from_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 7 | gf_to_type | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 8 | gf_to_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 9 | gf_notes | varchar | 250 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 10 | gf_computer | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 11 | gf_actual_cashier | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 12 | gf_form_type | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 13 | insert_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 14 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Gedo_Financial | 15 | update_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Financial | 16 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Gedo_Fixed_Assets | 1 | gfa_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 2 | gf_id | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 3 | Flag | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 4 | gfa_type | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 5 | account_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 6 | gfa_for_him | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 7 | gfa_for_me | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 8 | total | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 9 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Gedo_Fixed_Assets | 10 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_installment | 1 | gi_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Gedo_installment | 2 | f_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_installment | 3 | flag | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_installment | 4 | gi_type | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Gedo_installment | 5 | cu_id | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Gedo_installment | 6 | gi_for_him | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_installment | 7 | gi_for_me | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_installment | 8 | total | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_installment | 9 | insert_uid | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_installment | 10 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Gedo_Vendors | 1 | gv_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Gedo_Vendors | 2 | gf_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Vendors | 3 | Flag | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Gedo_Vendors | 4 | gv_type | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Gedo_Vendors | 5 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Gedo_Vendors | 6 | gv_for_him | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_Vendors | 7 | gv_for_me | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Gedo_Vendors | 8 | total | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Gedo_Vendors | 9 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Gedo_Vendors | 10 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Gedo_Vendors | 11 | notes | varchar | 150 | 0 | 0 | True | False | ('-') | 0 |
| dbo | installment | 1 | cu_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | installment | 2 | cu_name | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 3 | cu_code | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 4 | cu_tel | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 5 | cu_address | varchar | 200 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 6 | cu_man_name | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 7 | cu_man_code | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 8 | cu_man_tel | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 9 | cu_man_address | varchar | 200 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 10 | cu_total | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | installment | 11 | cu_start | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | installment | 12 | cu_end | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | installment | 13 | cu_month_num | int | 4 | 10 | 0 | True | False | (1) | 0 |
| dbo | installment | 14 | cu_month_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | installment | 15 | cu_sth_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | installment | 16 | cu_emp | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | installment | 17 | cu_current_credit | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | installment | 18 | insert_uid | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | installment | 19 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | installment | 20 | notes | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | installment_state | 1 | id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | installment_state | 2 | details_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | installment_state | 3 | cu_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | installment_state | 4 | state | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | installment_state | 5 | pay_month | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | installment_state | 6 | installment_value | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | installment_state | 7 | insert_uid | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | installment_state | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | installment_state | 9 | update_uid | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | installment_state | 10 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Jobs | 1 | job_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Jobs | 2 | job_code | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Jobs | 3 | job_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Jobs | 4 | job_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Jobs | 5 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Jobs | 6 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Jobs | 7 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Jobs | 8 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | News_bar | 1 | id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | News_bar | 2 | news_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | News_bar | 3 | news | varchar | 300 | 0 | 0 | True | False |  | 0 |
| dbo | News_bar | 4 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | News_bar | 5 | syndicate_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | News_bar | 6 | company_id | char | 1 | 0 | 0 | True | False | (1) | 0 |
| dbo | News_bar | 7 | news_insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | News_bar | 8 | deleted | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | News_bar | 9 | deleted_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Order_details | 1 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Order_details | 2 | order_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Order_details | 3 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Order_details | 4 | amount | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Order_details | 5 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Order_details | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Order_details | 7 | product_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Order_details | 8 | product_disc | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Order_details | 9 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Order_details | 10 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Order_details | 11 | buy_amount | decimal | 9 | 18 | 2 | True | False | ((0)) | 0 |
| dbo | Order_header | 1 | order_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Order_header | 2 | order_class | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Order_header | 3 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Order_header | 4 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Order_header | 5 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Order_header | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Order_header | 7 | buy_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Order_header | 8 | product_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Product_Amount | 1 | store_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Product_Amount | 2 | product_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Product_Amount | 3 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Product_Amount | 4 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Amount | 5 | amount | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Product_Amount | 6 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Amount | 7 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Amount | 8 | tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Amount | 9 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_Amount | 10 | insert_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Amount | 11 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_Amount | 12 | update_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Amount | 13 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_Amount | 14 | Product_update | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Product_Amount | 15 | Product_update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_Amount | 16 | pa_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Product_amount_Change | 1 | id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Product_amount_Change | 2 | counter_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_Change | 3 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_Change | 4 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_Change | 5 | old_amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Product_amount_Change | 6 | new_amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Product_amount_Change | 7 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_Change | 8 | form_type | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Product_amount_Change | 9 | form_notice | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_amount_Change | 10 | insert_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Product_amount_Change | 11 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_Change | 12 | sell_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Product_amount_Change | 13 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Product_amount_Change | 14 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Product_amount_Change | 15 | vendor_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Product_amount_Change | 16 | in_type | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Product_amount_reg_update | 1 | id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_amount_reg_update | 2 | paru_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 3 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 4 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 5 | counter_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 6 | old_amount | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 7 | new_amount | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 8 | new_exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 9 | old_exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 10 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 11 | tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 12 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 13 | store_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 14 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 15 | product_unit | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 16 | notes | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 17 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_reg_update | 18 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_update | 1 | id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_amount_update | 2 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 3 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 4 | counter_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 5 | old_amount | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 6 | new_amount | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 7 | new_exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_update | 8 | old_exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_update | 9 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_amount_update | 10 | tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_amount_update | 11 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_amount_update | 12 | store_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_amount_update | 13 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 14 | product_unit | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 15 | notes | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 16 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Product_amount_update | 17 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_Changes | 1 | product_change_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_Changes | 2 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Changes | 3 | class | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Changes | 4 | sell_price_old | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Changes | 5 | buy_price_old | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Changes | 6 | tax_price_old | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Changes | 7 | unit1_2_old | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Changes | 8 | unit1_3_old | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Changes | 9 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Changes | 10 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Changes | 11 | tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Changes | 12 | unit1_2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Changes | 13 | unit1_3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Changes | 14 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Changes | 15 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Product_description | 1 | pd_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_description | 2 | pd_code | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Product_description | 3 | pd_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_description | 4 | pd_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_description | 5 | deleted | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Product_description | 6 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_description | 7 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Dose | 1 | dose_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_Dose | 2 | dose_code | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Dose | 3 | dose_name_ar | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Dose | 4 | dose_name_en | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Dose | 5 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Product_Dose | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Product_Dose | 7 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_groups | 1 | group_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_groups | 2 | group_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Product_groups | 3 | group_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_groups | 4 | group_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_groups | 5 | deleted | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Product_groups | 6 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_groups | 7 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 1 | product_change_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 2 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 3 | class | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 4 | sell_price_old | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_online_Changes | 5 | buy_price_old | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_online_Changes | 6 | tax_price_old | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_online_Changes | 7 | unit1_2_old | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 8 | unit1_3_old | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 9 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_online_Changes | 10 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_online_Changes | 11 | tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_online_Changes | 12 | unit1_2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 13 | unit1_3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 14 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_online_Changes | 15 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Product_price_change | 1 | price_change_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_price_change | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_price_change | 3 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_price_change | 4 | counter_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_price_change | 5 | old_buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_price_change | 6 | old_tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_price_change | 7 | new_buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_price_change | 8 | new_tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_price_change | 9 | product_amount | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_price_change | 10 | unit_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_price_change | 11 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_price_change | 12 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Product_units | 1 | unit_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_units | 2 | unit_code | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Product_units | 3 | unit_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_units | 4 | unit_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Product_units | 5 | deleted | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Product_units | 6 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Product_units | 7 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Vendor | 1 | PV_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Product_Vendor | 2 | product_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Product_Vendor | 3 | vendor_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Product_Vendor | 4 | PV_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Product_Vendor | 5 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Vendor | 6 | tax_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Vendor | 7 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Product_Vendor | 8 | product_disc1 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Vendor | 9 | product_disc2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Vendor | 10 | product_disc3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Product_Vendor | 11 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Product_Vendor | 12 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 1 | product_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Products | 2 | product_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 3 | product_fast_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 4 | product_int_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 5 | product_name_ar | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 6 | product_name_en | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 7 | product_scientific_name | nvarchar | 400 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 8 | product_drug | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 9 | company_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 10 | product_has_expire | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 11 | site_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 12 | product_buy_number | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 13 | product_big_number | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 14 | product_small_number | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 15 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Products | 16 | product_disc1 | decimal | 9 | 10 | 0 | True | False | ((0)) | 0 |
| dbo | Products | 17 | product_disc2 | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Products | 18 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Products | 19 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Products | 20 | deleted | char | 1 | 0 | 0 | True | False | ((1)) | 0 |
| dbo | Products | 21 | active | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 22 | product_unit1 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 23 | product_unit2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 24 | product_unit3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 25 | product_unit1_2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 26 | product_unit1_3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 27 | group_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 28 | pd_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 29 | product_print_barcode | int | 4 | 10 | 0 | False | False |  | 0 |
| dbo | Products | 30 | product_allow_disc | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Products | 31 | product_max_disc | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Products | 32 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Products | 33 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 34 | up_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Products | 35 | up_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 36 | notes | varchar | 300 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 37 | product_minus | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 38 | product_made | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 39 | product_int_code1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 40 | product_int_code2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 41 | product_int_code3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 42 | product_int_code4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 43 | product_sale_unit | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 44 | product_unit1_sale | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products | 45 | unit2_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Products | 46 | unit3_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Products | 47 | sell_clause | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Products | 48 | unit2_sell_price_clause | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Products | 49 | unit3_sell_price_clause | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Products | 50 | amount_zero | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Products | 51 | product_int_code5 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 52 | product_int_code6 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 53 | product_int_code7 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 54 | product_int_code8 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 55 | product_int_code9 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 56 | product_int_code10 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 57 | product_int_code11 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 58 | product_int_code12 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 59 | product_int_code13 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 60 | product_int_code14 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products | 61 | no_print_name | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Products_online | 1 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Products_online | 2 | product_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 3 | product_fast_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 4 | product_int_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 5 | product_name_ar | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 6 | product_name_en | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 7 | product_scientific_name | nvarchar | 400 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 8 | product_drug | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Products_online | 9 | company_id | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Products_online | 10 | product_has_expire | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Products_online | 11 | site_id | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Products_online | 12 | product_buy_number | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products_online | 13 | product_big_number | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Products_online | 14 | product_small_number | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Products_online | 15 | sell_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Products_online | 16 | product_disc1 | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Products_online | 17 | product_disc2 | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Products_online | 18 | tax_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Products_online | 19 | buy_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Products_online | 20 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Products_online | 21 | active | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Products_online | 22 | product_unit1 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products_online | 23 | product_unit2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products_online | 24 | product_unit3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products_online | 25 | product_unit1_2 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products_online | 26 | product_unit1_3 | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products_online | 27 | group_id | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Products_online | 28 | pd_id | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Products_online | 29 | product_print_barcode | int | 4 | 10 | 0 | False | False |  | 0 |
| dbo | Products_online | 30 | product_allow_disc | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Products_online | 31 | product_max_disc | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Products_online | 32 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Products_online | 33 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 34 | up_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Products_online | 35 | up_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 36 | notes | varchar | 300 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 37 | product_minus | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Products_online | 38 | product_made | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Products_online | 39 | product_int_code1 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 40 | product_int_code2 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 41 | product_int_code3 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 42 | product_int_code4 | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Products_online | 43 | product_sale_unit | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Products_online | 44 | product_unit1_sale | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Products_online | 45 | unit2_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Products_online | 46 | unit3_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Products_online | 47 | amount_zero | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Purchase_details | 1 | details_id | decimal | 9 | 18 | 0 | False | False | ((0)) | 1 |
| dbo | Purchase_details | 2 | purchase_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Purchase_details | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Purchase_details | 4 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Purchase_details | 5 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Purchase_details | 6 | amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 7 | bouns | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 8 | sell_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 9 | buy_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 10 | gain_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 11 | tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 12 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Purchase_details | 13 | back_amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 14 | back_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 15 | back_bouns | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 16 | back_tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 17 | back_details_1 | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 18 | back_details_2 | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_details | 19 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Purchase_details | 20 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Purchase_details | 21 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Purchase_details | 22 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Purchase_details | 23 | co_tax_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Purchase_header | 1 | purchase_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Purchase_header | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 3 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 4 | order_id | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Purchase_header | 5 | class | varchar | 2 | 0 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 6 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 7 | total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Purchase_header | 8 | bill_disc_per | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 9 | bill_disc_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Purchase_header | 10 | bill_other_expenses | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Purchase_header | 11 | cashier_id | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 12 | bill_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 13 | bill_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Purchase_header | 14 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Purchase_header | 15 | total_back | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Purchase_header | 16 | total_after_back | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Purchase_header | 17 | notes | text | 16 | 0 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 18 | gf_id | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Purchase_header | 19 | back_number | varchar | 20 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Purchase_header | 20 | insert_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 21 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Purchase_header | 22 | update_uid | varchar | 10 | 0 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 23 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Purchase_header | 24 | sell_back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Purchase_header | 25 | man_back_details | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 26 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Purchase_header | 27 | bill_tax | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Run_Backup | 1 | job_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Run_Backup | 2 | job_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Run_Backup | 3 | job_bath | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Run_Backup | 4 | every_hour | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Run_Backup | 5 | del_backup | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Run_Backup | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Run_Backup | 7 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sale_classes | 1 | sale_class_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Sale_classes | 2 | sale_class_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sale_classes | 3 | sale_class_name | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Sale_classes | 4 | insert_uid | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sale_classes | 5 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_delivery_del_details | 1 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Sales_delivery_del_details | 2 | sales_delivery_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Sales_delivery_del_details | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_delivery_del_details | 4 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_delivery_del_details | 5 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_delivery_del_details | 6 | amount | float | 8 | 53 | 0 | False | False |  | 0 |
| dbo | Sales_delivery_del_details | 7 | sale_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_details | 8 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_del_details | 9 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_del_details | 10 | disc_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_details | 11 | disc_per | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_details | 12 | total_sell | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_del_details | 13 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_details | 14 | insert_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_delivery_del_details | 15 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_details | 16 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_delivery_del_header | 1 | sales_delivery_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Sales_delivery_del_header | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 3 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 4 | class | int | 4 | 10 | 0 | True | False | ((3)) | 0 |
| dbo | Sales_delivery_del_header | 5 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 6 | total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 7 | total_after_disc | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 8 | total_bill_net | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 9 | total_disc_per | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 10 | total_disc_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 11 | customer_disc_per | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 12 | bill_cash | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 13 | cashier_id | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 14 | notes | varchar | 200 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 15 | bill_other_expenses | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 16 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 17 | contract_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 18 | major_customer_part | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 19 | bill_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 20 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Sales_delivery_del_header | 21 | bill_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 22 | compu_name | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 23 | cashier_disk_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 24 | insert_uid | varchar | 20 | 0 | 0 | True | False | (getdate()) | 0 |
| dbo | Sales_delivery_del_header | 25 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_delivery_del_header | 26 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 27 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 28 | sale_class | int | 4 | 10 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_delivery_del_header | 29 | ticket_name | char | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 30 | ticket_id | char | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_del_header | 31 | ticket_num | char | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_details | 1 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Sales_delivery_details | 2 | sales_delivery_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Sales_delivery_details | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_delivery_details | 4 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_delivery_details | 5 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_delivery_details | 6 | amount | float | 8 | 53 | 0 | False | False |  | 0 |
| dbo | Sales_delivery_details | 7 | sale_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_details | 8 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_details | 9 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_details | 10 | disc_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_delivery_details | 11 | disc_per | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_delivery_details | 12 | total_sell | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_details | 13 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Sales_delivery_details | 14 | back_amount | float | 8 | 53 | 0 | True | False | (0) | 0 |
| dbo | Sales_delivery_details | 15 | back_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_delivery_details | 16 | back_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_details | 17 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_details | 18 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_delivery_details | 19 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_details | 20 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_delivery_header | 1 | sales_delivery_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Sales_delivery_header | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 3 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 4 | class | int | 4 | 10 | 0 | True | False | ((3)) | 0 |
| dbo | Sales_delivery_header | 5 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 6 | total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_header | 7 | total_after_disc | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_header | 8 | total_bill_net | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_delivery_header | 9 | total_disc_per | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 10 | total_disc_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 11 | customer_disc_per | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 12 | bill_cash | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 13 | cashier_id | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 14 | notes | varchar | 200 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 15 | bill_other_expenses | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 16 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 17 | contract_id | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 18 | major_customer_part | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 19 | bill_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 20 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Sales_delivery_header | 21 | bill_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_delivery_header | 22 | compu_name | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 23 | cashier_disk_id | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 24 | insert_uid | varchar | 20 | 0 | 0 | True | False | (getdate()) | 0 |
| dbo | Sales_delivery_header | 25 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_delivery_header | 26 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 27 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_delivery_header | 28 | sale_class | int | 4 | 10 | 0 | True | False | (0) | 0 |
| dbo | Sales_delivery_header | 29 | ticket_name | char | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 30 | ticket_id | char | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_delivery_header | 31 | ticket_num | char | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_details | 1 | sales_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Sales_details | 2 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Sales_details | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_details | 4 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_details | 5 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_details | 6 | amount | float | 8 | 53 | 0 | False | False |  | 0 |
| dbo | Sales_details | 7 | sale_unit_change | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Sales_details | 8 | sale_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_details | 9 | sell_price | money | 8 | 19 | 4 | False | False |  | 0 |
| dbo | Sales_details | 10 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_details | 11 | disc_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_details | 12 | disc_per | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Sales_details | 13 | total_sell | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_details | 14 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Sales_details | 15 | back_amount | float | 8 | 53 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_details | 16 | back_unit_change | decimal | 9 | 18 | 0 | True | False | ((1)) | 0 |
| dbo | Sales_details | 17 | back_price | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_details | 18 | back_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_details | 19 | back_gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_details | 20 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_details | 21 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_details | 22 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_details | 23 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_details | 24 | sales_details_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Sales_details_Temp | 1 | details_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_details_Temp | 2 | sales_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_details_Temp | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_details_Temp | 4 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Sales_details_Temp | 5 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_details_Temp | 6 | amount | float | 8 | 53 | 0 | False | False |  | 0 |
| dbo | Sales_details_Temp | 7 | sale_unit_change | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Sales_details_Temp | 8 | sale_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_details_Temp | 9 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_details_Temp | 10 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_details_Temp | 11 | disc_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_details_Temp | 12 | disc_per | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_details_Temp | 13 | total_sell | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_details_Temp | 14 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Sales_details_Temp | 15 | back_amount | float | 8 | 53 | 0 | True | False | (0) | 0 |
| dbo | Sales_details_Temp | 16 | back_unit_change | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Sales_details_Temp | 17 | back_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_details_Temp | 18 | back_unit | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_details_Temp | 19 | back_gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_details_Temp | 20 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_details_Temp | 21 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_details_Temp | 22 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_details_Temp | 23 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_header | 1 | sales_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Sales_header | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header | 3 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header | 4 | class | int | 4 | 10 | 0 | True | False | ('0') | 0 |
| dbo | Sales_header | 5 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_header | 6 | bill_money_befor | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_header | 7 | total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_header | 8 | total_after_disc | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_header | 9 | total_bill_net | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_header | 10 | total_disc_per | decimal | 9 | 18 | 3 | True | False | ((0)) | 0 |
| dbo | Sales_header | 11 | total_disc_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_header | 12 | total_product_disc | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_header | 13 | customer_disc_per | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_header | 14 | bill_cash | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_header | 15 | cashier_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header | 16 | notes | varchar | 200 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header | 17 | bill_other_expenses | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_header | 18 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header | 19 | contract_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_header | 20 | major_customer_part | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_header | 21 | bill_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header | 22 | back | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Sales_header | 23 | bill_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_header | 24 | compu_name | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header | 25 | cashier_disk_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header | 26 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header | 27 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_header | 28 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header | 29 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_header | 30 | cust_name | varchar | 75 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header | 31 | sale_class | int | 4 | 10 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_header | 32 | network_id | decimal | 9 | 18 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_header | 33 | network_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_header | 34 | money_change | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Sales_header | 35 | delivery_man_id | decimal | 5 | 8 | 0 | True | False | ((0)) | 0 |
| dbo | Sales_header | 36 | ticket_name | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header | 37 | ticket_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header | 38 | ticket_num | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 1 | sales_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | Sales_header_Temp | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 3 | customer_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 4 | class | int | 4 | 10 | 0 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 5 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 6 | bill_money_befor | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_header_Temp | 7 | total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_header_Temp | 8 | total_after_disc | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_header_Temp | 9 | total_bill_net | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Sales_header_Temp | 10 | total_disc_per | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 11 | total_disc_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 12 | total_product_disc | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 13 | customer_disc_per | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 14 | bill_cash | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 15 | cashier_id | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 16 | notes | varchar | 200 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 17 | bill_other_expenses | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 18 | gf_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 19 | contract_id | decimal | 9 | 18 | 0 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 20 | major_customer_part | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 21 | bill_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 22 | back | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Sales_header_Temp | 23 | bill_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_header_Temp | 24 | compu_name | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 25 | cashier_disk_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 26 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 27 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sales_header_Temp | 28 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 29 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Sales_header_Temp | 30 | cust_name | varchar | 75 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 31 | ticket_name | char | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 32 | ticket_id | char | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sales_header_Temp | 33 | ticket_num | char | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Shortcoming | 1 | id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Shortcoming | 2 | class | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Shortcoming | 3 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Shortcoming | 4 | general | char | 1 | 0 | 0 | True | False | (0) | 0 |
| dbo | Shortcoming | 5 | notes | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Shortcoming | 6 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Shortcoming | 7 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Shortcoming | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Shortcoming | 9 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Shortcoming | 10 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Shortcoming | 11 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Shortcoming | 12 | amount | float | 8 | 53 | 0 | True | False | (0) | 0 |
| dbo | Sites | 1 | site_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Sites | 2 | site_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Sites | 3 | site_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Sites | 4 | site_full_name | varchar | 150 | 0 | 0 | True | False |  | 0 |
| dbo | Sites | 5 | site_major | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Sites | 6 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Sites | 7 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Sites | 8 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Start_stock_details | 1 | details_id | decimal | 9 | 18 | 0 | False | False | (0) | 1 |
| dbo | Start_stock_details | 2 | sstock_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Start_stock_details | 3 | product_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Start_stock_details | 4 | counter_id | decimal | 9 | 18 | 0 | False | False |  | 0 |
| dbo | Start_stock_details | 5 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Start_stock_details | 6 | amount | float | 8 | 53 | 0 | True | False | (0) | 0 |
| dbo | Start_stock_details | 7 | sell_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Start_stock_details | 8 | buy_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Start_stock_details | 9 | gain_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Start_stock_details | 10 | tax_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Start_stock_details | 11 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Start_stock_details | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Start_stock_details | 13 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Start_stock_details | 14 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Start_stock_details | 15 | unit_id | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Start_stock_details | 16 | unit_change | decimal | 9 | 18 | 0 | True | False | (1) | 0 |
| dbo | Start_stock_header | 1 | sstock_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Start_stock_header | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Start_stock_header | 3 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Start_stock_header | 4 | total_bill | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Start_stock_header | 5 | cashier_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Start_stock_header | 6 | notes | text | 16 | 0 | 0 | True | False |  | 0 |
| dbo | Start_stock_header | 7 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Start_stock_header | 8 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Start_stock_header | 9 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Start_stock_header | 10 | update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Store_convert_details | 1 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Store_convert_details | 2 | store_convert_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Store_convert_details | 3 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Store_convert_details | 4 | counter_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Store_convert_details | 5 | amount | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Store_convert_details | 6 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Store_convert_details | 7 | unit_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Store_convert_details | 8 | sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Store_convert_details | 9 | buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Store_convert_details | 10 | insert_uid | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Store_convert_details | 11 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Store_convert_header | 1 | store_convert_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Store_convert_header | 2 | from_store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Store_convert_header | 3 | to_store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Store_convert_header | 4 | total_sell_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Store_convert_header | 5 | total_buy_price | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Store_convert_header | 6 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Store_convert_header | 7 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Store_convert_header | 8 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Store_convert_header | 9 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Stores | 1 | store_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Stores | 2 | store_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Stores | 3 | store_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Stores | 4 | store_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Stores | 5 | active | char | 1 | 0 | 0 | True | False | ('0') | 0 |
| dbo | Stores | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Stores | 7 | insert_uid | varchar | 9 | 0 | 0 | True | False |  | 0 |
| dbo | Stores | 8 | start_update_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Temp_Purchase_details | 1 | details_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Temp_Purchase_details | 2 | temp_purchase_id | decimal | 9 | 18 | 0 | False | False |  | 1 |
| dbo | Temp_Purchase_details | 3 | product_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_details | 4 | exp_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Temp_Purchase_details | 5 | amount | float | 8 | 53 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_details | 6 | bouns | float | 8 | 53 | 0 | True | False | (0) | 0 |
| dbo | Temp_Purchase_details | 7 | sell_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Temp_Purchase_details | 8 | buy_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Temp_Purchase_details | 9 | gain_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Temp_Purchase_details | 10 | tax_price | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Temp_Purchase_details | 11 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_details | 12 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Temp_Purchase_header | 1 | temp_purchase_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Temp_Purchase_header | 2 | store_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_header | 3 | vendor_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_header | 4 | class | varchar | 2 | 0 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_header | 5 | product_number | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_header | 6 | total_bill | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Temp_Purchase_header | 7 | bill_disc_per | float | 8 | 53 | 0 | True | False | (0) | 0 |
| dbo | Temp_Purchase_header | 8 | bill_disc_money | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Temp_Purchase_header | 9 | bill_other_expenses | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Temp_Purchase_header | 10 | bill_number | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_header | 11 | bill_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Temp_Purchase_header | 12 | notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_header | 13 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Temp_Purchase_header | 14 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Temp_Purchase_header | 15 | bill_tax | money | 8 | 19 | 4 | True | False | (0) | 0 |
| dbo | Tuning_accounts | 1 | Tuning_accounts_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Tuning_accounts | 2 | class | char | 1 | 0 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts | 3 | who_class | int | 4 | 10 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts | 4 | who_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts | 5 | Tuning_accounts_reason_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts | 6 | Tuning_accounts_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Tuning_accounts | 7 | notes | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts | 8 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts | 9 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Tuning_accounts_reason | 1 | Tuning_accounts_reason_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Tuning_accounts_reason | 2 | Tuning_accounts_reason_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts_reason | 3 | Tuning_accounts_reason_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts_reason | 4 | deleted | char | 1 | 0 | 0 | True | False | (1) | 0 |
| dbo | Tuning_accounts_reason | 5 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts_reason | 6 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Tuning_accounts_reason | 7 | update_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Tuning_accounts_reason | 8 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | user_login | 1 | lu_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | user_login | 2 | u_id | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | user_login | 3 | start_time | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | user_login | 4 | end_time | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | user_login | 5 | compu_name | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 1 | vendor_id | decimal | 9 | 18 | 0 | False | True |  | 1 |
| dbo | Vendor | 2 | vendor_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 3 | vendor_name_ar | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 4 | vendor_name_en | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 5 | tel | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 6 | mobile | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 7 | address | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 8 | company_code | varchar | 20 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 9 | vendor_max_money | money | 8 | 19 | 4 | True | False |  | 0 |
| dbo | Vendor | 10 | vendor_current_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Vendor | 11 | deleted | char | 1 | 0 | 0 | True | False | ('1') | 0 |
| dbo | Vendor | 12 | active | char | 1 | 0 | 0 | True | False | ((0)) | 0 |
| dbo | Vendor | 13 | vendor_start_money | money | 8 | 19 | 4 | True | False | ((0)) | 0 |
| dbo | Vendor | 14 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | Vendor | 15 | insert_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Vendor | 16 | update_uid | decimal | 9 | 18 | 0 | True | False |  | 0 |
| dbo | Vendor | 17 | update_date | datetime | 8 | 23 | 3 | True | False |  | 0 |
| dbo | Vendor | 18 | emp_tel | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 19 | emp_tel_details | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 20 | emp_area_manegar | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 21 | emp_area_manegar_details | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 22 | emp_deliv | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 23 | emp_deliv_details | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 24 | emp_get_money | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 25 | emp_get_money_details | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 26 | ven_notes | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | Vendor | 27 | ven_return | varchar | 100 | 0 | 0 | True | False |  | 0 |
| dbo | versions | 1 | ver_id | decimal | 9 | 18 | 0 | False | True |  | 0 |
| dbo | versions | 2 | ver_code | varchar | 50 | 0 | 0 | True | False |  | 0 |
| dbo | versions | 3 | insert_date | datetime | 8 | 23 | 3 | True | False | (getdate()) | 0 |
| dbo | versions | 4 | insert_uid | varchar | 20 | 0 | 0 | True | False |  | 0 |

## Indexes and keys

| schema_name | table_name | index_name | type_desc | is_unique | is_primary_key | is_unique_constraint | index_columns |
| --- | --- | --- | --- | --- | --- | --- | --- |
| dbo | Account_Tree | PK_F_Account_Chart | CLUSTERED | True | True | False | account_id |
| dbo | Back_purchase_details | PK_Back_purchase_details | CLUSTERED | True | True | False | back_purchase_id, details_id |
| dbo | Back_purchase_header | PK_Back_purchase_header | CLUSTERED | True | True | False | back_purchase_id |
| dbo | Branch_money_convert | PK_Branch_money_convert | CLUSTERED | True | True | False | branch_money_id, from_branch_id |
| dbo | Branch_money_order | PK_Branch_money_order | CLUSTERED | True | True | False | bill_id, from_branch_id |
| dbo | Branch_order_details | PK_Branch_order_details_1 | CLUSTERED | True | True | False | from_branch_id, branch_order_id, details_id |
| dbo | Branch_order_header | IX_Branch_order_header | CLUSTERED | False | False | False | branch_order_id |
| dbo | Branch_order_header | PK_Branch_order_header | NONCLUSTERED | True | True | False | from_branch_id, bill_id |
| dbo | Branches | PK_Branches | CLUSTERED | True | True | False | branch_id |
| dbo | Branches_back_purchase_details | PK_Branches_back_purchase_details | CLUSTERED | True | True | False | branch_id, back_purchase_id, details_id |
| dbo | Branches_back_purchase_header | PK_Branches_back_purchase_header | CLUSTERED | True | True | False | branch_id, back_purchase_id |
| dbo | Branches_cash_depots | PK_Branches_cash_depots | CLUSTERED | True | True | False | branch_id, cash_depot_id |
| dbo | Branches_Cash_disk_close | PK_Branches_Cash_disk_close | CLUSTERED | True | True | False | branch_id, cdc_id |
| dbo | Branches_company_edit | PK_Branches_company_edit | CLUSTERED | True | True | False | company_edit_id |
| dbo | Branches_convert_details | PK_Branches_convert_details | CLUSTERED | True | True | False | from_branch_id, branch_convert_id, details_id |
| dbo | Branches_convert_header | PK_Branches_convert_header | CLUSTERED | True | True | False | branch_convert_id, from_branch_id |
| dbo | Branches_customer | PK_Branches_customer | CLUSTERED | True | True | False | branch_id, customer_id |
| dbo | Branches_description_edit | PK_Branches_description_edit | CLUSTERED | True | True | False | pd_edit_id |
| dbo | Branches_employee_edit | PK_Branches_employee_edit | CLUSTERED | True | True | False | emp_edit_id |
| dbo | Branches_group_edit | PK_Branches_group_edit | CLUSTERED | True | True | False | group_edit_id |
| dbo | Branches_mail | PK_Branches_mail | CLUSTERED | True | True | False | mail_id |
| dbo | Branches_Product_Amount | PK_Branches_Product_Amount | CLUSTERED | True | True | False | branch_id, store_id, product_id, counter_id |
| dbo | Branches_Product_amount_Change | IX_Branches_Product_amount_Change | CLUSTERED | False | False | False | ch_id |
| dbo | Branches_Product_amount_Change | PK_Branches_Product_amount_Change | NONCLUSTERED | True | True | False | branch_id, id |
| dbo | Branches_products_edit | PK_Branches_products_edit | CLUSTERED | True | True | False | product_edit_id |
| dbo | Branches_purchase_details | PK_Branches_purchase_details | CLUSTERED | True | True | False | branch_id, purchase_id, details_id |
| dbo | Branches_purchase_header | PK_Branches_purchase_header | CLUSTERED | True | True | False | branch_id, purchase_id |
| dbo | Branches_sales_details | PK_Branches_sales_details | CLUSTERED | True | True | False | branch_id, sales_id, details_id |
| dbo | Branches_sales_header | PK_Branches_sales_header | CLUSTERED | True | True | False | branch_id, sales_id |
| dbo | Branches_shortcoming | PK_Branches_shortcoming | CLUSTERED | True | True | False | branch_id, store_id, product_id |
| dbo | Branches_stores | PK_Branches_stores | CLUSTERED | True | True | False | branch_id, store_id |
| dbo | Branches_unit_edit | PK_Branches_unit_edit | CLUSTERED | True | True | False | unit_edit_id |
| dbo | Branches_Vendor | PK_Branches_Vendor | CLUSTERED | True | True | False | branch_id, vendor_id |
| dbo | Cash_depots | PK_F_Cash_Store | CLUSTERED | True | True | False | cash_depot_id |
| dbo | Cash_disk_close | PK_Cash_disk_close | CLUSTERED | True | True | False | cdc_id |
| dbo | Checks | PK_Check | CLUSTERED | True | True | False | ch_id |
| dbo | Co_bank | PK_Bank | CLUSTERED | True | True | False | bank_id |
| dbo | company_Owner | PK_company_Owner | CLUSTERED | True | True | False | coow_id |
| dbo | Companys | PK_Companys | CLUSTERED | True | True | False | company_id |
| dbo | Customer | PK_Customer | CLUSTERED | True | True | False | customer_id |
| dbo | Customer_Class | PK_customer_type | CLUSTERED | True | True | False | customer_class_id |
| dbo | customer_contracts | PK_customer_contracts | CLUSTERED | True | True | False | contract_id |
| dbo | DB_online_update_Error | PK_DB_online_update_Error | CLUSTERED | True | True | False | error_id |
| dbo | dtproperties | pk_dtproperties | CLUSTERED | True | True | False | id, property |
| dbo | EMP_CONTROL | PK_EMP_CONTROL | CLUSTERED | True | True | False | emp_id |
| dbo | Employee | PK_Employee | CLUSTERED | True | True | False | emp_id |
| dbo | Employee_cash_advance | PK_Employee_cash_advance | CLUSTERED | True | True | False | cash_advance_id |
| dbo | Employee_work_time | PK_emp_time_sheet | CLUSTERED | True | True | False | id |
| dbo | Gedo_branches | PK_Gedo_branches | CLUSTERED | True | True | False | gb_id |
| dbo | Gedo_customers | PK_Gedo_customers | CLUSTERED | True | True | False | gc_id |
| dbo | Gedo_Dividends_paied | PK_Gedo_Dividends_paied | CLUSTERED | True | True | False | dividends_id |
| dbo | Gedo_Financial | PK_Gedo_Financial | CLUSTERED | True | True | False | gf_id |
| dbo | Gedo_Vendors | PK_Gedo_Vendors | CLUSTERED | True | True | False | gv_id |
| dbo | Jobs | PK_Emp | CLUSTERED | True | True | False | job_id |
| dbo | Order_details | PK_order_trans_d | CLUSTERED | True | True | False | details_id, order_id |
| dbo | Order_header | PK_order_trans_h | CLUSTERED | True | True | False | order_id |
| dbo | Product_Amount | PK_Product_Amount | CLUSTERED | True | True | False | store_id, product_id, counter_id |
| dbo | Product_amount_reg_update | PK_Product_amount_reg_update | CLUSTERED | True | True | False | id |
| dbo | Product_amount_update | PK_Item_qty_update | CLUSTERED | True | True | False | id |
| dbo | Product_Changes | PK_Item_changes | CLUSTERED | True | True | False | product_change_id |
| dbo | Product_description | PK_Product_description | CLUSTERED | True | True | False | pd_id |
| dbo | Product_Dose | PK_Product_Dose | CLUSTERED | True | True | False | dose_id |
| dbo | Product_groups | PK_Product_groups | CLUSTERED | True | True | False | group_id |
| dbo | Product_price_change | PK_Stock_value_change | CLUSTERED | True | True | False | price_change_id |
| dbo | Product_units | PK_Product_units | CLUSTERED | True | True | False | unit_id |
| dbo | Product_Vendor | PK_Product_Vendor | CLUSTERED | True | True | False | PV_id, product_id, vendor_id |
| dbo | Products | IX_Products_product_name_ar | NONCLUSTERED | False | False | False | product_name_ar |
| dbo | Products | IX_Products_product_name_en | NONCLUSTERED | False | False | False | product_name_en |
| dbo | Products | PK_Products | CLUSTERED | True | True | False | product_id |
| dbo | Purchase_details | PK_Pur_trans_d | CLUSTERED | True | True | False | details_id, purchase_id |
| dbo | Purchase_header | PK_Pur_trans_h | CLUSTERED | True | True | False | purchase_id |
| dbo | Run_Backup | PK_backup_job | CLUSTERED | True | True | False | job_id |
| dbo | Sales_delivery_del_details | PK_Sales_delivery_del_details | CLUSTERED | True | True | False | details_id, sales_delivery_id |
| dbo | Sales_delivery_del_header | PK_Sales_delivery_del_header | CLUSTERED | True | True | False | sales_delivery_id |
| dbo | Sales_delivery_details | PK_Sales_deliv_d | CLUSTERED | True | True | False | details_id, sales_delivery_id |
| dbo | Sales_delivery_header | PK_Sales_deliv_h | CLUSTERED | True | True | False | sales_delivery_id |
| dbo | Sales_details | PK_Sales_details | CLUSTERED | True | True | False | sales_id, details_id |
| dbo | Sales_header | PK_Sales_trans_h | CLUSTERED | True | True | False | sales_id |
| dbo | Shortcoming | PK_Shortcoming | CLUSTERED | True | True | False | id |
| dbo | Sites | PK_Location | CLUSTERED | True | True | False | site_id |
| dbo | Start_stock_details | PK_Start_stock_details | CLUSTERED | True | True | False | details_id, sstock_id |
| dbo | Start_stock_header | PK_Start_stock_header | CLUSTERED | True | True | False | sstock_id |
| dbo | Store_convert_details | PK_Store_trans_d | CLUSTERED | True | True | False | details_id, store_convert_id |
| dbo | Store_convert_header | PK_Store_trans_h | CLUSTERED | True | True | False | store_convert_id |
| dbo | Stores | PK_Stores | CLUSTERED | True | True | False | store_id |
| dbo | Temp_Purchase_details | PK_pur_trans_d_temp | CLUSTERED | True | True | False | details_id, temp_purchase_id |
| dbo | Temp_Purchase_header | PK_pur_trans_h_temp | CLUSTERED | True | True | False | temp_purchase_id |
| dbo | Tuning_accounts | PK_F_notices | CLUSTERED | True | True | False | Tuning_accounts_id |
| dbo | Tuning_accounts_reason | PK_F_notices_causes | CLUSTERED | True | True | False | Tuning_accounts_reason_id |
| dbo | user_login | PK_user_login | CLUSTERED | True | True | False | lu_id |
| dbo | Vendor | PK_Vendor | CLUSTERED | True | True | False | vendor_id |

## Non-table programmable objects

No user views, stored procedures, functions, or table triggers were present in the restored database.
