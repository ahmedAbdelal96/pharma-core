# Sales Posting, Pricing, Payment, and Inventory Contract

Status: `PROPOSED CROSS-MODULE CONTRACT — OWNER AND DEPENDENCY APPROVAL REQUIRED`

This document defines the smallest safe contract for a future Sales/POS implementation. It is not an implementation plan disguised as an API and it does not create entities, endpoints, or migrations in this task.

## 1. Ownership and authority

| Concern | Owner | Sales responsibility |
|---|---|---|
| Product identity and identifier resolution | ProductsCatalog | Request a typed `NO_MATCH`/`SINGLE_MATCH`/`AMBIGUOUS_MATCHES` result |
| Approved unit/packaging | ProductsCatalog | Capture the selected definition/version snapshot |
| Current stock, batch, expiry, negative-stock decision | Inventory | Submit a typed posting intent; never deduct locally |
| Customer identity, walk-in, credit/contract eligibility | Customers | Capture the approved customer/walk-in reference and snapshot |
| Tender, refund, drawer, payable/receivable, ledger | CashFinancial | Create payment/refund intent and persist returned effect reference |
| Receipt template/configuration | SystemSettings | Read `IReceiptTemplateReader` and snapshot the template after posting |
| Actor and permission | Identity/Employees | Use authenticated actor and server-side permissions |
| Reporting facts | Reports | Consume posted facts and explicit date/reconciliation state |

Sales owns the commercial document lifecycle, immutable line snapshots, payment intent, return authorization, receipt content snapshot, and recovery orchestration. It must not write another module's tables or call another controller over HTTP.

## 2. Recommended first operational scope

The safe minimum is deliberately narrow and requires owner approval:

1. One modern store context at a time.
2. Walk-in cash sale only, with no credit/customer balance effect until Customers/CashFinancial approve it.
3. Products resolved through approved identifier/search contracts; ambiguous identifiers require deliberate choice.
4. One approved sellable unit per line, exact decimal quantity text, and a verified Inventory stock identity.
5. No automatic FEFO, negative stock, unknown-batch sale, or implicit unit conversion.
6. A typed Inventory stock effect and a typed CashFinancial cash effect must be confirmed before the document is `Completed`.
7. Receipt preview/print only after the business effects are committed; failed print is reprintable and never repeats the sale.
8. Card, split tender, credit, delivery, insurance, controlled-medicine rules, shifts, and drawer close remain separate approved increments.

This is a recommendation, not an owner-approved feature. A product owner and finance/operations owner must explicitly select the initial scope.

## 3. State machines

### Sale document

```text
DraftCart
  ├─ cancel → CancelledBeforePosting
  └─ validate → ReadyForReview
                       └─ submit → PaymentPending
                                      └─ confirmed → PostingInProgress
                                                      ├─ success → Posted
                                                      │              └─ print → PrintAvailable | PrintFailed
                                                      ├─ stock conflict → StockConflict
                                                      ├─ payment uncertain → PaymentUncertain
                                                      └─ other failure → PostingFailed
```

`Completed` should be reserved for the product definition chosen by the owner. In the recommended model, `Posted` means the immutable sales document and required Inventory/CashFinancial effects are confirmed; `PrintAvailable` means a receipt snapshot is available, not that a physical printer delivered it.

### Payment effect

```text
PaymentIntentCreated → PaymentConfirmationPending
  ├─ confirmed → FinancialEffectPending → Confirmed
  ├─ rejected → Rejected
  └─ timeout/unknown → PaymentUncertain → Reconcile/Retry with same key
```

A browser response, a spinner finishing, or a printed paper cannot turn `PaymentUncertain` into `Confirmed`.

### Return

```text
DraftReturn → ApprovedReturn
  ├─ Inventory returnable/re-entry decision
  ├─ CashFinancial refund decision
  └─ Completed | RefundPending | StockReversalPending | Rejected | UnlinkedHistoricalReturn
```

Historical returns whose source effect cannot be proven stay historical evidence. They do not create live stock or refund effects.

## 4. Product and packaging contract

Sales consumes public ProductsCatalog contracts only:

```text
ResolveIdentifier(input, scope)
  → NO_MATCH
  → SINGLE_MATCH(product, approved sellable-unit options, identifier evidence)
  → AMBIGUOUS_MATCHES(candidates, reasons)

GetApprovedPackagingSnapshot(productId)
  → definitionId, versionNumber, approved levels, factors, unit IDs, snapshot rule
```

The existing ProductsCatalog contract defines `units_per_reference_unit` as the number of units at a level inside one level-1 reference unit. The mathematical conversion is `quantity × toFactor ÷ fromFactor`. For example: `1 علبة = 3 شرايط`, `1 علبة = 30 قرص`, `1 شريط = 10 أقراص`, and reverse fractions remain exact. A mathematical conversion does not prove stock availability or authorize posting.

Sales stores, per line:

- product target identity and legacy source tuple when applicable;
- selected unit ID and Arabic display label;
- packaging definition ID and version number;
- factor/level snapshot used for the request;
- requested quantity as decimal text and the server's exact representation;
- conversion outcome (`EXACT`, `EXACT_RATIONAL`, or blocked/invalid);
- selected Inventory stock identity, batch/expiry evidence, and store;
- source raw unit/quantity fields for a historical import, never as an unverified live rule.

No caller sends a client-authoritative packaging JSON to Inventory. Inventory revalidates the approved reader result and records the same snapshot in its movement.

## 5. Pricing and decimal contract

### Current versus captured price

- ProductsCatalog may provide an approved current price reference.
- Sales captures the selected price into the immutable line snapshot at the point of review/posting.
- A later catalog price change never rewrites a posted sale.
- A historical source `sell_price`, `unit2_sell_price`, or `unit3_sell_price` is preserved as evidence and is not recomputed from the current product definition.

### Price resolution

The recommended resolver returns an explicit result rather than a number:

```text
PriceResolution =
  ApprovedPrice(decimalText, currency, priceBasis, effectiveReference)
  | OverrideRequired(reason, permission)
  | PriceUnavailable(reason)
  | PriceConflict(reviewRequired)
```

`priceBasis` must state whether the amount is per selected sellable unit, per level-1 reference unit, or another owner-approved basis. The backend performs any conversion using the approved packaging contract; React only displays the returned text.

### Discounts and rounding

The legacy evidence does not prove discount precedence, tax, rounding, or the meaning of `total_bill`/`money_change`. The target must not invent them. Before implementation, the owner must approve:

1. whether discount is percentage, fixed amount, or both;
2. whether line discount precedes document discount;
3. whether tax exists and its authority;
4. the currency scale and rounding mode at line/document/payment boundaries;
5. whether a supervisor may override price/discount and the maximum policy;
6. how a fractional amount is represented in the chosen sellable unit.

All authoritative request quantities and money values cross React/API as decimal strings. PostgreSQL uses explicit `numeric` precision/scale after approval; C# uses `decimal` or the existing exact-rational representation. JavaScript floating-point arithmetic and silent rounding are forbidden.

## 6. Typed Sales-to-Inventory boundary

The future public in-process contract should be narrow and typed, analogous to the existing Purchases-to-Inventory boundary:

```text
PostSaleLineIntent(
  saleDocumentId,
  saleLineId,
  stockIdentityId,
  catalogProductId,
  storeLocationId,
  unitDefinitionId,
  quantityText,
  packagingDefinitionId,
  packagingVersionNumber,
  conversionOutcome,
  batch/expiry evidence,
  originalSourceLineId?,
  postingVersion,
  idempotencyKey,
  actor,
  reason
)
→ AcceptedMovement | AlreadyAppliedSamePayload | Conflict | Blocked | PendingRecovery
```

Required Inventory invariants:

- validate stock identity/product/store/unit/batch/expiry inside the authoritative PostgreSQL transaction;
- lock the balance/identity deterministically before checking available quantity;
- reject negative stock unless an explicit owner policy later says otherwise;
- reject `NOT_ESTABLISHED` balances and unknown/expired batches according to the approved policy;
- keep exact numerator/denominator or exact decimal text, plus an operational decimal only when its scale is approved;
- create exactly one immutable movement for one accepted sale line;
- make `(saleLineId, effectType, postingVersion)` and the idempotency key conflict-aware;
- never accept a generic manual-adjustment permission from a cashier as a substitute for the typed Sales boundary.

The final returned movement identity and exact result are persisted on the Sales posting attempt. Sales does not mutate `stock_balances` or `stock_movements` directly.

## 7. Payment and CashFinancial dependency

The source's `bill_cash`, `network_money`, `money_change`, `gf_id`, and `cashier_disk_id` are evidence only. CashFinancial must provide a public intent/effect contract before Sales can claim a completed payment.

| Option | Minimum contract | Recommendation for first scope | Why |
|---|---|---|---|
| Cash-first | amount due, tendered amount, currency, change rule, cashier/store context, idempotency, confirmed effect | Recommended candidate | Smallest dependency, but change formula and drawer authority still need approval |
| Card/network | provider/reference, authorization outcome, amount, reversal/timeout contract, idempotency | Defer | `network_money` is zero in the legacy snapshot and no provider contract exists |
| Split tender | ordered tender intents, partial effect state, rollback/reversal semantics | Defer | More partial-failure states and no legacy proof |
| Credit/customer account | customer eligibility, limit/balance, approval, ledger effect, privacy scope | Defer | Customers and CashFinancial are not operationally implemented |

Payment intent is never a payment confirmation. A failed or uncertain CashFinancial effect leaves the Sales document recoverable and prevents a second attempt with a new idempotency key.

## 8. Sales returns and Inventory re-entry

For a modern return, Sales must provide:

- original posted sale document and line identity;
- original Inventory movement identity and original source line;
- selected return quantity/unit and exact representation;
- cumulative approved returns, calculated inside the authoritative transaction;
- original unit, packaging version, price, discount, store, and batch/expiry snapshots;
- reason and authorized actor;
- requested disposition: `Available`, `Quarantine`, `Damaged`, `Expired`, or another owner-approved value;
- one idempotency key per return effect.

The original legacy link is `(sales_id, details_id)`, never `details_id` alone. The 12 duplicate original-pair groups are a migration review gate and must not be replayed as 12 unexamined reversals. Damaged, expired, or unverified goods cannot silently re-enter sellable stock.

Return posting must lock the original movement/line and cumulative return attribution inside one PostgreSQL transaction. A second return that would exceed the original exact quantity receives a conflict/block result, not a negative balance.

## 9. Receipt and printing contract

1. Sales persists the immutable posted line/header snapshot.
2. Sales reads `IReceiptTemplateReader` through the in-process contract and stores the returned template snapshot/version with the posted document.
3. The UI renders a preview from that stored snapshot.
4. Browser printing is requested only after posting; it may use the existing isolated print-document utility.
5. Print failure/cancellation records a print attempt or visible retry state but never rolls back or repeats the sale.
6. Reprint queries the existing posted document and stored snapshot; it never calls the sale-post command.

SystemSettings owns the browser-safe template and device guidance. It does not claim printer discovery, silent Windows thermal delivery, ZPL/EPL support, or physical print success.

## 10. Authorization and audit

Proposed permissions require owner/security approval and must be separate from generic Inventory adjustment permissions:

| Permission candidate | Operation |
|---|---|
| `sales.view` | Invoice/history reads |
| `sales.create` | Build/submit a sale |
| `sales.discount.override` | Authorized price/discount override |
| `sales.customer.credit` | Use approved credit/customer account |
| `sales.cancel` | Cancel before posting |
| `sales.return.create` | Create a return |
| `sales.return.approve` | Approve return/refund/re-entry exception |
| `sales.reprint` | Reprint a posted receipt |
| `sales.stock.exception` | Explicit approved stock/batch exception, if ever enabled |
| `sales.legacy.review` | Review historical/unclassified evidence |

Every mutation is audited through `IAuditService` with actor, operation, reason, correlation ID, source/document/line IDs, permission outcome, and effect reference. Audit evidence is allowlisted; it does not contain passwords, tokens, raw customer contact data, or unbounded legacy payloads.

## 11. Recovery invariants

- Same idempotency key + same payload returns the same effect state.
- Same idempotency key + changed payload returns a conflict.
- New idempotency key after a timeout first queries the existing posting state; it does not blindly retry a second effect.
- Stock success/payment unknown is not displayed as a completed sale; payment success/stock failure is not displayed as a completed sale.
- A posted sale is immutable. Corrections use a return/reversal with original attribution.
- Print retry never calls Inventory or CashFinancial again.
- Cancellation is allowed only before any accepted business effect; after posting it becomes a return/reversal workflow.
