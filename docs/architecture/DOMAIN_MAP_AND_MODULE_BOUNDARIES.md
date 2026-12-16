# PharmaCore Domain Map and Module Boundaries

| Field | Value |
|---|---|
| Purpose | Product-wide logical domains, ownership, and dependency direction |
| Status | REVIEWED — candidate boundaries require owner approval per domain |
| Owning domain | Principal Architecture |
| Evidence | [`../product/PRODUCT_CAPABILITIES_AND_SCOPE.md`](../product/PRODUCT_CAPABILITIES_AND_SCOPE.md), [`../database/LEGACY_TABLE_COVERAGE_MATRIX.md`](../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [`PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`](PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md) |
| Last reviewed | 2026-11-18 |

## Boundary rule

The legacy schema is evidence, not the module map. A source table may support several workflows, but one module owns each new write model. Modules interact through small typed public in-process contracts in the single ASP.NET Core runtime. No module reads another module's private entities, repository, controller, or implementation service. Reports consume authoritative domain read contracts and never become a second source of truth.

## Candidate module map

| Module | Owns | Legacy evidence | Consumes | Dependencies | Confidence |
|---|---|---|---|---|---|
| Platform | Installation identity and deployment context | Existing PostgreSQL foundation; `Sites` is separate legacy location evidence | None | None | VERIFIED technical boundary |
| SystemSettings | Pharmacy identity and approved configuration intent | `co_inf`, `barcode_temp`, `Branches` schema | Platform; Identity authorization | Platform, protected setup | VERIFIED source / PROPOSED target |
| Identity | Accounts, credentials, roles, permissions, sessions, security audit | `Employee`, `EMP_CONTROL`, `user_login` | Employees for optional attribution | Platform; approved auth design | VERIFIED source concepts / UNKNOWN semantics |
| Employees | Staff identity, lifecycle, job reference, account link | `Employee`, `Jobs`, employee auxiliary tables | Identity public account contract | Identity optional | VERIFIED relationships / UNKNOWN HR semantics |
| ProductsCatalog | Product identity, codes, barcodes, units, groups, descriptions, companies, product policies | `Products`, `Product_*`, `Product_groups`, `Product_description`, `Product_Dose`, `Companys`, `Sites` | SystemSettings only for presentation config; Identity | None after Platform | VERIFIED source / PROPOSED target |
| Inventory | Stores, stock quantities, batches/expiry, movements, opening stock, transfers, shortages | `Product_Amount`, `Product_amount_*`, `Start_stock_*`, `Store_convert_*`, `Shortcoming`, `Stores` | ProductsCatalog, Employees, Identity | ProductsCatalog | VERIFIED joins / UNKNOWN semantics |
| Purchases | Supplier purchase documents, lines, returns, supplier-facing effects | `Vendor`, `Gedo_Vendors`, `Purchase_*`, `Back_purchase_*`, `Order_*`, `Product_Vendor` | ProductsCatalog, Inventory, Employees, CashFinancial | ProductsCatalog + Inventory |
| Sales | Sale/POS documents, lines, returns, delivery variant, posting intent | `Sales_*`, `Back_sales_*`, `Sales_delivery_*`, `Sale_classes` | ProductsCatalog, Inventory, Customers, Employees, CashFinancial, SystemSettings reader | ProductsCatalog + Inventory + secure actor |
| Customers | Customer identity, classes, areas, contracts, customer history, approved eligibility policy | `Customer`, `Customer_Class`, `Customer_Area`, `customer_contracts`, `Gedo_customers` | Identity/Employees for attribution; CashFinancial only through approved balance/eligibility contract | None; consumed by Sales |
| CashFinancial | Cash, checks, account tree, financial postings, installments, supplier/customer balances | `Gedo_Financial`, `Account_Tree`, `Cash_depots`, `Cash_disk_close`, `Checks`, `installment*`, `Tuning_accounts*`, employee money tables | Sales, Purchases, Customers, Employees | Approved accounting definitions |
| Reports | Query/read models and report contracts, never posted business truth | Cross-domain source contracts | All approved domains | Domain read contracts |
| LegacyImport | Staging, mapping, reconciliation, reject evidence, cutover orchestration | All approved source tables; no runtime business ownership | Every owning module's import contract | Approved mappings and isolated source |

## Dependency direction

```mermaid
flowchart LR
  Platform --> SystemSettings
  Platform --> Identity
  Identity --> Employees
  ProductsCatalog --> Inventory
  ProductsCatalog --> Purchases
  Inventory --> Purchases
  Inventory --> Sales
  Customers --> Sales
  Employees --> Purchases
  Employees --> Sales
  Purchases --> CashFinancial
  Sales --> CashFinancial
  SystemSettings --> Sales
  ProductsCatalog --> Reports
  Inventory --> Reports
  Purchases --> Reports
  Sales --> Reports
  CashFinancial --> Reports
  LegacyImport -. approved import contracts .-> ProductsCatalog
  LegacyImport -. approved import contracts .-> Inventory
  LegacyImport -. approved import contracts .-> Purchases
  LegacyImport -. approved import contracts .-> Sales
```

The arrows are candidate read/coordination dependencies, not permission to build all modules together. A cycle in posted writes is a design defect and must be resolved by an owning service/transaction boundary.

## Corrected legacy-source ownership boundaries

LegacyImport owns staging, mapping, rejects, and reconciliation for every source table; it does not own the business meaning or the target write model. The following four rows were previously generic and now have evidence-backed candidate ownership without treating names as proof of all relationships:

| Legacy source | Candidate target owner | LegacyImport responsibility | Evidence and boundary | Confidence |
|---|---|---|---|---|
| `Back_Sales_details` (1,388) | Sales | Stage source rows and verify header/original-line linkage before any return posting | Non-null `back_sales_id`, `sales_id`, `product_id`, `details_id`, `back_amount`, `back_unit`, `back_price`, and discount fields match a sales-return detail shape; no quantified parent joins are currently recorded | VERIFIED schema / UNKNOWN posting semantics |
| `Gedo_employee` (0) | CashFinancial candidate | Preserve zero-row structure and defer mapping | `emp_id`, type, and money columns suggest an employee-related financial record, but there are no rows and no verified join | VERIFIED schema / UNKNOWN meaning |
| `Gedo_installment` (0) | CashFinancial candidate | Preserve zero-row structure and defer mapping | `f_id`, `cu_id`, type, and money columns suggest an installment record, but parent and posting semantics are unverified | VERIFIED schema / UNKNOWN meaning |
| `Sale_classes` (2) | Sales candidate | Preserve both rows and defer transformation until usage is evidenced | `sale_class_id`, code, name, actor, and date fields support a Sales reference candidate; no consumer join was established | VERIFIED schema / UNKNOWN usage |

These classifications do not create foreign keys, merge similarly named tables, or authorize implementation. ProductsCatalog reads the product references in sales returns and sale classification only through approved public contracts; it does not own the return or financial record.

## CashFinancial discovery boundary — 2026-11-18

CashFinancial is a focused pharmacy cash/subledger boundary until the owner approves broader accounting. It owns approved payment effects, customer/supplier balance effects, cash movements, optional cashier sessions, reversals, and reconciliation status. It does not own Sales/Purchases commercial totals, Inventory quantities, Customer/Vendor identity, or Reports formulas. `Gedo_Financial`, `Account_Tree`, `Cash_depots`, and related structures are staged evidence until raw types, directions, account roles, and opening-balance policy are verified. See [`cash-financial/README.md`](../modules/cash-financial/README.md).

## Reports/Analytics boundary — 2026-11-18

Reports owns a static typed catalog, metric definitions, read-only query orchestration, provenance/freshness, authorized exports, and reconciliation views. It has no independent business fact source and cannot write Sales, Purchases, Inventory, Customer, Employee, ProductsCatalog, or CashFinancial truth. Source domains own public reporting read contracts. Modern posted facts, historical evidence, and explicitly reconciled continuity remain separate. R0 architecture is approved at [`reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md`](../modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md); R1–R7 are implementation phases, not owner-approval gates.

## Identity/Employees correction — 2026-11-18

The current code and EF mapping establish `employees.user_account_id` as the only current Employee–UserAccount relationship: optional, unique when present, and `ON DELETE SET NULL`. Employees is not an authentication module, and Identity is not an HR module. Legacy `Employee.pass` is excluded; `user_login` is historical audit; `EMP_CONTROL` is archived evidence with no automatic grants. The Employees deep-discovery package is [`../modules/employees/README.md`](../modules/employees/README.md), and implementation is blocked pending owner decisions.
