# Backend, PostgreSQL, and Performance

Reports is a read-only projection over the same PostgreSQL database and domain-owned tables. It uses no-tracking aggregate queries, stable ordering, max 367-day periods, a 250-row inventory/party cap, and a 10,000-row export cap that rejects wider exports instead of silently truncating.

Sales sums are computed by PostgreSQL over posted documents. Trend rows aggregate by day in PostgreSQL and may be combined into week/month buckets after the bounded daily result. Product activity counts lines and does not mix package units. Inventory lists project only position fields; no cost valuation is calculated.

The CSV export is UTF-8 with BOM, quoted fields, spreadsheet formula-prefix protection, and an immutable audit event. It uses the same filter/date semantics as the dashboard. No new database migration or infrastructure was necessary.

Representative query performance is recorded in the delivery verification report and is measured against the current operational database using read-only access. Do not infer capacity beyond that data volume and local host.
