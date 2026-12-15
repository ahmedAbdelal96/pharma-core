# 04 — Domain Migration Contracts

**Status:** IMPLEMENTED LOCAL DEVELOPMENT CONTRACTS; historical financial posting remains out of scope.

LegacyImport records immutable snapshots and orchestrates calls to the owning domain importers. The contracts below describe implemented local development behavior and explicit review boundaries.

| Domain | Sources/evidence | LegacyImport responsibility | Domain acceptance boundary | Safe default |
|---|---|---|---|---|
| Platform/SystemSettings | `co_inf`, `Stores`, `Branches*`, version/config structures | Preserve source tuples, raw blank/NULL/flag states, and zero-row structures | Platform/SystemSettings approves pharmacy identity, store scope, and settings semantics | No guessed branch or configuration value |
| Employees | `Employee`, `Jobs`, employee auxiliary tables, `EMP_CONTROL`, `user_login` | Stage IDs, jobs, raw lifecycle flags, restricted sensitive-field presence, actor coverage | Employees accepts employment identity; Identity separately enrolls selected accounts/roles | No account for every employee; no password/flag authority |
| Identity | `Employee.username`, login history, mapping evidence | Preserve candidate username and historical session evidence | Identity creates new credentials, assigns reviewed roles, and owns account/session state | No legacy hash, no current session from `user_login` |
| ProductsCatalog | `Products`, `Product_*`, groups, units, descriptions, `Companys`, `Sites` | Preserve product/source identifiers, candidates, duplicates, and unresolved references | Products accepts product identity, lifecycle, company relationship, barcode/unit meaning | No merge or sellable status from a source flag alone |
| Inventory | `Product_Amount`, change/update tables, `Stores`, shortages, opening/transfer structures | Preserve snapshot/change evidence and quantity/expiry/counter raw values | Inventory chooses one opening baseline and approves movement semantics | No replay of incomplete history and no snapshot+movement double count |
| Purchases | Vendor/company/product-vendor, purchase/return/order/temp structures | Preserve headers/details, composite keys, units, prices, dates, source actors | Purchases accepts historical document state; Inventory/CashFinancial separately approve effects | Historical/unposted; no old receipt or payable posting |
| Sales/POS | Sales/return/delivery/class structures, customer references, financial candidates | Preserve exact headers/details, sentinels, missing dates/numbers, returns, composite links | Sales accepts historical document/reconciliation state; Inventory/CashFinancial approve effects | No invented invoice metadata, customer, payment, or stock deduction |
| Customers | `Customer`, `Gedo_customers`, sales attribution | Preserve `(lineage, table, source ID)`, contact/lifecycle evidence, and financial candidates | Customers importer creates source-backed customer identity only; CashFinancial separately approves balances/credit | Sentinel `0` is never a customer; imported rows start inactive, cash-only, and flagged for lifecycle review |
| Suppliers | `Vendor`, `Product_Vendor`, `Companys`, `Gedo_Vendors` | Preserve supplier IDs, company references separately, and raw purchase price/discount evidence | Suppliers/Purchases importer creates blocked suppliers and inactive product links; commercial price activation is a separate review | No Companys/Vendor merge, `LastBuyPrice` inference, or balance posting |
| CashFinancial | Gedo_Financial, account tree, depots, bank, customer/vendor history | Preserve raw types, IDs, candidate references, and ambiguity | CashFinancial approves codebook, direction, timing, and opening baseline | No live financial effect from positive amount or matching `gf_id` |
| Reports | Cross-domain reconciled contracts | Preserve provenance, date basis, population, reconciliation status | Reports defines metrics and consumes authoritative facts | Unreconciled history is not a confirmed KPI |

## Identity and account enrollment

Employee migration and account provisioning are separate transactions/contracts. The canonical current relationship is `employees.user_account_id` optional unique with `ON DELETE SET NULL`. Legacy usernames are candidates only. The owner selects which employees receive accounts; Identity creates a new credential with the official PasswordHasher and assigns roles explicitly. Job titles and `EMP_CONTROL` fields do not grant permissions.

## Historical versus operational state

Every domain document has at least two independent dimensions: source preservation status and target operational/posting status. A row can be preserved and fully reconciled as historical while remaining ineligible for live stock, payment, payable, receivable, or sale posting.
