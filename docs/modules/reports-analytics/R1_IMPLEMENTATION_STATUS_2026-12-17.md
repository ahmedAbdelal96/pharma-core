# PharmaCore R1 Reporting Implementation Status

**Updated:** 2026-12-17  
**Workspace branch:** `dev`  
**Baseline:** `cd1fcebe58083803d3c270fa6c71051c75343df0`
**Status:** Implemented reference slice; R1 acceptance remains open for the gaps listed below.

## Implemented

- Permission-filtered Reports Center for the three working reference reports: posted Sales Analysis, Stock Availability/Expiry, and historical Sales Activity.
- Shared Arabic RTL workspace with pharmacy business-date presets, search, contextual searchable customer filter, store/status/expiry filters, server-side paging/sorting, clear filter summaries, full-filter count/value summaries, and separate legacy history coverage/default period.
- Sales day/week/month trend aggregation and previous-period comparison. Historical insertion chronology remains explicitly separate from sale date and operating metrics.
- User-owned PostgreSQL favorites, recent reports, named filters, grouping/sort and column selections. Saved views validate report ID/version, permissions, filters and columns on read/write. Customer rows are redacted unless the caller has `customers.view`; store-bearing routes require `inventory.stores.view`.
- CSV with UTF-8 BOM and spreadsheet-formula protection. XLSX via ClosedXML with RTL sheet, Arabic headings, filter/source metadata, typed integer/date fields, and money/rational quantity preserved as text to avoid Excel precision loss. Export uses the full filtered result with a 10,000-row explicit rejection limit.
- Branded A4 landscape browser print style, repeated table headers and non-splitting rows. The print page explicitly identifies the displayed page; CSV/XLSX provide the complete filtered result.
- Isolated PostgreSQL browser fixture with 70 posted sales, a return, 8 stock positions across two stores, and 3 historical documents/lines. It includes anonymous/registered customers, fractional quantities, dates, and long Arabic names.

## Development database verification

The actual `pharmacore_dev` verification ran in one PostgreSQL `READ ONLY` transaction and rolled back. It verified both pending catalog-search and report-preferences migrations, five catalog indexes, and read queries across all three report surfaces. No fixture rows or business writes were made.

| Read result | Count |
|---|---:|
| Posted modern sales | 0 |
| Available / established-zero stock positions | 3,385 / 6,306 |
| Historical sale/return headers | 25,839 |
| Historical lines / product-mapped lines | 41,135 / 41,135 |
| Historical financial evidence / needs review | 26,904 / 26,904 |
| Historical purchase source rows | 814 |

Application-service timings over 30 sequential samples against the actual imported data (warm measurements after the first sample):

| Report | p50 | p95 | Max |
|---|---:|---:|---:|
| Sales analysis (no modern invoices) | 4.3 ms | 6.2 ms | 7.8 ms |
| Stock availability (9,691 positions) | 57.1 ms | 66.1 ms | 66.6 ms |
| Historical activity (25,839 headers / 41,135 lines) | 107.6 ms | 132.5 ms | 134.1 ms |

The historical query uses the current EF migration index state; the previously captured proxy plan on `pharmacore_dev` used a sequential scan/top-N sort at 64.2 ms cold/13,344 shared buffer reads. No new index was justified from that single modest-volume observation. These are local measurements, not production guarantees.

## Authenticated browser and HTTP evidence

A real Chromium run used the actual API and PostgreSQL on isolated `pharmacore_test_reports_20261216` at separate ports (the user's local server stayed running). The populated run exercised saved-view create/restore with column visibility, sales/stock/history filters, invoice/source navigation, CSV, XLSX download, and PDF print generation. Horizontal page-overflow checks passed at 1920, 1440, 1366, 1280, 1024, 768, and 390 px. Print preview/PDF were generated from Chromium.

| Authenticated endpoint | Population | Cold | Warm p50 | Warm p95 | Warm max |
|---|---|---:|---:|---:|---:|
| Sales analysis | 30 matching of 70 fixture invoices | 335.6 ms | 24.2 ms | 40.8 ms | 50.9 ms |
| Stock availability | 8 fixture positions | 116.7 ms | 23.1 ms | 25.7 ms | 26.5 ms |
| Historical activity | 3 fixture documents | 92.5 ms | 18.3 ms | 33.3 ms | 52.0 ms |

Each endpoint has 30 warm HTTP samples at concurrency 1. Eight concurrent sales-report readers completed in 217.5 ms total (27.2 ms average). Full-filter XLSX export for the 30 matching sales invoices took 1,066.3 ms and was 9,199 bytes. The fixture is intentionally small; these results do not establish performance at growth-scale volumes. No simultaneous POS or inventory write workload was run.

### Populated browser screenshots

All screenshots contain synthetic data from the disposable report fixture, not pharmacy records.

![Reports Center populated at desktop width](evidence/2026-12-17/reports-center-1440.png)

![Sales Analysis populated at desktop width](evidence/2026-12-17/sales-analysis-1440.png)

![Stock Availability populated at desktop width](evidence/2026-12-17/stock-availability-1440.png)

![Historical Sales Activity at desktop width](evidence/2026-12-17/historical-sales-1440.png)

![Sales Analysis print preview](evidence/2026-12-17/sales-analysis-print-preview.png)

![Stock Availability at mobile width](evidence/2026-12-17/stock-availability-390.png)

## Verification run

- `dotnet build backend/src/PharmaCore.Api/PharmaCore.Api.csproj -c Release --no-restore -p:UseAppHost=false` — passed, 0 warnings/errors before final frontend-only refinement.
- `dotnet test ... --filter ReportRegistryTests|ReportWorkbookBuilderTests|ReportsBrowserFixtureSeedTests|ReportsCustomerRedactionTests` — passed, 5 tests; PostgreSQL fixture tests used the named isolated database.
- `ReportsReadOnlyDatabaseVerificationTests` — passed against verified local `pharmacore_dev`; read-only transaction, no fixture writes.
- `npm run typecheck`, `npm run lint`, `npm run test -- --run` — passed (99 frontend tests before the last column/print UI refinement; typecheck/lint rerun after it).
- Authenticated Playwright real-browser populated workflow — passed; PDF print and XLSX ZIP output were checked.
- Authenticated HTTP performance workflow — passed with the measurements above.

## Remaining acceptance gaps

### Verified follow-up changes (2026-12-17)

- Sales comparison now labels invoice-count and invoice-value changes separately and uses the corresponding API percentages. The trend chart now has a definite plot height and a server-provided peak value axis; the existing populated screenshot showed the prior percentage-height defect.
- Inventory exact rational quantities display as exact mixed quantities when applicable (for example, `103/8` as `12 7/8`) while retaining numerator and denominator in the detail title.
- Per-user default column selections are persisted separately from named saved views. The API validates report and column permissions on write and filters unavailable columns on read.
- Report headers no longer show the raw configured timezone identifier.
- The committed screenshots still show the preceding UI version; updated screenshots have not yet been captured.

Follow-up verification:

- API Release build — passed, zero warnings/errors.
- Focused report registry and workbook integration tests — passed, 3 tests.
- Frontend typecheck, lint, and tests — passed, 101 tests.
- The read-only `pharmacore_dev` verification test was skipped because its explicit connection is not configured in this session. No development database writes were made.

R1 is not complete until these are closed:

1. Expandable grouped result tables, group subtotals, and full filtered-result table totals.
2. Full-result print pagination; current printed page is labeled and browser exports provide all filtered rows.
3. Direct authenticated forbidden-response coverage for every sensitive report/filter/export endpoint and restricted employee browser scenarios.
4. Report queries running under concurrent POS/inventory write workload and a larger representative growth dataset with actual query plans.
5. Typed read contracts owned by Sales, Inventory and LegacyImport rather than Reports querying their entity sets directly.
6. Cost foundation required by R0: purchase unit cost and packaging are retained on draft/operational purchase lines, but immutable receipt-layer cost capture, deterministic cost release, residual allocation under concurrency, and original-cost return restoration do not yet exist. Therefore COGS, valuation, turnover and profitability remain unavailable; legacy opening-stock costs remain unknown.

Do not claim R1 complete or production-scale performance until the above work and reconciliation is verified.




