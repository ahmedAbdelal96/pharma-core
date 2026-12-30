# Reports module

Reports owns the read-only report catalog, metric contracts, query orchestration, provenance/availability, authorized export, and reconciliation presentation. It does not own or mutate Sales, Inventory, Purchases, party, Employee, ProductsCatalog, or CashFinancial facts.

The approved implementation specification is [`R0 Reporting Architecture`](../../../../../docs/modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md); formulas and eligibility are in [`03 Metric Dictionary`](../../../../../docs/modules/reports-analytics/03_METRIC_DICTIONARY.md). Current `/reports` APIs and dashboard are an initial runtime slice, not full catalog coverage.

New report families use typed read contracts owned by source modules, explicit stable metric IDs, and declared dimensions. Use pharmacy business-date semantics, exact decimal/rational results, stable bounded paging, totals over the complete filtered population, composed permissions, and PostgreSQL reconciliation tests in a verified disposable database. Modern postings, historical evidence and reconciled continuity remain separate.

R4 adds `/api/reports/operating-result` and category document drill-down. It combines Sales activity, Inventory FIFO/loss facts, CashFinancial classified movements, and Employees monthly obligations without owning or mutating those facts. The result is suppressed when cost, commercial-return, loss-cost, or salary coverage is incomplete. Salary payments are reconciliation details only; `SALARIES` financial documents do not create a second expense. See the metric dictionary and R4 acceptance record for dates, exclusions and exact reconciliation.

The dedicated expiry report (`inventory.expiry`, INV-002) is served at `GET /api/reports/inventory/expiry` with CSV/XLSX/PDF export under the same filters. Inventory owns the expiry/cost read contract (`IInventoryReportingReader.ReadExpiryAsync`); SuppliersPurchases owns supplier attribution from posted receipts (`IPurchasesReportingReader`). Supplier and cost columns are permission-gated (`suppliers.view`, `reports.cost.view`) in rows, totals and every export format; unknown cost/supplier stay explicit, never zero. PDF rendering uses QuestPDF and discovers an Arabic font from `PHARMACORE_PDF_FONT_PATH` or system font locations.

### QuestPDF license and Arabic font (PDF export)

Expiry-report PDF rendering uses QuestPDF with
`LicenseType.Community` set in `ExpiryReportPdfBuilder`. The Community
license has eligibility conditions (organization size/revenue limits in
QuestPDF's current terms); **the owner must verify eligibility before any
commercial distribution/sale of PharmaCore** and buy a paid QuestPDF
license if the pharmacy/business does not qualify. This code does not
assert that eligibility — it only records the license type in use.

No font file is bundled (no copyrighted font is shipped). At render time
the builder discovers an Arabic-capable font: `PHARMACORE_PDF_FONT_PATH`
override first, then system locations (Windows Segoe UI/Tahoma/Arial,
which ship with Windows and cover Arabic; Noto Arabic families on Linux).
If `PHARMACORE_PDF_FONT_PATH` points to a missing file, or no Arabic font
is found at all, PDF export fails with a clear Arabic `PDF-FONT-MISSING`
error instead of silently producing a PDF with missing Arabic glyphs.
CSV/XLSX export remain available in that state. On a standard Windows
install no action is needed; if the error appears, install an Arabic font
or set `PHARMACORE_PDF_FONT_PATH` to an existing Arabic TTF/OTF.

## Owner alert center 2026-12-30

`GET /api/reports/owner-alerts` requires `reports.owner-alerts.view` (owner-only by default) and then filters each section by its underlying permission. Alerts are derived, bounded, self-clearing, and contain no cost/profit. Backup alerts use only configured `backup-status.json` evidence; missing/unreadable evidence is Unknown, never success.
