# CashFinancial — Risks, Decisions, and Acceptance

## Independent critical review

| Review lens | Finding |
|---|---|
| Pharmacy operations | A cashier needs fast, explicit payment confirmation and safe refund handling; mandatory shifts are not justified by the empty legacy close table alone |
| Financial domain | Positive `gf_value` and mixed customer/vendor signs do not establish direction or debt |
| SQL migration | Source IDs are unique locally but reused across reference families; zero foreign keys and partial links require staging |
| PostgreSQL | Use one DbContext, decimal policy, constraints, idempotency, immutable effects, and short transactions |
| ASP.NET Core | CashFinancial owns services/contracts; controllers stay thin; backend permissions and ProblemDetails remain authoritative |
| Frontend/product | Show confirmed/pending/historical/unreconciled states; never calculate or guess money in React |
| Security | Manual effects and customer/supplier data require least privilege, actor/reason, minimized logs, and redacted exports |
| QA/reconciliation | Aggregate SQL completion is not accounting reconciliation; every gate needs counts, grain, residual, and provenance |
| Documentation governance | Source evidence, proposal, and owner approval are separated; unsupported `Shift`/`Safe`/`Payments` names are not used |

## New decisions for owner review

| ID | Decision | Recommendation | Status |
|---|---|---|---|
| D-046 | CashFinancial scope | Incremental pharmacy cash/subledger; defer full ledger | OPEN |
| D-047 | `Gedo_Financial` meaning | Stage classified evidence; no automatic posting from names/joins | OPEN |
| D-048 | Financial type codebook | Require owner/source-code evidence before decoding raw buckets | OPEN |
| D-049 | Document reference reuse | Reconcile by source family and composite context; never global `gf_id` ownership | OPEN |
| D-050 | Customer balance authority | CashFinancial only; Customers exposes read/eligibility contract | OPEN |
| D-051 | Supplier balance authority | CashFinancial only after approved purchase/settlement contract | OPEN |
| D-052 | Opening balance | Choose one snapshot or classified roll-forward per scope; never both | OPEN |
| D-053 | Money precision | Approve currency, numeric precision/scale, rounding, and tolerance before schema | OPEN |
| D-054 | Payment taxonomy | Start with explicitly approved tender; defer network/split/partial/credit until justified | OPEN |
| D-055 | Cash sessions | Optional operational feature; do not infer legacy shifts from an empty table | OPEN |
| D-056 | Financial adjustments | Permissioned, reasoned, immutable, reversible; no free balance editing | OPEN |
| D-057 | Legacy return effects | Preserve evidence and classify; no automatic refund/payable reversal from `gf_id` | OPEN |
| D-058 | Reports authority | Only reconciled CashFinancial facts with metric grain/date basis/status | OPEN |

## Acceptance checklist

- [x] Exact aggregate profiler created with database/LocalDB/read-only guards.
- [x] Exact counts and stale metadata discrepancy recorded.
- [x] Type combinations, endpoint overlaps, document coverage, cardinality, chronology, and hypothetical formulas profiled.
- [x] Customer and supplier balance hypotheses tested without approving a formula.
- [x] Account tree, depot, bank, shift/close, cheque, installment, and adjustment structures investigated.
- [x] UX, backend/PostgreSQL, cross-module ownership, and migration gates documented.
- [x] No business application code, PostgreSQL migration, financial posting, import executable, backup, raw record, or secret added.
- [ ] Finance/product owner approves D-046 through D-058 and the remaining referenced Sales/Purchases/Customers decisions.
- [ ] Codebook or executable evidence decodes raw financial types and posting directions.
- [ ] Opening-balance/cutover policy is approved and rehearsed on sanitized data.

## Readiness verdict

**READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED**

The study is sufficiently evidenced for independent review and safe product decisions, but financial implementation must not start until the owner resolves scope, codebook, direction, precision, payment, balance, opening-balance, and reconciliation decisions. The profiler passing proves safe aggregate execution, not accounting correctness.
