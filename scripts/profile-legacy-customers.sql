/*
  PharmaCore safe aggregate profile for Customers and Customer Accounts discovery.

  Execution contract:
  - Run only against the isolated, read-only analysis database restored from the
    approved backup set. Never point this script at the live pharmacy database.
  - This script emits schema metadata, counts, classifications, ranges, duplicate
    excess, and candidate join coverage only. It never selects customer names,
    phone numbers, addresses, account values, notes, invoice text, credentials,
    or any other individual source value.
  - Column names and raw flags are evidence. Their business meaning remains
    VERIFIED schema / INFERRED candidate / UNKNOWN operational semantics until
    confirmed by pharmacy and finance owners.
*/
SET NOCOUNT ON;
USE [PharmaCoreLegacyAnalysis_20261117];

/* 01. Source boundary, table counts, exact counts, and declared constraints */
SELECT N'profile_database' AS metric, DB_NAME() AS value_text, CAST(NULL AS bigint) AS value_number;

SELECT t.name AS table_name,
       SUM(p.rows) AS metadata_row_count
FROM sys.tables AS t
JOIN sys.partitions AS p ON p.object_id=t.object_id AND p.index_id IN (0,1)
WHERE t.name IN (N'Customer',N'Customer_Class',N'Customer_Area',N'customer_contracts',
                 N'Gedo_customers',N'Gedo_Financial',N'Account_Tree',N'Sales_header',
                 N'Sales_details',N'Back_sales_header',N'Branches_customer',
                 N'Branches_sales_header',N'Branches_purchase_header',
                 N'Gedo_installment',N'installment',N'installment_state',
                 N'Tuning_accounts',N'Cash_disk_close',N'Branches_Cash_disk_close',
                 N'Cash_depots',N'Checks')
GROUP BY t.name
ORDER BY t.name;

SELECT N'exact_table_count' AS metric, N'Customer' AS table_name, COUNT_BIG(*) AS exact_row_count FROM dbo.Customer
UNION ALL SELECT N'exact_table_count',N'Customer_Class',COUNT_BIG(*) FROM dbo.Customer_Class
UNION ALL SELECT N'exact_table_count',N'Customer_Area',COUNT_BIG(*) FROM dbo.Customer_Area
UNION ALL SELECT N'exact_table_count',N'customer_contracts',COUNT_BIG(*) FROM dbo.customer_contracts
UNION ALL SELECT N'exact_table_count',N'Gedo_customers',COUNT_BIG(*) FROM dbo.Gedo_customers
UNION ALL SELECT N'exact_table_count',N'Gedo_Financial',COUNT_BIG(*) FROM dbo.Gedo_Financial
UNION ALL SELECT N'exact_table_count',N'Account_Tree',COUNT_BIG(*) FROM dbo.Account_Tree
UNION ALL SELECT N'exact_table_count',N'Sales_header',COUNT_BIG(*) FROM dbo.Sales_header
UNION ALL SELECT N'exact_table_count',N'Sales_details',COUNT_BIG(*) FROM dbo.Sales_details
UNION ALL SELECT N'exact_table_count',N'Back_sales_header',COUNT_BIG(*) FROM dbo.Back_sales_header
UNION ALL SELECT N'exact_table_count',N'Branches_customer',COUNT_BIG(*) FROM dbo.Branches_customer
UNION ALL SELECT N'exact_table_count',N'Branches_sales_header',COUNT_BIG(*) FROM dbo.Branches_sales_header
UNION ALL SELECT N'exact_table_count',N'Branches_purchase_header',COUNT_BIG(*) FROM dbo.Branches_purchase_header
UNION ALL SELECT N'exact_table_count',N'Gedo_installment',COUNT_BIG(*) FROM dbo.Gedo_installment
UNION ALL SELECT N'exact_table_count',N'installment',COUNT_BIG(*) FROM dbo.installment
UNION ALL SELECT N'exact_table_count',N'installment_state',COUNT_BIG(*) FROM dbo.installment_state
UNION ALL SELECT N'exact_table_count',N'Tuning_accounts',COUNT_BIG(*) FROM dbo.Tuning_accounts
UNION ALL SELECT N'exact_table_count',N'Cash_disk_close',COUNT_BIG(*) FROM dbo.Cash_disk_close
UNION ALL SELECT N'exact_table_count',N'Branches_Cash_disk_close',COUNT_BIG(*) FROM dbo.Branches_Cash_disk_close
UNION ALL SELECT N'exact_table_count',N'Cash_depots',COUNT_BIG(*) FROM dbo.Cash_depots
UNION ALL SELECT N'exact_table_count',N'Checks',COUNT_BIG(*) FROM dbo.Checks;

SELECT N'declared_foreign_keys' AS metric, COUNT_BIG(*) AS value_number FROM sys.foreign_keys;

SELECT t.name AS table_name,
       c.name AS column_name,
       ty.name AS data_type,
       c.max_length,
       c.is_nullable,
       CASE WHEN dc.object_id IS NULL THEN 0 ELSE 1 END AS has_default
FROM sys.tables AS t
JOIN sys.columns AS c ON c.object_id=t.object_id
JOIN sys.types AS ty ON ty.user_type_id=c.user_type_id
LEFT JOIN sys.default_constraints AS dc
  ON dc.parent_object_id=c.object_id AND dc.parent_column_id=c.column_id
WHERE (t.name=N'Customer' AND c.name IN
       (N'customer_id',N'customer_code',N'customer_name_ar',N'customer_name_en',N'mobile',N'tel',N'address',N'customer_class_id',N'active',N'customer_max_money',N'customer_current_money',N'customer_rate_pay',N'customer_pay_type',N'customer_start_money',N'deleted',N'contract_id',N'area_id',N'sales_man',N'sale_class_id',N'sell_price_buy',N'customer_disc_local',N'customer_disc_import',N'customer_insurance_code',N'insert_uid',N'insert_date',N'update_uid',N'update_date'))
   OR (t.name=N'Customer_Class' AND c.name IN (N'customer_class_id',N'class_name_ar',N'class_name_en'))
   OR (t.name=N'Customer_Area' AND c.name IN (N'area_id',N'area_code',N'area_name_ar',N'area_name_en',N'deleted'))
   OR (t.name=N'customer_contracts')
   OR (t.name=N'Gedo_customers')
   OR (t.name=N'Gedo_Financial' AND c.name IN (N'gf_id',N'gf_gedo_type',N'gf_value',N'gf_from_type',N'gf_from_id',N'gf_to_type',N'gf_to_id'))
ORDER BY t.name,c.column_id;

/* 02. Candidate key quality; no source identifiers are emitted */
SELECT N'Customer.customer_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT customer_id) AS distinct_non_null_count,
       SUM(CASE WHEN customer_id IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN customer_id=0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN customer_id<0 THEN 1 ELSE 0 END) AS negative_count
FROM dbo.Customer;
SELECT N'Customer_Class.customer_class_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT customer_class_id) AS distinct_non_null_count,
       SUM(CASE WHEN customer_class_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Customer_Class;
SELECT N'Customer_Area.area_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT area_id) AS distinct_non_null_count,
       SUM(CASE WHEN area_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Customer_Area;
SELECT N'customer_contracts.contract_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT contract_id) AS distinct_non_null_count,
       SUM(CASE WHEN contract_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.customer_contracts;
SELECT N'Gedo_customers.gc_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT gc_id) AS distinct_non_null_count,
       SUM(CASE WHEN gc_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Gedo_customers;

SELECT N'Customer.customer_code' AS identifier,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN customer_code IS NULL OR LTRIM(RTRIM(customer_code))=N'' THEN 1 ELSE 0 END) AS blank_or_null_count,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(customer_code)),N'')) AS distinct_non_blank
FROM dbo.Customer;
SELECT N'duplicate_customer_code_candidates' AS metric,
       COUNT_BIG(*) AS duplicate_group_count,
       COALESCE(SUM(group_count-1),0) AS duplicate_excess_rows
FROM (
    SELECT LTRIM(RTRIM(customer_code)) AS candidate_code, COUNT_BIG(*) AS group_count
    FROM dbo.Customer
    WHERE customer_code IS NOT NULL AND LTRIM(RTRIM(customer_code))<>N''
    GROUP BY LTRIM(RTRIM(customer_code))
    HAVING COUNT_BIG(*)>1
) AS duplicates;

/* 03. Identity/contact completeness and duplicate patterns without values */
SELECT N'Customer.identity_completeness' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN customer_name_ar IS NULL OR LTRIM(RTRIM(customer_name_ar))=N'' THEN 1 ELSE 0 END) AS arabic_name_missing,
       SUM(CASE WHEN customer_name_en IS NULL OR LTRIM(RTRIM(customer_name_en))=N'' THEN 1 ELSE 0 END) AS english_name_missing,
       SUM(CASE WHEN customer_code IS NULL OR LTRIM(RTRIM(customer_code))=N'' THEN 1 ELSE 0 END) AS code_missing,
       SUM(CASE WHEN mobile IS NULL OR LTRIM(RTRIM(mobile))=N'' THEN 1 ELSE 0 END) AS mobile_missing,
       SUM(CASE WHEN tel IS NULL OR LTRIM(RTRIM(tel))=N'' THEN 1 ELSE 0 END) AS telephone_missing,
       SUM(CASE WHEN address IS NULL OR LTRIM(RTRIM(address))=N'' THEN 1 ELSE 0 END) AS address_missing
FROM dbo.Customer;

SELECT N'Customer.mobile' AS field_name,
       SUM(CASE WHEN mobile IS NULL OR LTRIM(RTRIM(mobile))=N'' THEN 1 ELSE 0 END) AS blank_rows,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(mobile)),N'')) AS distinct_non_blank
FROM dbo.Customer;
SELECT N'duplicate_customer_mobile_candidates' AS metric,
       COUNT_BIG(*) AS duplicate_group_count,
       COALESCE(SUM(group_count-1),0) AS duplicate_excess_rows
FROM (
    SELECT LTRIM(RTRIM(mobile)) AS candidate_value, COUNT_BIG(*) AS group_count
    FROM dbo.Customer
    WHERE mobile IS NOT NULL AND LTRIM(RTRIM(mobile))<>N''
    GROUP BY LTRIM(RTRIM(mobile))
    HAVING COUNT_BIG(*)>1
) AS duplicates;
SELECT N'Customer.tel' AS field_name,
       SUM(CASE WHEN tel IS NULL OR LTRIM(RTRIM(tel))=N'' THEN 1 ELSE 0 END) AS blank_rows,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(tel)),N'')) AS distinct_non_blank
FROM dbo.Customer;
SELECT N'duplicate_customer_tel_candidates' AS metric,
       COUNT_BIG(*) AS duplicate_group_count,
       COALESCE(SUM(group_count-1),0) AS duplicate_excess_rows
FROM (
    SELECT LTRIM(RTRIM(tel)) AS candidate_value, COUNT_BIG(*) AS group_count
    FROM dbo.Customer
    WHERE tel IS NOT NULL AND LTRIM(RTRIM(tel))<>N''
    GROUP BY LTRIM(RTRIM(tel))
    HAVING COUNT_BIG(*)>1
) AS duplicates;

/* 04. Lifecycle and opaque classification fields */
SELECT N'Customer.active' AS field_name,
       SUM(CASE WHEN active IS NULL OR LTRIM(RTRIM(active))=N'' THEN 1 ELSE 0 END) AS null_or_blank,
       SUM(CASE WHEN LTRIM(RTRIM(active)) IN (N'0',N'N',N'n') THEN 1 ELSE 0 END) AS zero_like,
       SUM(CASE WHEN LTRIM(RTRIM(active)) IN (N'1',N'Y',N'y') THEN 1 ELSE 0 END) AS one_like,
       SUM(CASE WHEN active IS NOT NULL AND LTRIM(RTRIM(active))<>N'' AND LTRIM(RTRIM(active)) NOT IN (N'0',N'1',N'N',N'n',N'Y',N'y') THEN 1 ELSE 0 END) AS other
FROM dbo.Customer;
SELECT N'Customer.deleted' AS field_name,
       SUM(CASE WHEN deleted IS NULL OR LTRIM(RTRIM(deleted))=N'' THEN 1 ELSE 0 END) AS null_or_blank,
       SUM(CASE WHEN LTRIM(RTRIM(deleted)) IN (N'0',N'N',N'n') THEN 1 ELSE 0 END) AS zero_like,
       SUM(CASE WHEN LTRIM(RTRIM(deleted)) IN (N'1',N'Y',N'y') THEN 1 ELSE 0 END) AS one_like,
       SUM(CASE WHEN deleted IS NOT NULL AND LTRIM(RTRIM(deleted))<>N'' AND LTRIM(RTRIM(deleted)) NOT IN (N'0',N'1',N'N',N'n',N'Y',N'y') THEN 1 ELSE 0 END) AS other
FROM dbo.Customer;

SELECT N'Customer.class_area_lifecycle_candidates' AS diagnostic,
       SUM(CASE WHEN customer_class_id IS NULL THEN 1 ELSE 0 END) AS class_null,
       SUM(CASE WHEN customer_class_id=0 THEN 1 ELSE 0 END) AS class_zero,
       SUM(CASE WHEN customer_class_id<>0 THEN 1 ELSE 0 END) AS class_non_zero,
       SUM(CASE WHEN area_id IS NULL THEN 1 ELSE 0 END) AS area_null,
       SUM(CASE WHEN area_id=0 THEN 1 ELSE 0 END) AS area_zero,
       SUM(CASE WHEN area_id<>0 THEN 1 ELSE 0 END) AS area_non_zero,
       SUM(CASE WHEN contract_id IS NULL THEN 1 ELSE 0 END) AS contract_null,
       SUM(CASE WHEN contract_id=0 THEN 1 ELSE 0 END) AS contract_zero,
       SUM(CASE WHEN contract_id<>0 THEN 1 ELSE 0 END) AS contract_non_zero
FROM dbo.Customer;

SELECT N'Customer.customer_insurance_code' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN customer_insurance_code IS NULL OR LTRIM(RTRIM(customer_insurance_code))=N'' THEN 1 ELSE 0 END) AS blank_or_null_count,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(customer_insurance_code)),N'')) AS distinct_non_blank_count
FROM dbo.Customer;

/* 05. Customer class/area/contract candidate relationships */
SELECT N'Customer.customer_class_id_to_Customer_Class' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN cc.customer_class_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN cc.customer_class_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Customer AS c
LEFT JOIN dbo.Customer_Class AS cc ON cc.customer_class_id=c.customer_class_id
WHERE c.customer_class_id IS NOT NULL;
SELECT N'Customer.area_id_to_Customer_Area' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN ca.area_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN ca.area_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Customer AS c
LEFT JOIN dbo.Customer_Area AS ca ON ca.area_id=c.area_id
WHERE c.area_id IS NOT NULL;
SELECT N'Customer.contract_id_to_customer_contracts' AS relationship,
       COUNT_BIG(*) AS non_zero_child_rows,
       SUM(CASE WHEN ct.contract_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN ct.contract_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Customer AS c
LEFT JOIN dbo.customer_contracts AS ct ON ct.contract_id=c.contract_id
WHERE c.contract_id IS NOT NULL AND c.contract_id<>0;

SELECT N'Customer_Class.label_completeness' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN class_name_ar IS NULL OR LTRIM(RTRIM(class_name_ar))=N'' THEN 1 ELSE 0 END) AS arabic_label_missing,
       SUM(CASE WHEN class_name_en IS NULL OR LTRIM(RTRIM(class_name_en))=N'' THEN 1 ELSE 0 END) AS english_label_missing,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_missing
FROM dbo.Customer_Class;
SELECT N'Customer_Area.label_completeness' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN area_code IS NULL OR LTRIM(RTRIM(area_code))=N'' THEN 1 ELSE 0 END) AS code_missing,
       SUM(CASE WHEN area_name_ar IS NULL OR LTRIM(RTRIM(area_name_ar))=N'' THEN 1 ELSE 0 END) AS arabic_label_missing,
       SUM(CASE WHEN area_name_en IS NULL OR LTRIM(RTRIM(area_name_en))=N'' THEN 1 ELSE 0 END) AS english_label_missing,
       SUM(CASE WHEN deleted IS NULL THEN 1 ELSE 0 END) AS deleted_null
FROM dbo.Customer_Area;
SELECT N'Sales_header.contract_id_to_customer_contracts' AS relationship,
       COUNT_BIG(*) AS non_zero_child_rows,
       SUM(CASE WHEN ct.contract_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN ct.contract_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Sales_header AS h
LEFT JOIN dbo.customer_contracts AS ct ON ct.contract_id=h.contract_id
WHERE h.contract_id IS NOT NULL AND h.contract_id<>0;

/* 06. Customer money/rate/discount distributions; values are never emitted */
WITH customer_money AS (
    SELECT N'Customer.customer_max_money' AS field_name, CAST(customer_max_money AS decimal(38,4)) AS value FROM dbo.Customer
    UNION ALL SELECT N'Customer.customer_current_money',CAST(customer_current_money AS decimal(38,4)) FROM dbo.Customer
    UNION ALL SELECT N'Customer.customer_start_money',CAST(customer_start_money AS decimal(38,4)) FROM dbo.Customer
    UNION ALL SELECT N'Customer.customer_rate_pay',CAST(customer_rate_pay AS decimal(38,6)) FROM dbo.Customer
    UNION ALL SELECT N'Customer.customer_disc_local',CAST(customer_disc_local AS decimal(38,6)) FROM dbo.Customer
    UNION ALL SELECT N'Customer.customer_disc_import',CAST(customer_disc_import AS decimal(38,6)) FROM dbo.Customer
    UNION ALL SELECT N'Gedo_customers.gc_for_him',CAST(gc_for_him AS decimal(38,4)) FROM dbo.Gedo_customers
    UNION ALL SELECT N'Gedo_customers.gc_for_me',CAST(gc_for_me AS decimal(38,4)) FROM dbo.Gedo_customers
    UNION ALL SELECT N'Gedo_customers.total',CAST(total AS decimal(38,4)) FROM dbo.Gedo_customers
)
SELECT field_name, COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN value IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN value=0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN value<0 THEN 1 ELSE 0 END) AS negative_count,
       SUM(CASE WHEN value<>FLOOR(value) THEN 1 ELSE 0 END) AS fractional_count,
       MIN(value) AS min_value, MAX(value) AS max_value
FROM customer_money
GROUP BY field_name
ORDER BY field_name;

SELECT N'Customer.customer_pay_type' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN customer_pay_type IS NULL THEN 1 ELSE 0 END) AS null_count,
       COUNT_BIG(DISTINCT customer_pay_type) AS distinct_non_null_count
FROM dbo.Customer;
SELECT N'Customer.sell_price_buy' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN sell_price_buy IS NULL OR LTRIM(RTRIM(sell_price_buy))=N'' THEN 1 ELSE 0 END) AS null_or_blank,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(sell_price_buy)),N'')) AS distinct_non_blank
FROM dbo.Customer;

/* 07. Customer audit coverage */
SELECT N'Customer.audit_fields' AS field_group,
       SUM(CASE WHEN insert_uid IS NULL OR LTRIM(RTRIM(insert_uid))=N'' THEN 1 ELSE 0 END) AS insert_uid_missing,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_missing,
       SUM(CASE WHEN update_uid IS NULL OR LTRIM(RTRIM(update_uid))=N'' THEN 1 ELSE 0 END) AS update_uid_missing,
       SUM(CASE WHEN update_date IS NULL THEN 1 ELSE 0 END) AS update_date_missing,
       MIN(insert_date) AS min_insert_date, MAX(insert_date) AS max_insert_date
FROM dbo.Customer;
SELECT N'Customer_Class.audit_fields' AS field_group,
       SUM(CASE WHEN insert_uid IS NULL OR LTRIM(RTRIM(insert_uid))=N'' THEN 1 ELSE 0 END) AS insert_uid_missing,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_missing
FROM dbo.Customer_Class;
SELECT N'Customer_Area.audit_fields' AS field_group,
       SUM(CASE WHEN insert_uid IS NULL OR LTRIM(RTRIM(insert_uid))=N'' THEN 1 ELSE 0 END) AS insert_uid_missing,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_missing,
       SUM(CASE WHEN update_uid IS NULL OR LTRIM(RTRIM(update_uid))=N'' THEN 1 ELSE 0 END) AS update_uid_missing,
       SUM(CASE WHEN update_date IS NULL THEN 1 ELSE 0 END) AS update_date_missing
FROM dbo.Customer_Area;

/* 08. Gedo_customers and financial candidate references */
SELECT N'Gedo_customers.customer_id_to_Customer' AS relationship,
       SUM(CASE WHEN gc.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS non_null_child_rows,
       SUM(CASE WHEN gc.customer_id IS NOT NULL AND c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gc.customer_id IS NOT NULL AND c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows,
       SUM(CASE WHEN gc.customer_id IS NULL THEN 1 ELSE 0 END) AS null_child_rows,
       SUM(CASE WHEN gc.customer_id=0 THEN 1 ELSE 0 END) AS zero_child_rows
FROM dbo.Gedo_customers AS gc
LEFT JOIN dbo.Customer AS c ON c.customer_id=gc.customer_id;
SELECT N'Gedo_customers.gf_id_text_to_Gedo_Financial' AS relationship,
       SUM(CASE WHEN gc.gf_id IS NOT NULL AND LTRIM(RTRIM(gc.gf_id))<>N'' THEN 1 ELSE 0 END) AS non_blank_child_rows,
       SUM(CASE WHEN gc.gf_id IS NOT NULL AND LTRIM(RTRIM(gc.gf_id))<>N'' AND gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gc.gf_id IS NOT NULL AND LTRIM(RTRIM(gc.gf_id))<>N'' AND gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Gedo_customers AS gc
LEFT JOIN dbo.Gedo_Financial AS gf
  ON LTRIM(RTRIM(gc.gf_id))=LTRIM(RTRIM(CONVERT(varchar(50),gf.gf_id)));
SELECT N'Gedo_customers.gf_id_format' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN gf_id IS NULL OR LTRIM(RTRIM(gf_id))=N'' THEN 1 ELSE 0 END) AS blank_or_null_count,
       SUM(CASE WHEN LTRIM(RTRIM(gf_id)) NOT LIKE N'%[^0-9]%' AND LTRIM(RTRIM(gf_id))<>N'' THEN 1 ELSE 0 END) AS digits_only_candidate_count,
       SUM(CASE WHEN LTRIM(RTRIM(gf_id)) LIKE N'%[^0-9]%' AND LTRIM(RTRIM(gf_id))<>N'' THEN 1 ELSE 0 END) AS non_digits_candidate_count
FROM dbo.Gedo_customers;

SELECT N'Gedo_Financial.gf_from_id_to_Customer' AS relationship,
       SUM(CASE WHEN gf_from_id IS NOT NULL THEN 1 ELSE 0 END) AS non_null_child_rows,
       SUM(CASE WHEN gf_from_id IS NOT NULL AND c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf_from_id IS NOT NULL AND c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Gedo_Financial AS gf
LEFT JOIN dbo.Customer AS c ON c.customer_id=gf.gf_from_id;
SELECT N'Gedo_Financial.gf_to_id_to_Customer' AS relationship,
       SUM(CASE WHEN gf_to_id IS NOT NULL THEN 1 ELSE 0 END) AS non_null_child_rows,
       SUM(CASE WHEN gf_to_id IS NOT NULL AND c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf_to_id IS NOT NULL AND c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Gedo_Financial AS gf
LEFT JOIN dbo.Customer AS c ON c.customer_id=gf.gf_to_id;

SELECT N'Gedo_Financial.value' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN gf_value IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN gf_value=0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN gf_value<0 THEN 1 ELSE 0 END) AS negative_count,
       MIN(gf_value) AS min_value, MAX(gf_value) AS max_value
FROM dbo.Gedo_Financial;
SELECT N'Gedo_Financial.type_fields' AS field_group,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT gf_gedo_type) AS distinct_gedo_type,
       COUNT_BIG(DISTINCT gf_from_type) AS distinct_from_type,
       COUNT_BIG(DISTINCT gf_to_type) AS distinct_to_type,
       SUM(CASE WHEN gf_gedo_type IS NULL THEN 1 ELSE 0 END) AS gedo_type_null,
       SUM(CASE WHEN gf_from_type IS NULL THEN 1 ELSE 0 END) AS from_type_null,
       SUM(CASE WHEN gf_to_type IS NULL THEN 1 ELSE 0 END) AS to_type_null
FROM dbo.Gedo_Financial;

SELECT N'Account_Tree.account_start_money' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN account_start_money IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN account_start_money=0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN account_start_money<0 THEN 1 ELSE 0 END) AS negative_count,
       MIN(account_start_money) AS min_value, MAX(account_start_money) AS max_value
FROM dbo.Account_Tree;

/* 09. Sales history: registered, walk-in/sentinel, and unresolved references */
WITH sale_attribution AS (
    SELECT h.sales_id,
           CASE WHEN h.customer_id=0 THEN N'walk_in_or_sentinel'
                WHEN c.customer_id IS NOT NULL THEN N'registered_customer'
                WHEN h.customer_id IS NULL THEN N'null_reference'
                ELSE N'unresolved_nonzero_reference' END AS attribution_bucket
    FROM dbo.Sales_header AS h
    LEFT JOIN dbo.Customer AS c ON c.customer_id=h.customer_id
)
SELECT N'Sales_header.customer_attribution' AS diagnostic,
       attribution_bucket,
       COUNT_BIG(*) AS header_count,
       COUNT_BIG(DISTINCT sales_id) AS distinct_sale_count
FROM sale_attribution
GROUP BY attribution_bucket
ORDER BY attribution_bucket;

WITH sale_attribution AS (
    SELECT h.sales_id,
           CASE WHEN h.customer_id=0 THEN N'walk_in_or_sentinel'
                WHEN c.customer_id IS NOT NULL THEN N'registered_customer'
                WHEN h.customer_id IS NULL THEN N'null_reference'
                ELSE N'unresolved_nonzero_reference' END AS attribution_bucket
    FROM dbo.Sales_header AS h
    LEFT JOIN dbo.Customer AS c ON c.customer_id=h.customer_id
), detail_attribution AS (
    SELECT d.sales_details_id, a.attribution_bucket
    FROM dbo.Sales_details AS d
    JOIN sale_attribution AS a ON a.sales_id=d.sales_id
)
SELECT N'Sales_details.customer_attribution' AS diagnostic,
       attribution_bucket,
       COUNT_BIG(*) AS detail_count,
       COUNT_BIG(DISTINCT sales_details_id) AS distinct_detail_count
FROM detail_attribution
GROUP BY attribution_bucket
ORDER BY attribution_bucket;

SELECT N'Sales_header.customer_id_to_Customer' AS relationship,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN h.customer_id IS NULL THEN 1 ELSE 0 END) AS null_reference_rows,
       SUM(CASE WHEN h.customer_id=0 THEN 1 ELSE 0 END) AS zero_reference_rows,
       SUM(CASE WHEN h.customer_id<>0 AND c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_nonzero_rows,
       SUM(CASE WHEN h.customer_id<>0 AND c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_nonzero_rows,
       COUNT_BIG(DISTINCT h.customer_id) AS distinct_source_values
FROM dbo.Sales_header AS h
LEFT JOIN dbo.Customer AS c ON c.customer_id=h.customer_id;

SELECT N'Sales_header.customer_linked_audit' AS diagnostic,
       SUM(CASE WHEN h.customer_id<>0 AND c.customer_id IS NOT NULL AND h.insert_uid IS NULL THEN 1 ELSE 0 END) AS registered_insert_uid_missing,
       SUM(CASE WHEN h.customer_id<>0 AND c.customer_id IS NOT NULL AND h.insert_date IS NULL THEN 1 ELSE 0 END) AS registered_insert_date_missing,
       SUM(CASE WHEN h.customer_id<>0 AND c.customer_id IS NOT NULL AND h.update_uid IS NULL THEN 1 ELSE 0 END) AS registered_update_uid_missing,
       SUM(CASE WHEN h.customer_id<>0 AND c.customer_id IS NOT NULL AND h.update_date IS NULL THEN 1 ELSE 0 END) AS registered_update_date_missing
FROM dbo.Sales_header AS h
LEFT JOIN dbo.Customer AS c ON c.customer_id=h.customer_id;

/* 10. Customer-linked commercial/discount-like snapshots; no formulas approved */
WITH sale_attribution AS (
    SELECT h.customer_id,
           CASE WHEN h.customer_id=0 THEN N'walk_in_or_sentinel'
                WHEN c.customer_id IS NOT NULL THEN N'registered_customer'
                WHEN h.customer_id IS NULL THEN N'null_reference'
                ELSE N'unresolved_nonzero_reference' END AS attribution_bucket,
           h.customer_disc_per, h.major_customer_part
    FROM dbo.Sales_header AS h
    LEFT JOIN dbo.Customer AS c ON c.customer_id=h.customer_id
)
SELECT N'Sales_header.customer_fields_by_attribution' AS diagnostic,
       attribution_bucket,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN customer_disc_per IS NULL THEN 1 ELSE 0 END) AS discount_null_count,
       SUM(CASE WHEN customer_disc_per=0 THEN 1 ELSE 0 END) AS discount_zero_count,
       SUM(CASE WHEN customer_disc_per<>0 THEN 1 ELSE 0 END) AS discount_non_zero_count,
       SUM(CASE WHEN major_customer_part IS NULL THEN 1 ELSE 0 END) AS customer_part_null_count,
       SUM(CASE WHEN major_customer_part=0 THEN 1 ELSE 0 END) AS customer_part_zero_count,
       SUM(CASE WHEN major_customer_part<>0 THEN 1 ELSE 0 END) AS customer_part_non_zero_count
FROM sale_attribution
GROUP BY attribution_bucket
ORDER BY attribution_bucket;

/* 11. Returns, source contracts, and related zero-row structures */
SELECT N'Back_sales_header.customer_attribution' AS diagnostic,
       COUNT_BIG(*) AS return_header_count,
       SUM(CASE WHEN customer_id IS NULL THEN 1 ELSE 0 END) AS null_reference_rows,
       SUM(CASE WHEN customer_id=0 THEN 1 ELSE 0 END) AS zero_reference_rows,
       SUM(CASE WHEN customer_id<>0 THEN 1 ELSE 0 END) AS non_zero_reference_rows,
       COUNT_BIG(DISTINCT customer_id) AS distinct_source_values
FROM dbo.Back_sales_header;
SELECT N'Back_sales_header.customer_id_to_Customer' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN b.customer_id IS NOT NULL AND c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN b.customer_id IS NOT NULL AND c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_sales_header AS b
LEFT JOIN dbo.Customer AS c ON c.customer_id=b.customer_id
WHERE b.customer_id IS NOT NULL;
SELECT N'Back_sales_header.contract_id_to_customer_contracts' AS relationship,
       COUNT_BIG(*) AS non_zero_child_rows,
       SUM(CASE WHEN ct.contract_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN ct.contract_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_sales_header AS b
LEFT JOIN dbo.customer_contracts AS ct ON ct.contract_id=b.contract_id
WHERE b.contract_id IS NOT NULL AND b.contract_id<>0;

SELECT N'related_structure_counts' AS diagnostic,
       (SELECT COUNT_BIG(*) FROM dbo.Branches_customer) AS branches_customer_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Branches_sales_header) AS branches_sales_header_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Branches_purchase_header) AS branches_purchase_header_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Gedo_installment) AS gedo_installment_rows,
       (SELECT COUNT_BIG(*) FROM dbo.installment) AS installment_rows,
       (SELECT COUNT_BIG(*) FROM dbo.installment_state) AS installment_state_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Tuning_accounts) AS tuning_accounts_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Cash_disk_close) AS cash_disk_close_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Branches_Cash_disk_close) AS branches_cash_disk_close_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Cash_depots) AS cash_depots_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Checks) AS checks_rows;

/* 12. Customer source-to-history reconciliation counters */
SELECT N'customer_migration_reconciliation_scope' AS diagnostic,
       (SELECT COUNT_BIG(*) FROM dbo.Customer) AS customer_source_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Customer_Class) AS customer_class_source_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Customer_Area) AS customer_area_source_rows,
       (SELECT COUNT_BIG(*) FROM dbo.customer_contracts) AS customer_contract_source_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Gedo_customers) AS gedo_customer_source_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header WHERE customer_id=0) AS walk_in_sale_headers,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header WHERE customer_id<>0 AND customer_id IS NOT NULL) AS non_zero_sale_headers,
       (SELECT COUNT_BIG(*) FROM dbo.Back_sales_header WHERE customer_id=0) AS walk_in_return_headers,
       (SELECT COUNT_BIG(*) FROM dbo.Gedo_Financial) AS financial_source_rows;
