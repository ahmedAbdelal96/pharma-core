# CashFinancial — Backend, PostgreSQL, and Cross-Module Contracts

This document defines future boundaries only. No controller, service, entity, migration, or endpoint is implemented by this study.

## Module boundary

CashFinancial will live inside the existing one-project ASP.NET Core modular monolith and one `PharmaCoreDbContext`. Future implementation must use the canonical module folders, one `DependencyInjection.cs`, thin controllers, service-owned rules, explicit DTOs, and central EF configurations/migrations. Do not add a generic repository, MediatR/CQRS, internal HTTP, broker, distributed transaction, or extra project without measured approval.

## Public contract shapes

The exact DTO names and routes require owner approval. The conceptual contracts are:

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

The owning commercial module calls a small public CashFinancial contract inside the same process. The service validates source status, authorization, precision, idempotency, and effect uniqueness. Where document and effect must be atomic, one PostgreSQL transaction covers both. No remote call occurs inside that transaction. Pending states are explicit and recoverable; retries are idempotent.

## PostgreSQL design principles

- Use `numeric`/C# `decimal` with an owner-approved precision/scale and documented rounding policy; do not port SQL Server `money`/`float` blindly.
- Keep source IDs as typed source mappings, preserving source table and source identifier; do not overload a target numeric key across source namespaces.
- Use non-null, check, unique, foreign-key, and idempotency constraints where the approved workflow requires them.
- Use UTC instants for technical timestamps and explicit business dates for pharmacy operations.
- Keep posted effects immutable and add reversal links rather than destructive updates.
- Query histories with server-side pagination, stable ordering, no tracking, and projections.
- Add audit fields only after actor/action/reason/retention requirements are approved; do not create a speculative generic audit subsystem.

## Cross-module ownership

Sales owns sale/return commercial totals and line snapshots; Purchases owns purchase/return commercial documents; Customers/Vendors own identity and eligibility; Inventory owns stock effects; Identity/Employees owns actor permissions; Reports owns reconciled read models/queries; LegacyImport owns raw evidence and classification. CashFinancial alone owns approved financial effects and balances.

## Security

The backend is authoritative for finance permissions. Manual adjustments, refunds, supplier payments, and customer collections require explicit policies and object-level checks. No legacy password/hash or source credential is reused. Do not expose raw financial codes or source notes to a caller without a documented permission and privacy need.
