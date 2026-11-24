# Sales/POS Owner Decision and Scope Approval Pack

Status: `READY FOR OWNER DECISION — NO SALES IMPLEMENTATION APPROVED`

This pack turns the verified evidence into explicit decisions. The recommendations are technically conservative defaults, not approvals. An owner must record an outcome for each row before implementation begins.

## 1. Proposed phase-1 scope

### Recommended to approve

- Arabic RTL desktop-first `شاشة البيع` for one active modern store context.
- Walk-in cash sales only; customer selection is optional unless an approved customer workflow requires it.
- Approved ProductsCatalog identifier resolution with deliberate ambiguity selection.
- Approved sellable units and packaging snapshots only.
- Exact decimal quantity/money text across the React/API boundary.
- Inventory stock effect through a narrow typed Sales contract, with current balance, verified batch/expiry policy, concurrency, and idempotency enforced in PostgreSQL.
- CashFinancial cash effect only after its minimum intent/confirmation contract and change rule are approved.
- Posted receipt snapshot, browser preview/print request, and safe reprint.
- Immutable posted documents; correction through returns/reversals.

### Recommended to defer

- Card/network and split-tender payment.
- Customer credit, insurance, contract pricing, and delivery.
- Automatic FEFO, negative stock, unknown-batch dispensing, and implicit batch allocation.
- Shift/drawer close, cash-depot balances, and cashier-session accounting.
- Controlled-medicine legal workflow until separately specified.
- Historical sale/return effect replay and production cutover.

## 2. Decisions D-026 through D-035

| ID | Owner decision required | Evidence | Recommended default | Approval required |
|---|---|---|---|---|
| D-026 | What do `class`, `sale_class`, and `back` mean operationally? | `class` is 0/1, `sale_class` is all 0, `back` is 1,144/23,512; no codebook | Preserve raw values; modern lifecycle is explicit and never inferred from them | Product + pharmacy operations |
| D-027 | How is a walk-in customer represented? | `customer_id=0` in 24,616 sale headers and all 1,183 return headers; only 40 sales match Customer | Explicit `WalkIn` attribution; no fabricated Customer row or credit account | Customers + Product |
| D-028 | Which identifier is an approved retail barcode, and how are duplicates handled? | Multiple code fields, missing/duplicate candidates, no proven barcode authority | Normalize for lookup but preserve raw; unique approved match enters cart; ambiguity opens selection | Products + pharmacy owner |
| D-029 | What are the sellable unit, factor, fractional, and rounding rules? | 39,685/39,747 lines match current product factor evidence; 62 exceptions; 89 fractional sale amounts; historical factors changed | Product-specific approved packaging; exact rational/blocked state; no silent rounding | Pharmacy + Products + Inventory |
| D-030 | What are price, discount, total, tax, change, and rounding formulas? | Money-like fields have negative/zero values; `money_change` max is `6,224,000,396,145`; 1,144 headers fail simple total comparison | Start with one approved price basis and explicit decimal policy; preserve snapshots; do not infer tax/change | Product + Finance |
| D-031 | Which payment types are operational? | `network_money` is zero; financial type buckets lack codebook; no verified payment tables | Cash-first only after CashFinancial contract; defer card/split/credit | Finance + Product |
| D-032 | What stock, batch, expiry, negative-stock, and concurrency policy applies? | 2,479 sale expiries are null; `counter_id` is not proven batch; Product_Amount is a snapshot | Require Inventory-authoritative identity/balance; block unknown/expired/negative unless explicit exception | Inventory + pharmacy owner |
| D-033 | How are returns, refunds, re-entry, and duplicate pairs handled? | 1,388 return lines, 1,376 pairs, 12 duplicate excess groups; `details_id` alone is ambiguous | Composite attribution, cumulative exact cap, idempotent return, explicit disposition | Sales + Inventory + Finance |
| D-034 | Are shifts, drawers, and close in phase 1? | `Cash_disk_close=0`; no verified Shift/Safe/Payments/CashierSessions tables | Defer until CashFinancial/Operations defines a real contract | Finance + Operations |
| D-035 | What is receipt/reprint/print-failure behavior? | SystemSettings owns browser-safe template; legacy receipt lifecycle is not proven | Post first, snapshot template, print/reprint after post; print failure never duplicates or reverses | Product + SystemSettings |

## 3. Decision record template

For each decision, record:

```text
Decision ID:
Outcome: APPROVED / APPROVED WITH LIMITS / DEFERRED / REJECTED
Chosen rule:
Allowed phase:
Blocked cases:
Required permission(s):
Required audit evidence:
Owner name/role:
Decision date:
Reconciliation or acceptance evidence:
```

An empty field is not an approval. A technical recommendation does not close an owner decision.

## 4. Contract approvals by dependency

### ProductsCatalog

Approve the public resolver and packaging snapshot contract:

- exact identifier match outcomes;
- approved sellable-unit list;
- packaging definition/version identity;
- factor and exact-rational behavior;
- price reference versus captured sale price;
- duplicate/ambiguous identifier policy.

### Inventory

Approve the typed Sales-to-Inventory request and result:

- stock identity and store scope;
- exact quantity and packaging snapshot;
- batch/expiry identity and exception path;
- lock order and last-stock conflict;
- negative-stock prohibition or explicit exception;
- idempotency and movement attribution.

### Customers

Approve walk-in, registered customer, privacy, and eligibility behavior. No legacy `customer_id=0` is converted into a target customer automatically.

### CashFinancial

Approve the first tender, change, drawer, uncertain-payment, refund, and idempotency contracts. Sales cannot turn a money-like source column into a financial effect.

### SystemSettings

Approve receipt template snapshot versioning, preview, print-dialog request, reprint, and failure language. Physical printer delivery remains a separate hardware acceptance.

### Identity/Employees

Approve sales/create, discount, return, reprint, cancellation, and exception permissions. Direct DENY must remain authoritative over role grants.

## 5. Go/no-go checklist

### No-go conditions

- Any use of the current legacy database by runtime code.
- Any automatic choice of an ambiguous barcode/product.
- Any stock post without Inventory authority, approved unit, and exact quantity.
- Any conversion of an unknown batch/expiry or `counter_id` into an operational batch by default.
- Any payment success shown without CashFinancial confirmation.
- Any print retry that calls sale/stock/payment posting again.
- Any return joined only by `details_id`.
- Any silent float-to-decimal conversion, browser money calculation, or rounding.
- Any direct reuse of legacy credentials, employee flags, customer balances, or financial type codes.

### Ready conditions

- All D-026–D-035 outcomes recorded.
- Phase-1 scope signed by Product, Pharmacy Operations, Finance, Inventory, and Security.
- Public contracts and exact decimal/idempotency semantics reviewed.
- PostgreSQL integration plan and real Chromium acceptance plan approved.
- LegacyImport remains a separate staged/reconciliation workflow.

## 6. Recommended delivery order after approval

1. Products identifier/packaging reader hardening.
2. CashFinancial cash-first contract.
3. Sales draft/document/posting-attempt model.
4. Typed Inventory Sales effect with concurrency/idempotency tests.
5. Sales returns with exact cumulative cap and disposition.
6. React `modules/sales` cashier workspace and browser acceptance.
7. Receipt snapshot/reprint hardening.
8. Separate historical staging/reconciliation rehearsal.

No item in this list is implemented by the current discovery task.
