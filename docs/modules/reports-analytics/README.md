# Reports and Analytics — Deep Discovery Package

**Status:** READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED
**Evidence date:** 2026-11-18
**Owner:** Reports/Analytics
**Scope:** discovery, metric contracts, historical reconciliation, UX architecture, and implementation gates only

Reports is a read/query boundary. It does not own products, stock, purchase or sale facts, customer identity, employees, or financial postings, and it must never become a second source of truth.

## Package navigation

1. [Legacy reporting evidence](01_LEGACY_REPORTING_EVIDENCE.md)
2. [Reporting needs and scope](02_REPORTING_NEEDS_AND_SCOPE.md)
3. [Central metric dictionary](03_METRIC_DICTIONARY.md)
4. [Sales, purchases, and inventory contracts](04_SALES_PURCHASES_INVENTORY_CONTRACTS.md)
5. [Customers and financial reporting boundaries](05_CUSTOMERS_FINANCIAL_REPORTING_BOUNDARIES.md)
6. [Historical cutover and reconciliation](06_HISTORICAL_CUTOVER_AND_RECONCILIATION.md)
7. [UX architecture](07_UX_ARCHITECTURE.md)
8. [Backend, PostgreSQL, and performance](08_BACKEND_POSTGRESQL_AND_PERFORMANCE.md)
9. [Security, exports, and permissions](09_SECURITY_EXPORT_AND_PERMISSIONS.md)
10. [Risks, decisions, and acceptance](10_RISKS_DECISIONS_AND_ACCEPTANCE.md)

## Evidence and safety

- The reusable profiler is [`scripts/profile-legacy-reports.sql`](../../../scripts/profile-legacy-reports.sql). It ran against the dated, isolated, read-only LocalDB restore `PharmaCoreLegacyAnalysis_20261117` and returned 24 aggregate result sets with no source records selected.
- Exact source counts and semantic findings are recorded in [legacy reporting evidence](01_LEGACY_REPORTING_EVIDENCE.md). Stale `sys.partitions` metadata is not treated as source truth.
- Every metric is classified as `VERIFIED SOURCE FACT`, `PROPOSED OPERATIONAL`, `BLOCKED`, or `DEFERRED`. A proposed name is not permission to implement its formula.
- No business code, entity, migration, report API, dashboard, materialized view, reporting database, or import executable is created by this assignment.

**Final verdict:** READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED.
