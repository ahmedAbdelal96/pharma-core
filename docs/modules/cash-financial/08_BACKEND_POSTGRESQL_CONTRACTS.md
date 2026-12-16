# CashFinancial — Backend, PostgreSQL, and Cross-Module Contracts

This document records implemented CashFinancial contracts and their remaining boundaries.

## Module boundary

CashFinancial lives inside the existing one-project ASP.NET Core modular monolith and one `PharmaCoreDbContext`. Controllers remain thin; services own posting, validation, and idempotency; EF configurations and migrations remain centralized. No extra service, broker, or accounting ERP is required.

## Public contract shapes

The implemented API includes account and movement operations, customer collections and receivables, supplier statements/payments/refunds, opening-balance review, cash-count reconciliation, and legacy evidence review. New tender references are operator-attested; no external provider confirmation is claimed.

| Contract | Required input | Required output/status |
|---|---|---|
| Payment intent | source module/type/id, amount, currency, payment purpose, idempotency key, actor | intent ID, status, source snapshot, expiry/retry state |
| Tender confirmation | intent ID, method, confirmed amount, actor, business date, device/session context | confirmed tender and posted/pending/failed result |
| Refund request | source sale/return identity, approved amount/lines, reason, actor | review state, reversal/effect status, residual |
| Cash movement | cash location/session, signed amount, reason, actor, idempotency key | immutable movement and running/reconciled view |
| Balance read | customer/vendor public ID, as-of date, basis, permission | balance/status/provenance; never an editable snapshot |
| Reconciliation | source scope, date basis, grain, tolerance | source counts, matched/ambiguous/unmatched counts, residual, status |
| Legacy financial evidence | source tuple, raw values/types, classification, import run | staged record, mapping state, rejection/defer reason |

Responses must use the existing direct DTO/ProblemDetails conventions and correlation header. Financial errors must be safe, structured, and traceable without logging personal or monetary record bodies.

## Transaction coordination

The owning commercial module calls a small public CashFinancial contract inside the same process. A completed new purchase receipt and its supplier payable/status share one PostgreSQL transaction; posted returns create supplier credits. Unsupported monetary precision is retained as `FinancialReviewRequired` rather than rounded. Customer/supplier settlements and paired transfers are transactional. No remote call occurs inside a transaction.

## PostgreSQL design principles

- EGP effects use PostgreSQL `numeric(20,4)` and C# `decimal`; requests with greater precision are rejected rather than rounded.
- Keep source IDs as typed source mappings, preserving source table and source identifier; do not overload a target numeric key across source namespaces.
- Use non-null, check, unique, foreign-key, and idempotency constraints where the approved workflow requires them.
- Use UTC instants for technical timestamps and explicit business dates for pharmacy operations.
- Posted account movements are immutable through both the application and a PostgreSQL trigger. Manual movements and paired transfers have permissioned compensating reversals; sale/purchase corrections stay with their owning documents.
- Query histories with server-side pagination, stable ordering, no tracking, and projections.
- Add audit fields only after actor/action/reason/retention requirements are approved; do not create a speculative generic audit subsystem.

## Cross-module ownership

Sales owns sale/return commercial totals and line snapshots; Purchases owns purchase/return commercial documents; Customers/Vendors own identity and eligibility; Inventory owns stock effects; Identity/Employees owns actor permissions; Reports owns reconciled read models/queries; LegacyImport owns raw evidence and classification. CashFinancial alone owns approved financial effects and balances.

## Security

The backend is authoritative for finance permissions. Manual adjustments, refunds, supplier payments, and customer collections require explicit policies and object-level checks. No legacy password/hash or source credential is reused. Do not expose raw financial codes or source notes to a caller without a documented permission and privacy need.

Opening balances require explicit amount, date, reason, and optional evidence links. The same target cannot have multiple pending/approved openings, and operational activity is rechecked at approval to prevent double-counting. A verified zero is an approved opening without a movement. Historical legacy financial rows remain evidence only and do not create live balances. Cash reconciliation stores a counted/book comparison and does not automatically adjust the account.
