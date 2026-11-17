# PharmaCore Pharmacy User Workflows

| Field | Value |
|---|---|
| Purpose | Product-level journey map before detailed module specifications |
| Status | REVIEWED — workflow semantics require domain approval per module |
| Owning domain | Product Architecture |
| Evidence | [`../database/legacy-relationships.md`](../database/legacy-relationships.md), [`../database/legacy-data-quality.md`](../database/legacy-data-quality.md), [`../database/LEGACY_TABLE_COVERAGE_MATRIX.md`](../database/LEGACY_TABLE_COVERAGE_MATRIX.md) |
| Last reviewed | 2026-11-17 |

The table distinguishes source evidence from future product proposals. “Expected effect” is a target invariant to verify, not a claim that the legacy executable behaved exactly this way.

| Workflow | Trigger / actor | Domain owner | Source evidence | Expected state/effects | Key uncertainty |
|---|---|---|---|---|---|
| Maintain pharmacy identity and print intent | Owner or authorized administrator updates profile/settings | SystemSettings | `co_inf`, `barcode_temp`; existing study | Versioned configuration used by future print flows | Opaque flags and printer capability are not decoded |
| Authenticate and attribute staff | Staff signs in; administrator manages access | Identity + Employees | `Employee`, `EMP_CONTROL`, `user_login`, `Jobs` | Secure account/session and actor attribution | Password fields are never reused; permission flags are opaque |
| Create or maintain a product | Catalog user adds/edits an item | ProductsCatalog | `Products` and product reference tables | Stable product identity with preserved legacy ID and code history | Unit, barcode, deletion, and legal-status semantics are incomplete |
| Receive a purchase | Purchaser records supplier document and lines | Purchases + Inventory | `Purchase_header`, `Purchase_details`, `Product_Vendor`, `Vendor` | Posted document, supplier effect, and inventory movement in one controlled operation | Posting/return/cost/bonus semantics require verification |
| Put away or adjust stock | Stock user records opening stock, correction, or transfer | Inventory | `Product_Amount`, `Start_stock_*`, `Store_convert_*`, `Shortcoming` | Movement history and derived balance reconcile | Batch, expiry, units, negative-stock and adjustment approval rules are open |
| Sell/dispense an item | Cashier scans/selects item and accepts payment | Sales + Inventory + Cash | `Sales_header`, `Sales_details`, `Stores`, `Employee`, `Customer` | Posted sale, stock decrease, payment/cash effect, actor attribution | Payment, discount, customer, batch, and price semantics require approval |
| Return purchased goods | Authorized user records a supplier return | Purchases + Inventory + CashFinancial | `Back_purchase_*`, purchase flags | Reversal/return document linked to source purchase and stock/cash effects | Legacy return flags and linkage semantics need evidence |
| Return sold goods | Authorized user records a customer return | Sales + Inventory + CashFinancial | `Back_sales_*`, sales flags | Reversal/return document linked to source sale and stock/cash effects | Returnability, stock condition, and payment reversal are open |
| Manage customer relationship | Staff creates or uses a customer/class/contract | Customers + Sales | `Customer`, `Customer_Class`, `customer_contracts`, `Gedo_customers` | Stable customer identity and controlled credit/contract effect | Legacy sentinel customer values and contract rules are incomplete |
| Reconcile cash and balances | Manager closes/inspects cash and financial postings | CashFinancial | `Cash_depots`, `Cash_disk_close`, `Checks`, `Gedo_Financial`, `Account_Tree` | Posted cash/financial history reconciles to source documents | Accounting definitions and shift semantics are not verified |
| Run operational/historical report | Manager requests a filtered view | Reports | Consumes domain records; no independent source table | Backend-authoritative totals with documented date basis | Metric formulas, freshness, permissions, and reconciliation thresholds are open |
| Import legacy history | Migration operator runs an approved deterministic import | LegacyImport + owning modules | All approved source tables and mapping strategy | Staged, transformed, reconciled, rejected records with source IDs retained | Cutover, duplicate policy, and sensitive-field scope require approvals |

## Shared failure/recovery expectations

- A posted stock or financial document is corrected by an approved reversal/return/adjustment path, not destructive editing.
- A print failure never creates a second sale; reprint belongs to the owning transaction module and uses a historical template snapshot.
- An import reject is preserved with source table/key, reason, and run ID; it is not silently dropped.
- Concurrency and idempotency rules are defined at the owning workflow boundary before implementation.
