# Reports and analytics backend

Use [`R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md`](../../../../docs/modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md) and [`03_METRIC_DICTIONARY.md`](../../../../docs/modules/reports-analytics/03_METRIC_DICTIONARY.md) as the approved catalog, formula, security and availability contracts. The existing dashboard is an initial runtime slice; R1–R7 specify subsequent work. Reports reads PostgreSQL facts and never owns or mutates those facts.

- Use small typed reporting read contracts owned by source domains; Reports must not query their private entities/services. Keep each report-family query explicit rather than adding a generic query builder.
- Accept inclusive pharmacy business dates and use `IPharmacyCalendar` to compute `[startUtc, endExclusiveUtc)`; do not label them UTC filters.
- Bound date ranges, page sizes, grouping cardinality and exports. Apply stable ordering and project only required fields. Report filtered-result totals independently from page totals.
- Keep DTOs and metadata permission-separated: operational facts, financial balances, employee attribution, migration evidence, cost and export.
- Compose all underlying data permissions with report discovery/execution/export permission; apply the same scope to rows, totals, charts and drilldowns. Unsupported store scope fails closed.
- Use exact PostgreSQL decimal arithmetic and invariant decimal text. Preserve rational quantities and units; convert only through the approved ProductsCatalog packaging snapshot.
- Define source date for every metric. Historical source insertion time is not a sale business date.
- Returns remain a separate population unless an approved metric specifies original link, date basis, and precision.
- Export uses the same report definition, filters and scope as the screen, is audited and safe against spreadsheet formula injection, and rejects oversize ranges rather than truncating.
- Run real PostgreSQL integration coverage on `pharmacore_test_*`; read-only operational verification must not post fixture rows.
