# Customers and Customer Accounts Module

| Field | Value |
|---|---|
| Purpose | Evidence-led design for customer identity, walk-in attribution, customer history, and approved account eligibility |
| Status | READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED |
| Owning domain | Customers |
| Evidence date | 2026-11-18 |
| Analysis database | `PharmaCoreLegacyAnalysis_20261117` — isolated LocalDB, `READ_ONLY` |
| Source authority | [legacy schema](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [legacy data quality](../../database/legacy-data-quality.md), [migration strategy](../../database/migration-and-reconciliation-strategy.md) |
| Open decisions | D-036 through D-045 in the [decision register](../../decisions/DECISION_REGISTER.md) |

## Scope and readiness

This study defines the future Customers domain without implementing entities, PostgreSQL tables, migrations, APIs, services, frontend pages, or import executables. It separates verified legacy structure and aggregate observations from proposed product behavior.

The corrected source names and exact counts are `Customer=25`, `Customer_Class=2`, `Customer_Area=1`, `customer_contracts=0`, `Gedo_customers=78`, and exact `Gedo_Financial=25,866`. The legacy inventory metadata reports `Gedo_Financial=25,877`; that stale metadata difference is documented and must not be used as an exact migration total.

Implementation remains blocked until identity duplicate policy, walk-in attribution, lifecycle semantics, credit/balance authority, contract/insurance scope, privacy policy, and reconciliation thresholds are approved.

## Study package

- [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md) — exact source names/counts, schema, candidate joins, identity quality, financial references, and sales history.
- [`02_IDENTITY_AND_CLASSIFICATIONS.md`](02_IDENTITY_AND_CLASSIFICATIONS.md) — canonical identity, source mapping, duplicate review, lifecycle, classes, areas, contracts, and insurance-like fields.
- [`03_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md`](03_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) — customer directory, creation, history, eligibility, duplicate review, and legacy review workflows.
- [`04_WALK_IN_SALES_AND_FINANCIAL_INTEGRATION.md`](04_WALK_IN_SALES_AND_FINANCIAL_INTEGRATION.md) — Sales, CashFinancial, Reports, Identity, and LegacyImport contracts.
- [`05_UX_ARCHITECTURE.md`](05_UX_ARCHITECTURE.md) — desktop-first Arabic RTL information architecture and privacy-safe states.
- [`06_BACKEND_POSTGRESQL_AND_CONTRACTS.md`](06_BACKEND_POSTGRESQL_AND_CONTRACTS.md) — candidate target concepts, constraints, authorization, search, and cross-module boundaries.
- [`07_MIGRATION_AND_RECONCILIATION.md`](07_MIGRATION_AND_RECONCILIATION.md) — deterministic source mapping, sentinel handling, rejected records, reruns, and cutover gates.
- [`08_RISKS_DECISIONS_AND_ACCEPTANCE.md`](08_RISKS_DECISIONS_AND_ACCEPTANCE.md) — independent review, open decisions, verification, and readiness.

## Ownership boundary

Customers owns canonical customer identity, privacy-safe contact data, lifecycle, classification references, and approved eligibility policy. Sales owns sale documents and immutable customer attribution snapshots. CashFinancial owns authoritative debt, payment, refund, and ledger effects. Reports consumes reconciled public read contracts. Identity/Employees authorize staff actions and provide actor attribution. LegacyImport stages source rows, mappings, rejects, and reconciliation evidence; it does not own customer meaning.

## Non-negotiable safety rules

- A walk-in/sentinel sale is not a Customer row and must not create a fake customer.
- `customer_current_money`, `customer_max_money`, `customer_start_money`, and `Gedo_customers.total` are preserved source evidence, not approved balances or credit limits.
- No automatic merge by name, phone, mobile, address, or customer code is allowed without an audited owner-approved identity rule.
- Historical sales and returns preserve their original source customer reference, including raw sentinel `0` and unresolved nonzero references.
- Financial effects are never written by Customers; they are read from CashFinancial through a narrow approved contract.
- Customer data is not exposed in logs, committed fixtures, profiling output, or unbounded client-side search results.
