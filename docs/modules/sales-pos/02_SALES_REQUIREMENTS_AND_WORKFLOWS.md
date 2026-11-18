# Sales and POS Requirements and Workflows

## Product goal

Provide a fast, dependable شاشة البيع for pharmacy employees while keeping pricing, customer policy, payment, stock, return, and audit decisions authoritative in the backend-owned modules. The cashier should see a clear operational result without seeing internal database complexity.

## Actors

| Actor | Proposed responsibility | Evidence status |
|---|---|---|
| Cashier | Search/scan الأصناف, edit cart, choose approved unit, collect payment, print/reprint | PROPOSED; source cashier references exist. |
| Pharmacist | Validate item/unit/expiry and approve exceptional dispensing/return cases | PROPOSED; legal/product rules are open. |
| Sales supervisor | Approve discounts, cancellation, correction, return/refund exceptions | PROPOSED permission boundary. |
| Customer service | Select/create customer when identity or credit is required | PROPOSED; Customers owns policy. |
| Finance/cashier supervisor | Review tender, refund, drawer, and reconciliation effects | PROPOSED; CashFinancial owns effect. |
| Migration reviewer | Resolve sentinels, incomplete headers, duplicate return pairs, and historical posting state | PROPOSED. |

## Proposed lifecycle

`DraftCart` → `ReadyForReview` → `PaymentPending` → `PostingInProgress` → `Posted` → `PrintAvailable`.

Recovery/terminal states: `PaymentUncertain`, `StockConflict`, `PostingFailed`, `CancelledBeforePosting`, `RefundPending`, `Reversed`, and `HistoricalUnposted`. These are PROPOSED states, not decoded legacy flags.

### Build cart

1. Resolve product through ProductsCatalog by an approved identifier or explicit manual selection.
2. Show product name, approved sellable unit, available stock decision, expiry/batch context where supplied, and captured price.
3. Reject ambiguous identifier matches; never silently choose the first result.
4. Allow line correction before posting, with backend validation on save/post.
5. Save a held/paused cart only if the owner approves that workflow; a draft has no stock/cash effect.

### Review and payment

1. Backend recalculates authoritative line/document totals using approved decimal/rounding rules.
2. Show customer selection as optional for walk-in cash sales, required only for approved credit/contract workflows.
3. Separate payment intent from payment confirmation and financial posting.
4. A duplicate request reuses an idempotency key and cannot create a second sale, stock deduction, payment effect, or print transaction.

### Post sale

1. Sales persists an immutable document/line snapshot and posting attempt.
2. Inventory atomically validates and posts one stock effect per accepted line.
3. CashFinancial posts approved tender/refund/ledger effects under its own contract.
4. The sale becomes `Posted` only when required effects succeed or an explicitly approved recoverable state is recorded.
5. Receipt printing starts only after posting; print failure never rolls back or repeats the sale.

### Cancellation and correction

Before posting, the cart can be cancelled. After posting, no destructive edit is allowed. Corrections use a return, reversal, or approved adjustment referencing the original sale and actor/reason.

## Failure and recovery invariants

- A product/unit/expiry/availability conflict blocks posting with an actionable message.
- A last-stock race is resolved by Inventory's transaction/concurrency decision, not by a prior availability check alone.
- An uncertain payment response is not treated as a successful second attempt; the operator gets a reconciliation/retry path.
- Browser refresh, scanner repeat, print cancellation, and network retry cannot duplicate the business transaction.
- A historical imported sale may remain `HistoricalUnposted` when its source effect cannot be proven.
- A walk-in sale does not create a Customer row unless the operator explicitly starts a customer workflow.

## Candidate operational capabilities

| Capability | Legacy evidence | Future status |
|---|---|---|
| Sale header/lines | Exact tables and complete actual joins | VERIFIED structure; posting meaning UNKNOWN |
| Walk-in sales | `customer_id=0` in 24,616 headers and all returns | VERIFIED sentinel evidence; future representation PROPOSED |
| Barcode lookup | Multiple product code/barcode candidates | Product contract required; no identifier authority proven |
| Cash/card/split tender | Money-like fields exist; network is all zero | Payment methods PROPOSED, not decoded |
| Shift/close | `Cash_disk_close` has zero rows; no invented Shift table | Defer until CashFinancial/operations approval |
| Receipt/reprint | System Settings print architecture exists | Sales owns content/snapshot; printing after posting |
| Returns | 1,183 headers/1,388 lines; verified composite original-line pairs | Return/refund workflow PROPOSED; duplicate pairs require review |
