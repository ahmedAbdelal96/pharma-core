# Backend, PostgreSQL, and Cross-Module Contracts

## Boundary

Purchases is a future module inside the single ASP.NET Core runtime and shared PostgreSQL DbContext. It owns supplier/document behavior and does not own Inventory balances, financial ledger truth, product identity, or report calculations.

Candidate concepts, not approved tables:

- `Supplier` and source identity map.
- `SupplierProductCommercialProfile`.
- `PurchaseDocument` and immutable `PurchaseLineSnapshot`.
- `PurchaseReceipt` or accepted-receiving record if the owner approves a distinct receiving step.
- `PurchaseReturn` and `PurchaseReturnLineSnapshot`.
- `PurchasePostingAttempt`/effect references for recovery and idempotency.
- `LegacyPurchaseSourceRecord` or import evidence record for quarantined/unposted history.

## Candidate data rules

Every target object retains source system/table/ID and a deterministic import run reference where migration needs it. Purchase line identity preserves the legacy composite key `(details_id, purchase_id)`; return line identity preserves `(back_purchase_id, details_id)`. Source values such as raw flags, raw quantity, counter ID, expiry, price, discount, tax-like fields, and actor IDs remain available for reconciliation.

Money uses PostgreSQL `numeric` with explicit precision/scale selected after owner-approved commercial rules. Quantities use a type/scale that can represent the verified fractional source values without converting them into a guessed pharmacy unit. UTC instants are used for application audit timestamps, while original legacy `bill_date`/`insert_date` values are preserved separately.

Constraints and indexes should cover source identity uniqueness, document-to-line integrity, mapped supplier/product/store references, immutable posted snapshots, searchable supplier/bill/date fields, and one posting reference per source document/effect. Exact names and precision belong to a future approved implementation plan.

## Purchase-to-Products contract

Purchases requests product identity and approved packaging/unit definitions through a public Products contract. Products returns canonical product identity, allowed unit definitions, conversion evidence/version, and any unresolved status. Purchases stores the historical source values and line snapshot; it never mutates product catalog values as a side effect of posting.

## Purchase-to-Inventory contract

Purchases submits an in-process `PurchaseStockEffectIntent` containing source document/line identity, product identity, store, raw quantity and unit evidence, approved normalized quantity/unit if resolved, expiry/batch evidence, accepted/bonus policy result, actor, reason, and an idempotency key. Inventory validates stock identity and owns the immutable movement plus derived balance. A successful purchase status must not be committed if a required stock effect failed; a recoverable pending state is explicit.

## Purchase-to-CashFinancial contract

Purchases submits an approved commercial effect proposal with source document, supplier, reconciled amount, line/header snapshots, discounts, charges, tax-like values, payment/reference evidence, and idempotency key. CashFinancial decides whether and how to create a payable, supplier credit, payment, refund, or historical-only record. Purchases does not infer accounting direction from `total`, `gf_id`, or `Gedo_Vendors` field names.

## Purchase-to-Sales and Reports contracts

Sales/POS consumes product and approved stock availability through Products/Inventory; it does not read purchase tables to calculate current stock. Reports consumes posted purchase facts and explicit reconciliation states, with documented grain/date basis/freshness. Reports must not recalculate profit, payable, stock, or expiry semantics from raw legacy fields.

## Authorization and audit

Future endpoints require server-side authorization for supplier changes, posting, correction, return approval, financial override, and migration review. Posted documents and effect references are immutable. Audit records include actor, action, reason, source ID, correlation ID, and timestamps. Do not reuse legacy password values or turn raw legacy permission flags into new policies without identity review.

## Transaction and recovery model

Within the modular monolith, a single PostgreSQL transaction should commit the purchase document revision and its local posting attempt state. Inventory/CashFinancial effect coordination must be an explicit in-process contract with idempotent effect references and retry/recovery state. Distributed transactions, queues, microservices, CQRS, and generic repositories are not justified by this discovery.
