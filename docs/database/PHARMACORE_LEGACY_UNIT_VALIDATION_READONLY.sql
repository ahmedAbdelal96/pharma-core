/*
 PharmaCore legacy packaging / unit conversion aggregate-only verification.
 Run against a RESTORED READ-ONLY LocalDB copy, never production/live SQL Server.
 Confirm the restore database name if the approved isolated local name changes;
 update name in BOTH USE and guard deliberately, not by disabling guard.
 Emits aggregate counts and generic unit dictionary only, no patient/transaction/product details.
*/
USE [PharmaCoreLegacyAnalysis_20261117];
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'PharmaCoreLegacyAnalysis_20261117'
    THROW 51500, 'Refusing unexpected database', 1;
IF COALESCE(CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')), N'') NOT LIKE N'LOCALDB#%'
    THROW 51501, 'Refusing non-LocalDB instance', 1;
IF COALESCE(CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')), N'') <> N'READ_ONLY'
    THROW 51502, 'Refusing writable database', 1;

SELECT DB_NAME() AS source_database,
       CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')) AS instance_name,
       CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')) AS updateability;

SELECT N'products' AS source_name, COUNT_BIG(*) AS source_rows FROM dbo.Products
UNION ALL SELECT N'units', COUNT_BIG(*) FROM dbo.Product_units
UNION ALL SELECT N'sales_lines', COUNT_BIG(*) FROM dbo.Sales_details
UNION ALL SELECT N'sales_returns', COUNT_BIG(*) FROM dbo.Back_Sales_details
UNION ALL SELECT N'stock_positions', COUNT_BIG(*) FROM dbo.Product_Amount
UNION ALL SELECT N'catalog_changes', COUNT_BIG(*) FROM dbo.Product_Changes;

SELECT unit_id, unit_code, unit_name_ar, unit_name_en, deleted
FROM dbo.Product_units ORDER BY unit_id;

SELECT product_unit1, product_unit2, product_unit3, COUNT_BIG(*) AS products_count
FROM dbo.Products
GROUP BY product_unit1, product_unit2, product_unit3
ORDER BY products_count DESC;

SELECT product_unit1_2, product_unit1_3, COUNT_BIG(*) AS products_count
FROM dbo.Products
GROUP BY product_unit1_2, product_unit1_3
ORDER BY products_count DESC;

SELECT N'box_strip_tablet' AS diagnostic,
       COUNT_BIG(*) AS product_count,
       SUM(CASE WHEN product_unit1_2 > 0 AND product_unit1_3 % product_unit1_2 = 0 THEN 1 ELSE 0 END) AS divisible_ratio_rows,
       SUM(CASE WHEN product_unit1_3 < product_unit1_2 THEN 1 ELSE 0 END) AS third_ratio_less_than_second
FROM dbo.Products
WHERE product_unit1 = 5 AND product_unit2 = 10 AND product_unit3 = 11;

SELECT N'unit2_price_validation' AS diagnostic,
       COUNT_BIG(*) AS eligible_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,8),p.sell_price)/NULLIF(CONVERT(decimal(38,8),p.product_unit1_2), 0)-CONVERT(decimal(38,8),p.unit2_sell_price)) <= 0.051 THEN 1 ELSE 0 END) AS approximately_matching
FROM dbo.Products AS p
WHERE p.sell_price IS NOT NULL AND p.sell_price<>0
  AND p.unit2_sell_price IS NOT NULL AND p.unit2_sell_price<>0
  AND p.product_unit1_2 IS NOT NULL AND p.product_unit1_2<>0
UNION ALL
SELECT N'unit3_price_validation', COUNT_BIG(*),
       SUM(CASE WHEN ABS(CONVERT(decimal(38,8),p.sell_price)/NULLIF(CONVERT(decimal(38,8),p.product_unit1_3),0)-CONVERT(decimal(38,8),p.unit3_sell_price)) <= 0.051 THEN 1 ELSE 0 END)
FROM dbo.Products AS p
WHERE p.sell_price IS NOT NULL AND p.sell_price<>0
  AND p.unit3_sell_price IS NOT NULL AND p.unit3_sell_price<>0
  AND p.product_unit1_3 IS NOT NULL AND p.product_unit1_3<>0;

SELECT N'sales_conversion_reconciliation' AS diagnostic,
       COUNT_BIG(*) AS total_sales_lines,
       SUM(CASE WHEN p.product_id IS NULL THEN 1 ELSE 0 END) AS missing_product,
       SUM(CASE WHEN p.product_id IS NOT NULL AND NOT (s.sale_unit=p.product_unit1 OR s.sale_unit=p.product_unit2 OR s.sale_unit=p.product_unit3) THEN 1 ELSE 0 END) AS unit_not_in_catalog_slots,
       SUM(CASE WHEN p.product_id IS NOT NULL AND (
           (s.sale_unit=p.product_unit1 AND s.sale_unit_change=1) OR
           (s.sale_unit=p.product_unit2 AND s.sale_unit_change=p.product_unit1_2) OR
           (s.sale_unit=p.product_unit3 AND s.sale_unit_change=p.product_unit1_3)
       ) THEN 1 ELSE 0 END) AS matching_unit_and_factor
FROM dbo.Sales_details AS s
LEFT JOIN dbo.Products AS p ON p.product_id=s.product_id;

SELECT N'return_conversion_reconciliation' AS diagnostic,
       COUNT_BIG(*) AS return_lines,
       SUM(CASE WHEN p.product_id IS NOT NULL AND (
           (s.back_unit=p.product_unit1 AND s.back_unit_change=1) OR
           (s.back_unit=p.product_unit2 AND s.back_unit_change=p.product_unit1_2) OR
           (s.back_unit=p.product_unit3 AND s.back_unit_change=p.product_unit1_3)
       ) THEN 1 ELSE 0 END) AS matching_unit_and_factor
FROM dbo.Back_Sales_details AS s
LEFT JOIN dbo.Products AS p ON p.product_id=s.product_id;

SELECT N'fractional_stock_validation' AS diagnostic,
       COUNT_BIG(*) AS total_stock_rows,
       SUM(CASE WHEN pa.amount <> FLOOR(pa.amount) THEN 1 ELSE 0 END) AS fractional_stock_rows,
       SUM(CASE WHEN pa.amount <> FLOOR(pa.amount) AND p.product_unit1_2 > 0 AND
                ABS(CONVERT(decimal(38,6),pa.amount)*CONVERT(decimal(38,6),p.product_unit1_2)
                   - ROUND(CONVERT(decimal(38,6),pa.amount)*CONVERT(decimal(38,6),p.product_unit1_2),0)) <= 0.021
                THEN 1 ELSE 0 END) AS fractions_compatible_with_unit2_factor
FROM dbo.Product_Amount AS pa
LEFT JOIN dbo.Products AS p ON p.product_id=pa.product_id;

SELECT N'conversion_history' AS diagnostic,
       COUNT_BIG(*) AS history_rows,
       SUM(CASE WHEN unit1_2_old<>unit1_2 THEN 1 ELSE 0 END) AS level2_factor_changed,
       SUM(CASE WHEN unit1_3_old<>unit1_3 THEN 1 ELSE 0 END) AS level3_factor_changed,
       SUM(CASE WHEN unit1_2_old<>unit1_2 AND unit1_3_old<>unit1_3 THEN 1 ELSE 0 END) AS both_factors_changed
FROM dbo.Product_Changes;
