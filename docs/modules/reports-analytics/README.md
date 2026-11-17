# Reports and Analytics Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-17
**Owner:** Reports/Analytics
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [business ownership analysis](../../database/business-ownership-analysis.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own report definitions, read models, filters, export contracts, freshness indicators, and reconciliation views. It does not become a second source of truth for products, stock, sales, or finance.

## Legacy evidence

No single legacy report table is authoritative. Report inputs span product, stock, purchase, sale, customer, employee, and financial tables; the 113-table coverage matrix records each source disposition.

## Actors and workflows

Users run operational reports for نواقص, رواكد, expiry, purchases, sales, returns, cashier/employee activity, and financial reconciliation. Every report declares source authority, as-of time, filters, and known exclusions.

## Ownership and consumers

Reports owns query/read models and metric definitions. Domain modules own facts and posting rules. Product, Inventory, Purchases, Sales, Customers, Employees, and Cash/Financial provide governed facts.

## Migration and reconciliation

Reproduce critical legacy outputs in a sandbox, document differences, and reconcile counts/totals by period and store. Preserve report snapshots only when they are historical evidence; do not treat an unexplained aggregate as a replacement for source records.

## Risks and open decisions

Approve KPI definitions, historical correction policy, freshness/SLA, export and privacy rules, and which legacy reports are business-critical before building read models.

**Readiness:** NOT READY — report authority and metric definitions require sign-off.
