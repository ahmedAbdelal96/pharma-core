# Sales and POS Module

| Field | Value |
|---|---|
| Purpose | Evidence-led design for شاشة البيع, sales documents, returns, cashier operations, customer attribution, payment intent, and reconciliation |
| Status | POS FRONTEND IMPLEMENTED — LEGACY SALES HISTORY ARCHIVED READ-ONLY; STOCK AND FINANCIAL CUTOVER DEFERRED |
| Owning domain | Sales/POS |
| Evidence date | 2026-11-24 revalidation; original aggregate study 2026-11-18 |
| Source authority | [legacy schema](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [legacy data quality](../../database/legacy-data-quality.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md) |
| Analysis database | `PharmaCoreLegacyAnalysis_20261117` — isolated LocalDB, reverified `ONLINE`/`READ_ONLY` on 2026-11-24 |
| Open decisions | D-026 through D-035 in the [decision register](../../decisions/DECISION_REGISTER.md) |

## Scope and readiness

The original study remains the legacy evidence and product contract. The approved modern backend slice is now implemented under `Modules/Sales`, `Modules/Customers`, `Modules/CashFinancial`, and the ProductsCatalog/Inventory public contracts. The real POS frontend is implemented under `frontend/src/modules/sales/` with customer lookup, invoice/return screens, server-paginated catalog search, stable checkout retry keys, and honest blocked/error/print-recovery states.

Implemented backend boundaries include exact string quantities and money, approved product prices, customer credit policy, cash/default-drawer resolution, manual InstaPay/wallet attestation, credit and split settlement, immutable sale/return snapshots, receipt snapshots, real PostgreSQL idempotency/concurrency, and typed Inventory posting. The legacy import/reconciliation gate remains separate and blocked until its evidence and owner decisions are complete.

The analysis reused the existing isolated LocalDB database after verifying the approved backup identity and restoring `READ_ONLY=True`. The aggregate profile discovered that earlier metadata counts were approximate/stale: exact `COUNT(*)` is 24,656 `Sales_header` rows and 39,747 `Sales_details` rows. The apparent 21-row detail gap is therefore a metadata-count discrepancy, not 21 orphan rows.

The legacy study is retained for review. The modern implementation uses the owner-approved scope: Cash, manual InstaPay, manual wallets, registered-customer credit, and split settlement; Visa/provider integrations are not implemented. Ordinary cash checkout omits an allocation and resolves exactly one active default cash drawer for the selected store.

Money crosses the API as invariant decimal text and is stored as PostgreSQL `numeric(20,4)`; exact quantities retain rational numerator/denominator text. No rounding is performed. A non-terminating exact conversion is not silently made operational. Returns lock the original sale movement inside the PostgreSQL transaction, cap cumulative quantity, preserve attribution, and record an immutable refund or credit adjustment. Available returns affect available balance; Quarantine/Rejected returns remain posted evidence without increasing available stock.

## Study package

- [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md) — exact counts, schema, joins, header quality, customer sentinels, and aggregate profiling.
- [`02_SALES_REQUIREMENTS_AND_WORKFLOWS.md`](02_SALES_REQUIREMENTS_AND_WORKFLOWS.md) — cashier lifecycle, posting, recovery, permissions, and audit.
- [`03_SALES_UNITS_PRICING_AND_DOCUMENT_SEMANTICS.md`](03_SALES_UNITS_PRICING_AND_DOCUMENT_SEMANTICS.md) — units, quantities, pricing, discounts, totals, and opaque flags.
- [`04_CUSTOMERS_PAYMENTS_AND_CASHIER_INTEGRATION.md`](04_CUSTOMERS_PAYMENTS_AND_CASHIER_INTEGRATION.md) — walk-in sales, customer identity, payment intent, and CashFinancial boundary.
- [`05_RETURNS_AND_POSTING_CONSISTENCY.md`](05_RETURNS_AND_POSTING_CONSISTENCY.md) — return linkage, refunds, stock re-entry, and duplicate-effect prevention.
- [`06_UX_ARCHITECTURE.md`](06_UX_ARCHITECTURE.md) — desktop-first Arabic RTL cashier experience, scanner, keyboard, and states.
- [`07_BACKEND_POSTGRESQL_AND_CONTRACTS.md`](07_BACKEND_POSTGRESQL_AND_CONTRACTS.md) — candidate target concepts, cross-module contracts, concurrency, and idempotency.
- [`08_MIGRATION_AND_RECONCILIATION.md`](08_MIGRATION_AND_RECONCILIATION.md) — deterministic source mapping, exact counts, historical preservation, and cutover.
- [`09_RISKS_DECISIONS_AND_ACCEPTANCE.md`](09_RISKS_DECISIONS_AND_ACCEPTANCE.md) — independent review, open decisions, acceptance, and readiness.
- [`10_LEGACY_SALES_BEHAVIOR_VALIDATION.md`](10_LEGACY_SALES_BEHAVIOR_VALIDATION.md) — revalidated backup provenance, schema, keys, aggregate evidence, packaging, pricing, and source-behavior classifications.
- [`11_CASHIER_SCREEN_UX_AND_INTERACTION_CONTRACT.md`](11_CASHIER_SCREEN_UX_AND_INTERACTION_CONTRACT.md) — implementation-ready Arabic RTL cashier layout, scanner/keyboard behavior, modal boundaries, accessibility, and recovery states.
- [`12_SALES_POSTING_PRICING_PAYMENT_AND_INVENTORY_CONTRACT.md`](12_SALES_POSTING_PRICING_PAYMENT_AND_INVENTORY_CONTRACT.md) — exact pricing/quantity rules, payment dependency, typed Inventory boundary, returns, printing, idempotency, and audit.
- [`13_BACKEND_FRONTEND_IMPLEMENTATION_PLAN_AND_ACCEPTANCE.md`](13_BACKEND_FRONTEND_IMPLEMENTATION_PLAN_AND_ACCEPTANCE.md) — staged implementation ownership, candidate routes, real-stack acceptance, and LegacyImport separation.
- [`14_OWNER_DECISION_AND_SCOPE_APPROVAL_PACK.md`](14_OWNER_DECISION_AND_SCOPE_APPROVAL_PACK.md) — D-026 through D-035 approval form, recommended phase-1 scope, and go/no-go checklist.

## Ownership boundary

Sales owns cart/document lifecycle, immutable sale-line snapshots, customer selection reference, payment intent, return authorization, and receipt content/snapshot. Products owns product identity and approved sellable units. Inventory owns availability and stock movements. Customers owns identity and credit/contract policy. CashFinancial owns approved tender/refund/ledger effects. Identity/Employees own actor and permission decisions. SystemSettings owns receipt configuration and print capability. Reports consumes posted facts and reconciliation states.

## Safety rules

- A draft cart is not stock or cash truth.
- An ambiguous product, unit, expiry/batch, price, customer-credit, or payment state cannot silently post.
- A posted sale is immutable; correction uses return/reversal/approved adjustment.
- Printing happens after business posting; print failure never creates a second sale or rolls back a committed sale.
- Walk-in/sentinel customer values do not become fabricated customer records.
- Historical records preserve missing invoice metadata and source uncertainty.

## Current validation result

The approved backup fingerprint and `FILE=2` metadata were rechecked on 2026-11-24. The analysis database was confirmed `ONLINE` and `READ_ONLY` before the bounded aggregate profile ran. The full profile remains the historical aggregate study; the bounded profile is the repeatable constrained-LocalDB check. Neither profile selects private customer/invoice records or creates operational effects.
