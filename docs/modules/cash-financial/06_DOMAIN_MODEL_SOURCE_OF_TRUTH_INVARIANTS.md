# CashFinancial — Domain Model, Source of Truth, and Invariants

This is a target design contract for review, not an entity or migration specification. It deliberately avoids committing to a full accounting ledger before financial semantics are approved.

## Target concepts

| Concept | Owner | Meaning |
|---|---|---|
| Financial source evidence | LegacyImport | Immutable raw source identity, raw values, type codes, dates, and classification status |
| Commercial financial snapshot | Sales/Purchases | Amounts and terms recorded on the source document at its business boundary |
| Payment intent | CashFinancial | Requested, not-yet-posted financial operation tied to one approved source action |
| Confirmed tender | CashFinancial | Actor/integration confirmation of method and amount |
| Posted financial effect | CashFinancial | Immutable approved cash/receivable/payable/subledger effect |
| Reversal/adjustment | CashFinancial | New effect correcting a posted effect with reason and authority |
| Customer/supplier balance view | CashFinancial | Derived/reconciled view with basis, as-of date, and status |
| Cash session | CashFinancial | Optional operational accountability boundary for a cashier/drawer |
| Reconciliation result | CashFinancial/Reports | Metric-grain comparison with source counts, totals, residual, and exceptions |

## Source-of-truth rules

- Sales/Purchases own document identity, lifecycle, line quantities, price snapshots, and commercial totals.
- CashFinancial owns posted payment, refund, cash movement, customer balance effect, supplier balance effect, reversal, and reconciliation status.
- Customers and Vendors own identity and eligibility/read contracts; their legacy current-money columns are source snapshots, not target balances.
- Inventory owns stock effects and valuation inputs; CashFinancial must not duplicate stock truth.
- Identity/Employees owns actor identity and permissions; CashFinancial records the authorized actor and reason, not a copied user profile.
- Reports reads approved/reconciled facts and must show date basis, grain, freshness, and unresolved status.

## Mandatory invariants for future implementation

1. Every posted effect has one immutable source identity or an explicitly approved manual-adjustment identity.
2. Every effect has an idempotency key unique within its effect boundary; retries cannot duplicate money.
3. Posted effects are append-only. Corrections are reversals or adjustments, never destructive edits.
4. A source document cannot be marked financially complete until the required effect is confirmed or an explicit pending/exception state is recorded.
5. Source document and effect writes use one short PostgreSQL transaction when they share a lifecycle boundary.
6. Every manual adjustment requires an authorized actor, reason, business date, amount, and review/approval policy.
7. Backend `numeric`/decimal rules own money; frontend never calculates authoritative totals.
8. Precision, rounding mode, currency, business date, posting instant, and timezone are explicit contract fields—not hidden defaults.
9. No negative balance, credit limit, partial payment, or overpayment rule is enabled without owner approval and an invariant test.
10. Every reconciliation result records metric grain, source scope, date basis, residual tolerance, and unresolved row/reference counts.
11. An ambiguous legacy reference remains staged/unreconciled; it cannot create a live financial effect.
12. Authorization and object-level ownership are enforced in the backend; audit data must not contain secrets or unnecessary personal information.

## Accounting scope decision

The recommended design is an incremental cash/subledger boundary. Full double-entry accounting is a future option only if the owner approves account classifications, posting rules, periods, journal invariants, tax/reporting needs, and reconciliation evidence. A clean `Account_Tree` hierarchy alone is not sufficient.
