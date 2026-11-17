# PharmaCore Product Capabilities and Scope

| Field | Value |
|---|---|
| Purpose | Product-wide capability map and scope boundary |
| Status | REVIEWED — owner approval required for business decisions |
| Owning domain | Product Architecture |
| Evidence | [`../database/legacy-schema-inventory.md`](../database/legacy-schema-inventory.md), [`../database/legacy-relationships.md`](../database/legacy-relationships.md), [`../database/LEGACY_TABLE_COVERAGE_MATRIX.md`](../database/LEGACY_TABLE_COVERAGE_MATRIX.md) |
| Last reviewed | 2026-11-17 |
| Related | [`../architecture/DOMAIN_MAP_AND_MODULE_BOUNDARIES.md`](../architecture/DOMAIN_MAP_AND_MODULE_BOUNDARIES.md), [`../decisions/DECISION_REGISTER.md`](../decisions/DECISION_REGISTER.md) |

## Product intent

PharmaCore is a long-lived Egyptian pharmacy operating platform replacing an existing system. It must support real pharmacy identity, staff, product/catalog, purchasing, inventory, selling, customer/supplier balances, cash/financial history, and reporting only where the legacy evidence and approved product requirements support them. PostgreSQL becomes the runtime authority after a deterministic, reconciled migration; it is not a disconnected reimplementation.

## Candidate capability map

| Capability | Business purpose | Evidence | Candidate owner | Confidence | Scope now |
|---|---|---|---|---|---|
| Platform and installation | Identify the PharmaCore installation and environment | Existing PostgreSQL foundation | Platform | VERIFIED | Implemented foundation |
| Pharmacy settings and printing | Maintain pharmacy identity, approved configuration, and browser-safe print intent | `co_inf` one row, `barcode_temp`, current System Settings study | SystemSettings | INFERRED/PROPOSED | Discovery package complete; no implementation in this assignment |
| Identity and access | Secure accounts, roles, permissions, sessions, and security audit | `Employee`, `EMP_CONTROL`, `user_login` | Identity | VERIFIED source concepts / UNKNOWN semantics | Future detailed discovery |
| Employees | Maintain staff identity, lifecycle, job references, and account links | `Employee`, `Jobs` | Employees | VERIFIED relationships / UNKNOWN lifecycle semantics | Future detailed discovery |
| Products and catalog | Maintain product identity, names, codes, units, descriptions, groups, companies, and sale rules | `Products`, `Product_units`, `Product_groups`, `Product_description`, `Product_Dose`, `Companys`, `Sites` | ProductsCatalog | VERIFIED source tables / INFERRED behavior | First business-domain discovery |
| Inventory and stock | Maintain store stock, quantities, batches/expiry, movements, opening stock, transfers, and shortages | `Product_Amount`, `Product_amount_Change`, `Product_amount_update`, `Product_amount_reg_update`, `Start_stock_*`, `Store_convert_*`, `Shortcoming`, `Stores` | Inventory | VERIFIED joins / UNKNOWN unit and expiry semantics | High-risk discovery |
| Suppliers and purchases | Record suppliers, purchase documents, details, returns, and supplier-facing financial effects | `Vendor`, `Gedo_Vendors`, `Purchase_*`, `Back_purchase_*`, `Order_*`, `Product_Vendor` | Purchases | VERIFIED source joins / UNKNOWN posting semantics | High-risk discovery |
| Sales and POS | Record sale documents, line items, returns, delivery variants, customer attribution, cashier, payment, and stock effects | `Sales_*`, `Back_sales_*`, `Sales_delivery_*`, `Sale_classes` | Sales | VERIFIED source structures / UNKNOWN state semantics | Highest operational-risk discovery |
| Customers | Maintain customer identity, classes, contracts, and historical customer references | `Customer`, `Customer_Class`, `customer_contracts`, `Gedo_customers` | Customers | VERIFIED source concepts / UNKNOWN balance semantics | Future detailed discovery |
| Cash and financial operations | Record cash depots, checks, financial postings, account tree, installments, and employee cash relationships | `Gedo_Financial`, `Account_Tree`, `Cash_depots`, `Cash_disk_close`, `Checks`, `installment*`, `Employee_*_money`, `Tuning_accounts*` | CashFinancial | VERIFIED source structures / UNKNOWN accounting definitions | Separate financial discovery |
| Reporting and analytics | Answer operational and historical questions from authoritative domains | Cross-domain consumers of posted records | Reports | PROPOSED; metric definitions not verified | Discover after source domains |
| Branch and synchronization support | Preserve or explicitly defer multi-branch replication and zero-row branch workflow evidence | `Branches*`, `Gedo_branches`, `Branch_*`, `co_inf.branch_id` | Platform/LegacyImport boundary | VERIFIED schemas / UNKNOWN operational use | Do not implement branch behavior yet |
| Delivery/online/technical operations | Preserve delivery, online sync, version, backup, error, news, and tuning evidence without confusing it with active business ownership | `Sales_delivery_*`, `*_online*`, `versions`, `Run_Backup`, `DB_online_update_Error`, `News_bar`, `Flag` | Owning domain or LegacyImport | VERIFIED tables / UNKNOWN behavior | Classify before implementation |

## Product-wide non-goals for this phase

- No new business APIs, entities, migrations, pages, authentication flows, import executable, or hardware companion.
- No invented tax, fiscal integration, controlled-medicine, branch, FEFO, profit, valuation, or payment rules.
- No silent deletion of historical, temporary, zero-row, or apparently obsolete source tables.
