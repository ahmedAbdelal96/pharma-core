# PharmaCore Cross-Module Contract Matrix

**Status:** `ARCHITECTURE BASELINE — READY FOR OWNER REVIEW`
**Purpose:** One responsibility and effect-boundary matrix for implementation planning

## Source-of-truth and write ownership

| Concept | Single write owner | Public reads | Legacy evidence and migration rule |
|---|---|---|---|
| Installation | Platform | All modules | Preserve installation identity; no legacy database connection at runtime |
| Pharmacy/store configuration | SystemSettings | Platform, printing, reports, future modules | `co_inf` raw/null/blank values preserved; opaque flags remain unresolved |
| Product identity, codes, barcodes | ProductsCatalog | Inventory, Purchases, Sales, Reports | Preserve product IDs and identifier history; ambiguous matches reject |
| Units and conversions | ProductsCatalog, validated by consuming domain | Inventory, Purchases, Sales | No box/strip/tablet conversion without approved evidence |
| Stock positions | Inventory | Purchases, Sales, Reports | `Product_Amount` is snapshot evidence until one baseline is approved |
| Stock movements and adjustments | Inventory | Reports, audit | Purchases/Sales request effects; no direct cross-module table writes |
| Batch and expiry | Inventory | Purchases, Sales, Reports | Preserve date precision/nulls; `counter_id` is opaque until proven batch identity |
| Purchase documents/returns | Purchases | Inventory, CashFinancial, Reports | Preserve composite keys and historical facts; no automatic payable/stock effect from raw totals |
| Supplier identity | Purchases | CashFinancial, Reports | Keep Vendor, Companys, and Gedo_Vendors distinct until approved mapping |
| Sale documents/returns | Sales | Inventory, CashFinancial, Reports | Preserve source IDs, line composites, walk-in outcome, and return ambiguity |
| Customer identity/eligibility | Customers | Sales, CashFinancial, Reports | Customer `0` is an explicit walk-in/sentinel outcome, not a person |
| Payment/tender/refund | CashFinancial | Sales, Purchases, Reports | Only classified/confirmed effects post; raw `gf_id` is evidence |
| Customer/supplier balances | CashFinancial | Customers/Purchases read contracts, Reports | No second editable balance; codebook/date/direction required |
| Employee profile/job/lifecycle | Employees | Identity, transaction audit, Reports | Preserve `emp_id`, Jobs, raw lifecycle flags, and unresolved fields |
| Authentication/credentials/sessions | Identity | All protected modules through current-user contract | Never import legacy hashes; account enrollment/reset is controlled |
| Roles/permissions/scope | Identity | All protected modules | 80-code catalog; direct deny precedence; store scope explicit |
| Security audit | Identity/Common security boundary | Authorized Identity/Reports views | Append-only actor/reason/run evidence; no secrets/raw records |
| Legacy source lineage/observations | LegacyImport | Migration review, domain reconciliation, Reports status | Stable source identity is separate from snapshot, mapping, target, and attempt IDs |
| Migration staging/rejects/reconciliation | LegacyImport | Authorized operators, domain owners, Reports | Restricted evidence; no domain effect until receiving owner accepts |
| Migration approvals/cutover artifact | LegacyImport + Identity security policy | Authorized migration console | Run-bound, expiring, single-use approval; no permanent OWNER bypass |
| Metrics and exports | Reports | Authorized users | Reports reads public contracts; blocked metrics are visible as blocked, never zeroed |

## Effect boundaries

| Effect | Owner transaction boundary | Required caller contract | Failure/recovery |
|---|---|---|---|
| Receive purchase stock | Purchases commercial transaction plus Inventory effect contract | Approved product/unit/expiry and idempotency key | Purchase remains unposted if Inventory effect fails; retry same effect key |
| Complete sale | Sales sale transaction plus Inventory and CashFinancial contracts | Authorized actor, stock reservation/concurrency, confirmed tender policy | No posted sale on conflict/payment failure; receipt retry is read-only |
| Sales return | Sales return transaction, then approved Inventory/CashFinancial effects | Original source/document-line identity and returnable quantity | Ambiguous historical pair is staged, not reversed automatically |
| Stock count adjustment | Inventory transaction | Count session, reason, actor, permission, concurrency token | Conflict requires reload; correction is an immutable adjustment |
| Customer credit settlement | CashFinancial transaction | Customer eligibility and approved payment/tender | No balance edit; failed settlement has no financial effect |
| Employee suspension | Employees lifecycle coordination with Identity | Authorized actor, reason, linked account decision | Identity revokes sessions; employment and historical attribution remain |
| Historical import promotion | Receiving domain transaction per batch | Accepted mapping, source record identity, domain invariants | Reject/quarantine; never default or cross-domain direct insert |
| Production activation | LegacyImport activation lock + application boundary | Valid cutover artifact, final reconciliation, target health | Pre-write rollback or post-write forward recovery; never reset blindly |

## Contract rules

1. Public cross-module contracts carry stable IDs, source/reconciliation status, scope, and explicit failure outcomes where applicable.
2. A module may consume another module's public contract but cannot write its tables or call its private services/controllers.
3. Every multi-table effect has one owner transaction and a deterministic retry/idempotency strategy.
4. Historical facts are not reinterpreted as current operational actions without an owner-approved effect contract.
5. `UNKNOWN`, `BLOCKED`, `REJECTED`, and `DEFERRED` are first-class states in migration and reporting contracts.
6. PostgreSQL is the application source of truth after promotion; SQL Server remains isolated source evidence and is never a runtime dependency.

## Workflow contract index

| Journey | Start | Owner | Critical dependencies | Final report effect |
|---|---|---|---|---|
| Product → sale | Product/barcode lookup | Sales with Products/Inventory/CashFinancial | Approved unit, stock, price, tender, actor | Posted sale/return status and reconciliation |
| Purchase receiving | Supplier invoice | Purchases | Product/unit/expiry, Inventory receipt, approved finance | Purchase and stock facts; payable only if approved |
| Sales return | Original sale | Sales | Composite original line, refund eligibility, stock re-entry policy | Separate return metric and financial status |
| Inventory reconciliation | Physical count | Inventory | Scope, count session, reason, concurrency | Balance/adjustment audit and exception status |
| Customer credit | Customer-linked sale | CashFinancial | Eligibility, credit policy, settlement | Classified balance/payment history |
| Employee/security | Employee/account lifecycle | Employees + Identity | Account link, role/scope, session revocation | Actor attribution and security audit |
| Migration/cutover | Isolated backup | LegacyImport | Mapping, domain validation, rehearsal, approval artifact | Source/target reconciliation and cutover status |
