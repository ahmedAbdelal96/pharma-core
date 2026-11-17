# PharmaCore Domain Map and Module Boundaries

| Field | Value |
|---|---|
| Purpose | Product-wide logical domains, ownership, and dependency direction |
| Status | REVIEWED — candidate boundaries require owner approval per domain |
| Owning domain | Principal Architecture |
| Evidence | [`../product/PRODUCT_CAPABILITIES_AND_SCOPE.md`](../product/PRODUCT_CAPABILITIES_AND_SCOPE.md), [`../database/LEGACY_TABLE_COVERAGE_MATRIX.md`](../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [`PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`](PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md) |
| Last reviewed | 2026-11-17 |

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
| Customers | Customer identity, classes, contracts, customer history | `Customer`, `Customer_Class`, `customer_contracts`, `Gedo_customers` | Identity/Employees only for attribution | None; consumed by Sales |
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
