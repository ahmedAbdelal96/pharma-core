# CashFinancial — Payments, Refunds, Cash Sessions, and Posting Consistency

## Historical payment evidence

`Sales_header` has 24,656 exact rows. `network_money` is zero for all rows. `bill_cash` is positive in 24,062, negative in 3, and zero in 591 rows; its range is -1.15 to 2,949.35. `money_change` is positive in 24,616 and zero in 40, with a maximum aggregate outlier of 6,224,000,396,145.00. Candidate arithmetic does not support a safe universal change formula: no row matches the tested `bill_cash - total_bill` or `bill_cash - total_bill_net` formula within 0.01.

These fields are payment-shaped, not verified tender facts. No historical network/card payment should be reconstructed from `network_money=0`, and no change should be recalculated from the legacy fields.

## Proposed payment concepts

Keep three concepts separate:

1. **Payment intent:** what an approved Sales/Purchases workflow asks CashFinancial to confirm.
2. **Confirmed tender:** what the actor or approved integration confirms, including method and amount.
3. **Posted financial effect:** the immutable effect accepted by CashFinancial and linked to the source document.

Initial tender types should be owner-approved and may be limited to `نقدي` plus a future extension point. Card/network, split tender, customer credit, partial payment, failed confirmation, and uncertain external confirmation remain explicit decisions rather than defaults.

## Posting consistency

For a source document, the single PostgreSQL transaction should validate authorization, source-document status, amount/precision, idempotency key, and effect uniqueness before writing the approved effect. The document and effect must either commit together or remain in an explicit recoverable pending state. Internal module calls remain in-process public contracts; no HTTP calls, queues, broker, distributed transaction, or microservice is required.

Posted effects are immutable. Correction uses an approved reversal/return/adjustment with a reason and actor. A retry of the same payment intent must return the existing effect, not insert a duplicate.

## Refund and return boundaries

- Sales owns the commercial sale/return document and line/price snapshots.
- Inventory owns approved stock reversal when the source line, unit, batch, and quantity are verified.
- CashFinancial owns the approved refund/financial reversal and its reconciliation status.
- Purchases owns the supplier-return document; CashFinancial applies a supplier effect only after the purchase/return contract is approved.
- A matching `gf_id` is supporting evidence only; it does not authorize a refund or payable reversal.

## Optional cashier session

The legacy restore has zero `Cash_disk_close` rows and no established exact `Shift` or `Safe` table. A modern session is therefore proposed only if drawer accountability is an approved operational need:

`فتح الوردية` → opening float → sale/refund/cash movements → handover/count → expected-versus-counted review → supervisor decision → `تقفيل الدرج`.

The session must not be mandatory for every sale until the owner confirms workstation/drawer practice. Counted cash is an attested observation; expected cash is a backend sum of approved cash effects, never frontend arithmetic.
