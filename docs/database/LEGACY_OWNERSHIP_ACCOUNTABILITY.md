# Legacy Ownership and Accountability Review

**Status:** `ARCHITECTURE BASELINE — READY FOR OWNER REVIEW`
**Authority:** [`LEGACY_TABLE_COVERAGE_MATRIX.md`](./LEGACY_TABLE_COVERAGE_MATRIX.md)
**Rule:** Candidate ownership in the coverage matrix is evidence of possible consumers, not an approved business meaning.

## Accountability model

Every source table has exactly one migration mechanic owner: **LegacyImport**. That owner preserves provenance, staging, mapping, rejects, reconciliation, and evidence. It does not become the business owner of an ambiguous table.

For business accountability, the review distinguishes:

1. **Single accountable domain:** the domain that owns the approved target meaning and write contract.
2. **Field-level split:** one source table contains concepts owned by different domains; no table-wide meaning is invented. Each field family must be mapped separately.
3. **UNKNOWN business ownership:** the source semantics do not prove a domain. Product/Architecture names the reviewer and the table remains preserve/defer until a decision exists.
4. **Consumers:** domains that may read a public contract after the accountable owner approves it; consumers do not gain write authority.
5. **Historical owner:** LegacyImport retains restricted source evidence when no live business owner is approved.

The coverage matrix remains the only 113-row disposition inventory. This document records the accountability decision for its 53 composite candidate-owner rows without changing their exact dispositions.

## Composite candidate-owner review

| Source group | Tables reviewed | Accountable business decision | Migration/technical owner | Named reviewer and consumers |
|---|---|---|---|---|
| Branch/replication/technical structures | `barcode_temp`; `Branch_money_convert`; `Branch_money_order`; `Branch_order_details`; `Branch_order_header`; `Branches`; `Branches_back_purchase_details`; `Branches_back_purchase_header`; `Branches_cash_depots`; `Branches_Cash_disk_close`; `Branches_company_edit`; `Branches_convert_details`; `Branches_convert_header`; `Branches_customer`; `Branches_description_edit`; `Branches_employee_edit`; `Branches_group_edit`; `Branches_mail`; `Branches_Product_Amount`; `Branches_Product_amount_Change`; `Branches_products_edit`; `Branches_purchase_details`; `Branches_purchase_header`; `Branches_sales_details`; `Branches_sales_header`; `Branches_shortcoming`; `Branches_stores`; `Branches_unit_edit`; `Branches_Vendor`; `DB_online_update_Error`; `Flag`; `Gedo_branches`; `News_bar`; `Run_Backup`; `versions` | **UNKNOWN business ownership** for branch synchronization and technical replication. `barcode_temp` also has an unresolved product/settings distinction. No branch behavior or synchronization is activated from table names or zero rows. | LegacyImport for evidence; Platform only owns approved installation/runtime configuration | Product owner + Architecture. Potential consumers: Platform, Products, Inventory, Purchases, Sales, Customers, Reports after separate branch decision |
| Employee and access overlap | `EMP_CONTROL`; `Employee`; `Jobs`; `user_login` | **Field-level split:** Employees owns employment identity/job/profile fields; Identity owns account/access/session/security interpretation. No job or flag automatically grants a role. | LegacyImport for source observations and actor mapping | Identity + Employees. Consumers: all transaction domains through actor/public identity contracts |
| Employee money and attendance overlap | `Employee_absence_money`; `Employee_cash_advance`; `Employee_commission`; `Employee_custody_money`; `Employee_daily_time`; `Employee_deduction`; `Employee_over_commission`; `Employee_perks`; `Employee_salary`; `Employee_work_time` | **Field-level split:** employment/attendance context is Employees; monetary effect/accounting meaning is CashFinancial only after a finance decision. Empty tables do not authorize payroll or balances. | LegacyImport for restricted historical evidence | Employees + Finance owner. Consumers: Reports only after approved contracts |
| Online/catalog structures | `Product_online_Changes`; `Product_price_change`; `Products_online` | **UNKNOWN until semantic review:** ProductsCatalog may own a future product/publication/price meaning, but LegacyImport remains historical owner until source application behavior is verified. | LegacyImport | ProductsCatalog + Architecture. Consumers: Reports or Sales only after approved contract |
| Sites/installation overlap | `Sites` | **UNKNOWN whether product/company/site or platform installation metadata.** Do not merge with `platform_installations` or Products without evidence. | LegacyImport | Platform + ProductsCatalog reviewer; consumers none until mapped |

The rows with one candidate owner in the matrix remain accountable to that candidate domain only after the domain study and owner decision approve the target meaning. “Candidate owner” is not a permission to implement a module or to create a target table.

## Required row-level review evidence

Before any table with `TRANSFORM` disposition is promoted, its mapping record must contain: source table/key, accountable domain or `UNKNOWN`, technical migration owner, consumers, field classifications, target contract, disposition, reject/defer reason, sensitivity, reconciliation checks, and named approver. A composite label is not replaced by a guessed single owner merely to make a checklist green.
