# PharmaCore Cross-Module Workflows

| Field | Value |
|---|---|
| Purpose | Shared workflow boundaries and effects before detailed module implementation |
| Status | REVIEWED — target invariants are proposed until domain approval |
| Owning domain | Principal Architecture |
| Evidence | [`../product/PHARMACY_USER_WORKFLOWS.md`](../product/PHARMACY_USER_WORKFLOWS.md), [`../database/legacy-relationships.md`](../database/legacy-relationships.md), [`../database/migration-and-reconciliation-strategy.md`](../database/migration-and-reconciliation-strategy.md) |
| Last reviewed | 2026-11-18 |

The legacy database declares zero foreign keys. The relationships below use the observed candidate joins and explicitly separate verified source evidence from proposed PharmaCore behavior.

## 1. Product creation and maintenance

| Aspect | Boundary |
|---|---|
| Trigger/actor | Authorized catalog user creates or changes an item |
| Owner | ProductsCatalog |
| Entities | Product identity, code history, barcode candidates, unit definitions, group/description/company references |
| Evidence | `Products.product_id`, product code/name fields; `Product_units`, `Product_groups`, `Product_description`, `Product_Dose`, `Companys`; key relationships require targeted verification |
| State | Draft/active/retired semantics are proposed; legacy `active`/`deleted` meaning is UNKNOWN |
| Effects | No stock or financial change until an approved inventory/purchase/sales workflow posts it |
| Recovery | Preserve historical identifiers; use controlled correction/retirement, not destructive deletion |
| Open | Barcode uniqueness scope, unit conversion, legal classification, price history, duplicate merge policy |

The Products study verified the source table name `Product_units`; no exact `Product_Unit` table is present in the inventory. It also found `Products.company_id` and `Companys.company_id` as a candidate reference, with no separate `Product_Company` table and no declared foreign key. `Product_Vendor` is a separate product/supplier association with complete candidate joins to `Products` and `Vendor`; it must not be treated as proof that `Companys` and `Vendor` are the same business role.

## 2. Purchase receipt and stock increase

```mermaid
sequenceDiagram
  actor P as Purchaser
  participant PU as Purchases
  participant PC as ProductsCatalog
  participant IN as Inventory
  participant CF as CashFinancial
  P->>PU: prepare supplier document
  PU->>PC: resolve product/unit identity
  PU->>IN: post approved stock movement
  PU->>CF: record approved payable/cash effect
  PU-->>P: committed document or actionable reject
```

| Aspect | Boundary |
|---|---|
| Evidence | `Purchase_header`→`Purchase_details` exact joins; header→`Vendor`/`Stores`; `Product_Vendor` joins products/vendors; money is SQL Server `money`, quantities include `float` |
| Proposed invariant | A posted purchase, its accepted lines, stock movement, and financial effect are committed under an owning service boundary or a recoverable posting state |
| Failure/recovery | Unresolved product/unit/vendor or invalid amount rejects before posting; downstream failure leaves an explicit pending/retry state, never a silent partial total |
| Open | `back`, `sell_back`, `order_id`, bonus (`bouns`), tax, cost valuation, posting dates, and return linkage |

The 2026-11-18 isolated aggregate profile found `Purchase_details.amount` positive in all 13,555 rows but fractional in 257, no explicit purchase-unit column, `bouns` positive in only one row, and `Purchase_header.order_id` unmatched for all 811 headers because the order tables are empty. These are evidence gates, not permission to normalize or post quantities.

## 3. Sale/dispensing and stock decrease

| Aspect | Boundary |
|---|---|
| Trigger/actor | Cashier/pharmacist scans or selects an item and confirms payment |
| Owner | Sales; Inventory owns stock mutation; CashFinancial owns payment/cash record |
| Evidence | `Sales_header`→`Sales_details`, header→`Stores`/`Employee`; product joins are exact for non-null detail keys; customer join has 24,616 orphan/sentinel rows |
| Proposed state | Draft cart → posted sale → approved return/reversal; no destructive edit after posting |
| Effects | Backend-authoritative price/discount/quantity/expiry decisions; stock movement and payment/cash effect are attributable to the sale |
| Failure/recovery | Conflict or unavailable stock leaves no posted sale; print failure never duplicates the sale; return/reprint uses source transaction |
| Open | Negative stock, batch selection, unit conversion, payment methods, discounts, customer credit, `class`/`sale_class`, delivery semantics, ticket fields |

## 4. Returns

`Back_purchase_header/details` and `Back_sales_header/details` are separate source structures with small but non-zero history. They must be treated as historical return evidence, not discarded backup tables. Target return documents should link to the original posted document where the source relationship can be verified; otherwise retain an explicit unlinked legacy reference and reconciliation status.

The Suppliers/Purchases profile verified all 61 return details match one of the three return headers, but it found no proven original purchase-document or purchase-line link: `Purchase_header.back_number` had zero numeric matches to return-header IDs, and detail IDs are not globally unique. A return therefore cannot receive a fabricated original-line link or automatic stock/financial reversal.

## 5. Stock correction, opening stock, and transfer

| Workflow | Evidence | Owner/effect | Open decisions |
|---|---|---|---|
| Opening stock | `Start_stock_header/details` (zero rows in backup) | Inventory creates auditable opening movements, not arbitrary balance overwrite | Whether zero-row structure is a future workflow or schema residue |
| Store transfer | `Store_convert_header/details` (zero rows) | Inventory transfers between stores with paired out/in movements | Unit, valuation, approval, and branch/store scope |
| Stock correction | `Product_amount_Change`, `Product_amount_update`, `Product_amount_reg_update` | Inventory records reasoned adjustment and actor; derived balance reconciles | Which update tables are history versus synchronization/technical state |
| Shortcoming | `Shortcoming` 6,437 rows; many product/vendor candidate orphans | Inventory owns shortage intent; Products/Suppliers are read dependencies | `vendor_id` semantics and 3,983 unmatched product keys must be reconciled |

The Inventory study adds an explicit source-of-truth guard: `Product_Amount` is a current-position/snapshot candidate, not a proven movement ledger. A future import must choose one approved opening-baseline path per stock identity and must not both load that snapshot and replay equivalent change/update or purchase/sale history.

## 6. Customers, suppliers, employees, and accounts

- Customer identity is owned by Customers; Sales and CashFinancial consume public read/credit contracts. Sentinel/default customer values must not become a real person.
- Supplier identity is owned by Purchases; supplier balances belong to CashFinancial only after accounting semantics are approved.
- `Vendor`, `Companys`, and `Gedo_Vendors` remain distinct source concepts until role/accounting evidence is approved. All 811 purchase headers map to `Vendor`; only 1/811 header `gf_id` candidates match `Gedo_Financial`, so Purchases must not infer payable/payment effects.
- Employee identity is owned by Employees; account/permission decisions remain in Identity. Legacy password material is never imported.
- Transaction actor attribution preserves the source employee ID or an explicit unresolved actor record; it never silently maps to a default employee.

## 7. Reporting

Reports query authoritative posted domain records. A report definition must specify grain, date basis, filters, permission, freshness, totals, and reconciliation source before implementation. The report module may cache a read model only with a measured need and explicit invalidation/refresh evidence; it cannot recalculate stock, money, profit, or expiry semantics independently.

## Sales/POS evidence guardrails — 2026-11-18

The Sales/POS profile adds a transaction-history guard: exact counts are 24,656 headers and 39,747 detail rows; the apparent 21-row gap from metadata is not an orphan population. All exact detail rows match their header and product, but the sales source lacks bill number/date on every exact header and uses raw customer `0` for 24,616 headers. The target therefore preserves source identifiers and insertion timestamps, models walk-in/sentinel evidence explicitly, and does not invent invoice dates or customers. The 39,747 `Product_Amount` candidate joins do not authorize stock mutation.

For sales returns, all 1,388 return details match a return header, sale header, and product, and the composite `(sales_id, details_id)` matches a source sale line. However, 12 composite pairs repeat and `details_id` alone is ambiguous for every return row. Sales must stage and reconcile those rows before any Inventory or CashFinancial reversal. Print failure, payment uncertainty, and retry behavior must remain separate from the sale-posting effect so a receipt retry cannot create a duplicate sale.

## 8. Customer registration, attribution, and account review

| Aspect | Boundary |
|---|---|
| Trigger/actor | Authorized staff searches or creates a customer; cashier optionally attaches a registered customer to a sale |
| Owner | Customers owns identity and policy; Sales owns attribution/document; CashFinancial owns money/credit effects |
| Evidence | `Customer=25`, `Customer_Class=2`, `Customer_Area=1`, `customer_contracts=0`, `Gedo_customers=78`; exact Sales attribution is 24,616 raw sentinel `0` and 40 registered references |
| Proposed state | Walk-in or registered attribution → immutable sale snapshot; customer profile Active/Retired/Review state; financial result Approved/Unknown/Unreconciled |
| Effects | Customer profile write only in Customers; sale, stock, payment, and ledger effects remain with their owning modules |
| Failure/recovery | Duplicate candidate, forbidden access, stale edit, unknown balance, or unresolved source mapping remains visible and recoverable; no fake customer or zero-balance fallback |
| Open | Identity merge, lifecycle flags, class/area meaning, credit/balance semantics, contract/insurance capability, privacy/export scope |

The exact `customer_contracts=0` and blank insurance-code evidence means the product must not expose a complete insurance/contract workflow by default. `Gedo_customers` and financial ID overlaps are staged evidence, not a customer balance formula.

## 9. CashFinancial source-of-truth boundary — 2026-11-18

| Concern | Owner | Contract guard |
|---|---|---|
| Commercial sale/purchase and return | Sales/Purchases | Own immutable document and line snapshots; do not infer payment from totals or `gf_id` |
| Payment/tender confirmation | CashFinancial | Intent → confirmed tender → posted effect; idempotent and actor-authorized |
| Customer/supplier balance effect | CashFinancial | Customers/Vendors expose identity/eligibility; no second editable balance |
| Stock effect | Inventory | Financial module does not duplicate quantity or valuation truth |
| Cash session/drawer | CashFinancial, if approved | Expected cash derives from approved effects; counted cash is an attested input |
| Legacy financial evidence | LegacyImport | Preserve source tuple/raw types/classification; ambiguous rows remain unreconciled |
| Financial reporting | Reports | Consume reconciled facts with grain, date basis, freshness, and status |

The current exact profile found 25,866 `Gedo_Financial` rows, 24,616 matched Sales references, 1 matched Purchase reference, 1,183 matched Sales-return references, and 3 matched Purchase-return references. All 3 purchase-return financial IDs also occur in the Sales reference family. This is a source-aware reconciliation boundary, not permission to create postings from joins. See [`cash-financial/02_FINANCIAL_SOURCE_INTERPRETATION.md`](../modules/cash-financial/02_FINANCIAL_SOURCE_INTERPRETATION.md).

## Employee/account lifecycle boundary — 2026-11-18

Employee retirement or suspension is an Employees-owned mutation coordinated with Identity: Identity suspends the linked account and revokes sessions, while historical actor attribution remains immutable. A job change does not alter roles. Account creation, credential reset, role assignment, direct permission overrides, and recovery remain Identity-owned. The five Employee rows, eight Jobs rows, 2,065 historical login rows, and 100% profiled actor coverage are evidence; they do not authorize automatic account provisioning or permission mapping.

## 10. Reports/Analytics contract — 2026-11-18

Reports consumes typed read contracts from Sales, Purchases, Inventory, Customers, Employees, and CashFinancial. It owns metric definitions, filter/query orchestration, freshness/provenance metadata, export policy, and reconciliation views; it does not write domain facts or reinterpret legacy columns.

Every report declares grain, date basis/timezone, store scope, status and return treatment, units/precision, permission, freshness, pagination, export behavior, and reconciliation status. Legacy evidence, PharmaCore posted facts, and reconciled continuity remain distinct populations. A blocked or unreconciled metric is a structured warning/status, never an unexplained zero.

The approved Reports architecture and metric contract are [`reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md`](../modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md). Reports consumes typed read-only facts from owning modules and does not write business data. Implement the phased catalog without a warehouse or generic query builder; keep operational postings, legacy evidence, and reconciled continuity distinct.
