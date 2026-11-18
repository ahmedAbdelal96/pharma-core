# Customers, Payments, and Cashier Integration

## Walk-in and customer identity

Customers owns identity, privacy, customer class, contract, credit eligibility, and balance policy. Sales owns only the customer reference captured on the sale snapshot.

The restored profile shows `customer_id=0` for 24,616 of 24,656 exact sales headers and for all 1,183 return headers. Only 40 sale headers match the 25-row Customer master. This is strong sentinel evidence, not proof that every cash sale is corrupted and not permission to create 24,616 customer records.

Proposed walk-in behavior: a sale can use an explicit `WalkIn` attribution that is not a Customer row. Selecting/creating a customer is required only for an approved credit, contract, insurance, delivery, or customer-history workflow. The original raw customer ID remains in historical migration evidence.

The Customer profile adds that `Customer_Class=2`, `Customer_Area=1`, and `customer_contracts=0`; all 25 Customer class/area references match, all Customer contract IDs are zero-like, and all insurance-like codes are blank. Customer money/rate/discount fields are preserved evidence only. No contract, insurance, credit, or discount capability is activated from these columns.

## Payment boundary

The source has `bill_cash`, `network_money`, `money_change`, `major_customer_part`, `gf_id`, and cashier/drawer-like fields. Aggregate evidence shows `network_money` and `major_customer_part` are zero for all exact headers, while `money_change` contains an extreme value and `bill_cash` includes 3 negative rows. These fields are not safe payment-method semantics.

Sales owns payment intent and the retail document. CashFinancial owns approved tender, refund, drawer, payable/receivable, and ledger effects. A payment-like field is preserved as a historical snapshot, not automatically posted.

## Proposed payment lifecycle

`PaymentIntentCreated` → `PaymentConfirmationPending` → `PaymentConfirmed` → `FinancialEffectPending` → `Completed`.

Recovery states include `PaymentUncertain`, `Rejected`, `RefundPending`, and `HistoricalUnclassified`. Cash, network/card, split tender, credit, refund, and change are PROPOSED capabilities; no source field alone approves them.

Rules:

- The same idempotency key cannot create two payment effects.
- A sale is not fully completed when required payment or stock effects are missing, except for an approved recoverable state.
- Change is backend-calculated after approved tender semantics; the browser never owns authoritative money arithmetic.
- Refunds reference the original sale/return decision and cannot be repeated by a print or retry action.
- No external payment provider is introduced without a separate requirement.

## Cashier and identity

All exact sale headers have cashier and insert actor candidate matches to Employee. This proves source attribution coverage, not that the employee was authenticated, authorized to discount, or authorized to post. Identity owns permission decisions; Employees owns employee lifecycle. Historical actor IDs remain immutable even if an employee is later deactivated.

The source has zero `Cash_disk_close` rows and no verified `Shift`, `Safe`, `Payments`, or `CashierSessions` table in the inventory. Shift/desk closing is therefore a future CashFinancial/operations decision, not a legacy fact.

The CashFinancial profile adds that `network_money` is zero across all 24,656 exact Sales headers; `bill_cash` is positive in 24,062, negative in 3, and zero in 591; and `money_change` is positive in 24,616 with an extreme maximum of 6,224,000,396,145.00. No tested change formula reconciles universally. These values remain historical snapshots and must not become tender or change semantics without owner approval.

The same profile found 24,616 matched Sales financial references, 1,183 matched Sales-return references, and 3 purchase-return references sharing the Sales financial-reference family. Sales must send a typed, idempotent payment/refund intent to CashFinancial; a matching `gf_id` is not a permission to post.

## Contracts

- Customers → Sales: resolve customer identity, walk-in policy, credit/contract eligibility, and privacy-safe display data.
- Identity/Employees → Sales: authenticated actor, authorization decision, and stable actor reference.
- Sales → CashFinancial: approved payment/refund intent with source document, amount snapshot, tender evidence, and idempotency key.
- CashFinancial → Sales: confirmed/rejected/pending effect reference; Sales never writes the ledger.
