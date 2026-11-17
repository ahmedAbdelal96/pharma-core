# Legacy Data-Quality Findings

Only safe aggregates are recorded here. Password, token, identity, customer, supplier, and financial values were not selected or written to the repository.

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
| Sales_header | 24667 | bill_number=24616, bill_date=24656, update_uid=23512, update_date=23512, cust_name=24656, ticket_name=24616, ticket_id=24616, ticket_num=24616 | bill_number=39 |
| Sales_details | 39768 | exp_date=2479, back_unit=38371, back_gf_id=38371, update_uid=38371, update_date=38371 |  |
| Shortcoming | 6437 | update_uid=5899, vendor_id=1584 |  |
| Stores | 2 | store_name_en=2 |  |
| Customer | 25 | update_uid=17, update_date=19 | customer_insurance_code=24 |
| Customer_Class | 2 | insert_uid=2 |  |
| Gedo_Financial | 25877 | gf_code=25866, update_uid=25866 |  |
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
