# PharmaCore Business Invariants and Data Ownership

| Field | Value |
|---|---|
| Purpose | Product-wide source-of-truth, ownership, and safety rules |
| Status | REVIEWED — proposed invariants require domain approval before implementation |
| Owning domain | Principal Architecture |
| Evidence | [`DOMAIN_MAP_AND_MODULE_BOUNDARIES.md`](DOMAIN_MAP_AND_MODULE_BOUNDARIES.md), [`CROSS_MODULE_WORKFLOWS.md`](CROSS_MODULE_WORKFLOWS.md), frontend pharmacy safety references, legacy relationship evidence |
| Last reviewed | 2026-11-18 |

## Ownership map

| Entity/concept | Authoritative module | Legacy source | Permitted writers | Consumers | Migration requirement |
|---|---|---|---|---|---|
| Installation | Platform | Existing PostgreSQL foundation; `Sites` is separate legacy evidence | Platform setup | All modules | Preserve installation identity |
| Pharmacy identity/configuration | SystemSettings | `co_inf` | Authorized settings workflow/bootstrap prerequisite | Printing, reports, future modules via reader | Preserve raw values and blank/null states |
| Account/role/permission | Identity | `Employee`, `EMP_CONTROL`, `user_login` | Identity only | All protected modules via auth/public contract | Never import password hashes or opaque permissions blindly |
| Employee | Employees | `Employee`, `Jobs` | Employees | Actor attribution, Identity link | Preserve `emp_id`, unresolved fields/rejects |
| Product | ProductsCatalog | `Products`, `Product_*`, `Companys`, `Sites` | ProductsCatalog | Inventory, Purchases, Sales, Reports | Preserve `product_id`, code/barcode history and duplicate decisions |
| Unit/conversion | ProductsCatalog with Inventory validation | `Products.product_unit*`, `Product_units`, transaction unit fields | ProductsCatalog | Inventory, Purchases, Sales | No guessed box/strip/tablet conversion |
| Batch/expiry | Inventory | `Product_Amount`, purchase/sales detail `exp_date` | Inventory posting services | Sales, Purchases, Reports | Preserve date precision and null/invalid values |
| Stock quantity/movement | Inventory | `Product_Amount`, update/change/start/transfer tables | Inventory only | Purchases, Sales, Reports | Treat `Product_Amount` as snapshot candidate until proven; one approved baseline plus movements; no duplicate cached truth |
| Purchase document | Purchases | `Purchase_*`, `Back_purchase_*`, `Order_*` | Purchases | Inventory, CashFinancial, Reports | Header/detail/total/return reconciliation |
| Sale document | Sales | `Sales_*`, `Back_sales_*`, delivery tables | Sales | Inventory, CashFinancial, Reports | Preserve historical IDs, dates, actors, customer references, returns |
| Customer | Customers | `Customer`, class/contracts, `Gedo_customers` | Customers | Sales, CashFinancial, Reports | Sentinel and orphan policy |
| Supplier | Purchases | `Vendor`, `Gedo_Vendors`; `Companys` is a separate candidate company/manufacturer source | Purchases | Purchase, CashFinancial, Reports | Preserve source IDs; do not merge roles by name/code/phone; financial references remain classified |
| Cash/financial posting | CashFinancial | `Gedo_Financial`, `Account_Tree`, cash/check/installment tables | CashFinancial | Reports, Sales, Purchases | Do not invent accounting formula or opening balance |
| Report | Reports read contract only | None as independent source | Reports cannot post domain truth | Users | Reconcile against owning module records |

## Cross-domain invariants

1. **Identity:** Every migrated target record retains a source system/table/key or an explicit reason that no source key exists.
2. **Barcodes:** A barcode is not assumed unique, numeric, or globally authoritative until product evidence defines scope and duplicate handling.
3. **Units:** Box, strip, tablet, ampoule, and other units require explicit definitions and conversion invariants; no arbitrary fractions.
4. **Expiry:** Preserve source null/date precision. Do not convert month/year to the first day of a month without approval.
5. **Stock:** Inventory owns movements and derived balances. Purchases, Sales, returns, transfers, and adjustments write through Inventory contracts; reports do not maintain a second balance.
6. **Legacy stock snapshots:** A legacy quantity snapshot is not replayed as a movement. Migration chooses one opening baseline path per stock identity and preserves incomplete historical source evidence separately.
7. **Money:** Backend uses decimal with explicit precision/scale and a documented rounding/currency policy. Frontend never computes authoritative totals.
8. **Posting:** Draft and posted states are distinct. Posted documents are corrected through returns/reversals/adjustments, not destructive edits.
9. **Payments/cash:** A sale or purchase's payment/cash effect is recorded by CashFinancial only after payment semantics are approved; a money column, `gf_id`, or `Gedo_Vendors` row alone does not prove a payment or payable workflow.
10. **Concurrency/idempotency:** Cross-module posting has one owning transaction boundary plus an idempotency/concurrency strategy where retries can repeat effects.
11. **Audit attribution:** Actor/source identity and reason are preserved; unresolved legacy actors remain explicit rejects or unknown references.
12. **History:** Historical documents, returns, balances, and technical records are preserved or explicitly deferred with a reason and reconciliation outcome.
13. **Security:** Authorization is backend-authoritative; UI visibility never grants access. Production bootstrap cannot use an empty-table check.
14. **Reports:** Reports consume authoritative contracts and reconcile to domain totals; no report formula becomes a hidden source of truth.

## Must be decided before dependent implementation

| Decision | Affected domains | Why it matters |
|---|---|---|
| Product duplicate/barcode policy | Products, Inventory, Sales | Determines deterministic migration and sale lookup |
| Unit and quantity semantics | Products, Inventory, Purchases, Sales | Prevents stock drift and unsafe fractional quantities |
| Batch/expiry model and date precision | Inventory, Purchases, Sales | Controls dispensing safety and historical reconciliation |
| Stock posting/negative-stock/adjustment policy | Inventory, Purchases, Sales | Defines source of truth and failure behavior |
| Money precision/rounding/cost valuation | Purchases, Sales, CashFinancial, Reports | Prevents total and profitability divergence |
| Posted document and return lifecycle | Purchases, Sales, CashFinancial | Protects historical and financial integrity |
| Account/employee/permission mapping | Identity, Employees, all modules | Prevents insecure access and wrong actor attribution |
| Customer/supplier duplicate and balance rules | Customers, Purchases, Sales, CashFinancial | Prevents divergent balances |
| Supplier/company role and financial reference policy | Purchases, Products, CashFinancial | Prevents merging manufacturers/distributors and guessing payables from `gf_id` |
| Purchase quantity/unit/bonus and return linkage | Purchases, Products, Inventory | Prevents wrong stock effects and fabricated return reversals |
| Report definitions/date basis/reconciliation | Reports and all source domains | Prevents misleading dashboards |

## Sales/POS evidence guardrails

- The exact restored-source sales population is 24,656 headers and 39,747 details. The older metadata counts 24,667/39,768 must not be used for migration totals; the 21-row difference is stale metadata and the exact scan found no orphan detail rows.
- A non-null legacy `customer_id` is not proof of a Customer relationship: 24,616 sale headers use raw `0` and only 40 match `Customer`. The target must keep a first-class walk-in/sentinel outcome without fabricating a person.
- `Product_Amount` coverage for every observed sale line is a candidate snapshot relationship only. Sales cannot treat it as proof that stock was deducted, and Inventory remains the sole stock writer.
- Sale lines preserve raw quantity/unit/expiry and price snapshots. The observed 89 fractional quantities, opaque unit buckets, null expiry values, and arithmetic/payment anomalies block guessed conversion and formula rules.
- Returns preserve the composite original `(sales_id, details_id)` evidence. `details_id` alone is not a link key, and duplicate original-line pairs require an explicit idempotency/reconciliation policy before reversal effects.

## Customer-domain evidence guardrails

- Customer identity is distinct from sale attribution. The exact restore contains 25 Customer rows, 24,616 Sales headers with raw `customer_id=0`, and 40 registered-customer-linked headers. A walk-in sale never requires a fabricated Customer row.
- The authoritative customer source names are `Customer`, `Customer_Class`, `Customer_Area`, and `customer_contracts`; the latter is an exact zero-row structure. Empty contract/insurance evidence does not authorize an insurance or contract-billing workflow.
- Customers owns identity, lifecycle, privacy-safe search, and approved eligibility policy. CashFinancial owns balances, credit effects, payments, refunds, and ledger reconciliation. Customers never keeps a second editable balance.
- `customer_current_money`, `customer_max_money`, `customer_start_money`, `Gedo_customers.total`, and `Gedo_Financial.gf_value` remain raw financial evidence until CashFinancial verifies type, direction, timing, and reconciliation. Names are not semantics.
- Duplicate signals are review candidates only. No name, phone, mobile, address, or code-based automatic merge is allowed; historical source mappings and snapshots survive an approved merge.

## CashFinancial evidence guardrails — 2026-11-18

- `Gedo_Financial=25,866` is the exact current-restore count; the older 25,877 metadata value remains a documented discrepancy, not a migration total.
- `Gedo_Financial.gf_id` is unique, but 254 of 25,855 distinct matched financial IDs are referenced by more than one profiled source family; all three purchase-return references overlap the Sales family. A global financial-ID ownership assumption is forbidden.
- `gf_gedo_type`, `gf_from_type`, `gf_to_type`, and `gf_form_type` are raw undecoded buckets. Numeric endpoint overlap with Customer/Vendor is not a party or debt relationship.
- Positive `gf_value`, `Customer.customer_current_money`, `Vendor.vendor_current_money`, `Gedo_customers.total`, and `Gedo_Vendors.total` remain evidence snapshots until direction, timing, and reconciliation are approved.
- CashFinancial owns approved payment, refund, cash movement, balance effect, reversal, and reconciliation status. Sales/Purchases own commercial documents; Customers/Vendors own identity/eligibility; Reports consumes reconciled facts.
- No opening balance may combine ambiguous historical movements with a snapshot. Choose one approved baseline path per scope and preserve rejected/deferred evidence.

## Reports and Analytics evidence guardrails — 2026-11-18

- Reports is a read/query boundary only. It consumes public domain contracts and never becomes a second source of truth for stock, money, profit, customer balances, supplier payables, or posting state.
- Every metric has one central definition with an owner, grain, date basis, scope, status, units/precision, inclusion/exclusion, freshness, and reconciliation evidence. `UNKNOWN` or `BLOCKED` evidence cannot be rendered as a guessed zero.
- Exact legacy report populations come from `PharmaCoreLegacyAnalysis_20261117` in read-only LocalDB. The reusable report profiler emitted aggregate diagnostics only; stale metadata counts do not become migration totals.
- Sales has no exact historical business date (`bill_date` is missing on all 24,656 headers); Purchases has multiple date candidates. Reports must show the selected date basis and must not blend source insertion time with posted business time.
- Legacy `Product_Amount` is a snapshot candidate, not a historical as-of ledger. Reports cannot derive stock, turnover, COGS, or valuation by combining incomplete legacy sources.
- Raw `Gedo_Financial` references and positive values are evidence only. CashFinancial must classify and reconcile direction and posting before financial metrics are exposed.

## Identity and Employees boundary — 2026-11-18

Employees owns employment identity, job context, profile data, and employment lifecycle. Identity owns accounts, credentials, sessions, roles, permissions, and security audit. The canonical current link is the existing optional unique `employees.user_account_id` foreign key to `user_accounts.id` with `ON DELETE SET NULL`; no reverse current FK or duplicate relationship is permitted. Legacy jobs and `EMP_CONTROL` fields do not grant permissions. Preserve raw lifecycle flags and source actor IDs, never reuse legacy passwords, and never map an unresolved historical actor to an administrator. Role-level DENY is unsupported; direct user DENY wins and missing permission is default-deny. Store scope must be explicit, not an implicit global grant.
