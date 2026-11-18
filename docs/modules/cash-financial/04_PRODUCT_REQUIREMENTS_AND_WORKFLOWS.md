# CashFinancial — Product Requirements and Pharmacy Workflows

## Product direction

The evidence supports a focused financial-operations module, not an automatic enterprise accounting ERP. The first approved scope should make cash and approved customer/supplier effects safe and auditable while keeping ambiguous legacy history visible as unreconciled evidence.

### Proposed initial scope — owner approval required

1. View classified financial history with source/provenance and reconciliation status.
2. Record an approved payment or cash movement with an explicit actor, reason, business date, and idempotency key.
3. Apply a posted effect to a Sales/Purchases document only through an atomic contract.
4. Record an approved Sales refund or Purchase return adjustment through a reversal path.
5. Show customer/supplier balance summaries only when the balance basis and as-of date are explicit.
6. Reconcile source-document totals, payment effects, and cash movement totals with visible exceptions.
7. Keep manual adjustments permissioned, reasoned, immutable after posting, and reversible.

### Deferred until evidence/owner approval

- Full double-entry journal and statutory accounting.
- Tax, VAT, expense, profit, cost-of-goods, or fiscal reporting formulas.
- Cheques, installments, bank reconciliation, external payment gateways, split tender, and multi-branch cash.
- Mandatory cashier shifts if the pharmacy owner does not require drawer accountability.
- Automatic conversion of legacy history into payments, receivables, payables, or opening balances.

## Realistic pharmacy workflows

| Workflow | Primary actor | Proposed lifecycle | Financial safety rule |
|---|---|---|---|
| Sale payment | Cashier | Sale approved → payment intent → confirmed tender → posted effect | One idempotent effect for one approved sale/payment intent |
| Sale refund | Authorized cashier/supervisor | Refund request → source/quantity review → approved reversal → posted effect | Never edit the original posted sale |
| Supplier payment | Authorized finance user | Supplier document selected → amount/method/reason → confirmed → posted | Do not pay an unapproved or ambiguous purchase link |
| Customer collection | Authorized cashier/finance user | Customer/effect basis → amount/method → confirmation → posted | Do not create credit from a walk-in sale or guessed balance |
| Cash movement | Supervisor/finance user | Add/remove/transfer request → reason → approval → posted | Every movement has source, actor, reason, and counter-effect where applicable |
| Reconciliation | Finance owner | Select scope/date → compare sources → classify residual → resolve/defer | A zero residual is meaningful only when the metric grain is documented |
| Session/shift | Cashier/supervisor | Optional open → collect → handover/count → review → close | Expected cash is backend-derived; counted cash is an attested input |

## Acceptance states

Every financial operation must distinguish: `مسودة` (not an effect), `بانتظار التأكيد`, `مؤكد`, `مرحل`, `مرفوض`, `فشل يحتاج مراجعة`, `معكوس`, and `غير متطابق`. These are product proposals and require owner wording/permission approval before implementation.

## Scope alternatives

| Alternative | What it provides | Trade-off |
|---|---|---|
| A — Cash/subledger | Cash movements plus approved customer/supplier effects and reconciliation | Lowest complexity; does not claim full accounting |
| B — Full ledger | Accounts, journal entries, posting rules, period controls, and reports | Higher cost/risk; not justified by current evidence alone |
| C — Incremental (recommended) | Start with A, preserve classified legacy evidence, add ledger only after requirements | Keeps operations practical and protects future extensibility |

Recommendation: choose **C**. It preserves a reliable migration path without pretending the legacy application had a proven double-entry ledger.
