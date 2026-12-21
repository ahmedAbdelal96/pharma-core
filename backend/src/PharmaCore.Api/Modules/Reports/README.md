# Reports module

Reports owns the read-only report catalog, metric contracts, query orchestration, provenance/availability, authorized export, and reconciliation presentation. It does not own or mutate Sales, Inventory, Purchases, party, Employee, ProductsCatalog, or CashFinancial facts.

The approved implementation specification is [`R0 Reporting Architecture`](../../../../../docs/modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md); formulas and eligibility are in [`03 Metric Dictionary`](../../../../../docs/modules/reports-analytics/03_METRIC_DICTIONARY.md). Current `/reports` APIs and dashboard are an initial runtime slice, not full catalog coverage.

New report families use typed read contracts owned by source modules, explicit stable metric IDs, and declared dimensions. Use pharmacy business-date semantics, exact decimal/rational results, stable bounded paging, totals over the complete filtered population, composed permissions, and PostgreSQL reconciliation tests in a verified disposable database. Modern postings, historical evidence and reconciled continuity remain separate.

R4 adds `/api/reports/operating-result` and category document drill-down. It combines Sales activity, Inventory FIFO/loss facts, CashFinancial classified movements, and Employees monthly obligations without owning or mutating those facts. The result is suppressed when cost, commercial-return, loss-cost, or salary coverage is incomplete. Salary payments are reconciliation details only; `SALARIES` financial documents do not create a second expense. See the metric dictionary and R4 acceptance record for dates, exclusions and exact reconciliation.
