# Backend, PostgreSQL, and Cross-Module Contracts

## Candidate target concepts

These are design candidates, not approved tables:

- `SaleDocument` for lifecycle and immutable header snapshot.
- `SaleLineSnapshot` for product, unit, quantity, expiry/batch, captured price, discount, and source evidence.
- `SaleCart`/held cart only if the owner approves interruption behavior.
- `SalePostingAttempt` with idempotency, effect state, and recovery reason.
- `SaleStockEffectReference` and `SalePaymentEffectReference`.
- `SaleReturn` and `SaleReturnLine`.
- `SalePrintMetadata` with receipt template snapshot/version and print attempts.
- `LegacySaleReconciliationRecord` for incomplete historical source semantics.

## Source identity and persistence

Preserve `(source_system='legacy-sqlserver', source_table, source_id)`. Sale lines retain the legacy composite key `(sales_id, details_id)` and the additional `sales_details_id`; return lines retain `(back_sales_id, details_id)` plus the verified original `(sales_id, details_id)` when present. Historical rows retain raw customer sentinel, class/status/unit/payment-like values and missing bill/date states.

Use PostgreSQL `numeric` with explicit approved precision/scale for money. Quantity precision must represent verified fractional source values without guessing unit conversion. Preserve original legacy timestamps separately from UTC application audit timestamps. Posted snapshots are immutable and source identity uniqueness is enforced.

## Public in-process contracts

### ProductsCatalog → Sales

Resolve an approved product identity from exact barcode/code or search, return ambiguity candidates, approved sellable units/conversion version, product lifecycle, and price reference. Products remains the identity owner; Sales stores the captured line snapshot.

### Inventory → Sales

Validate availability and post an atomic stock effect using an intent containing source sale/document/line ID, product, store, raw and approved unit/quantity, expiry/batch evidence, actor, and idempotency key. Inventory decides concurrency, negative stock, expiry, batch, and movement result. Sales never deducts stock directly.

### Customers → Sales

Resolve customer identity, walk-in representation, credit/contract eligibility, and privacy-safe display data. Customer ID `0` is not imported as a real customer.

### CashFinancial → Sales

Accept payment/refund intent with source document, amount snapshot, tender evidence, actor, and idempotency key; return confirmed/rejected/pending effect reference. CashFinancial owns ledger, drawer, debt, and refund meaning.

### Identity/Employees → Sales

Provide authenticated actor and authorization decision for sale, discount, cancellation, return, reprint, and override actions. Historical actor source IDs remain attributable.

### SystemSettings → Sales

Provide approved receipt configuration/capability and template version. Sales stores the template snapshot used for a posted transaction; SystemSettings does not own sale history.

### Reports → Sales

Consume posted sale/return facts, explicit date basis, actor/customer/walk-in state, and reconciliation status. Reports does not recompute stock, payment, profit, or refund semantics from raw legacy fields.

## Concurrency and idempotency

The post operation must validate and mutate within the same PostgreSQL transaction boundary that owns the stock effect, or record an explicit pending/recovery state when coordination is not complete. Optimistic concurrency plus Inventory's authoritative availability check prevents two cashiers from both consuming the last quantity. A stable idempotency key prevents duplicate sale, stock, payment, refund, and print side effects. No internal HTTP calls, queues, microservices, CQRS, or distributed transactions are justified by this discovery.

## Authorization and audit

Future endpoints require server authorization for discount overrides, customer credit, cancellation, return/refund, stock exceptions, reprint, and historical import review. Audit captures actor, action, reason, source IDs, correlation ID, and timestamp. Posted documents and effect references are immutable.
