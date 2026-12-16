SELECT count(*)
FROM catalog_products
WHERE lifecycle = 'Active'
  AND name_ar ILIKE '%مسكن%';
