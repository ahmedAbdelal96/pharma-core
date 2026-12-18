# PharmaCore R1 Reporting Implementation Status

**Updated:** 2026-12-17  
**Workspace branch:** `dev`  
**Baseline for R1-A:** `3a05f193198210451fa57c3ae1d3e5a6316495d6`
**Status:** R1-A query/aggregation and R1-B reporting workspace/output are implemented and verified. Overall R1 acceptance remains open for the separate follow-up work listed below.

## Implemented

- Permission-filtered Reports Center for the three working reference reports: posted Sales Analysis, Stock Availability/Expiry, and historical Sales Activity.
- Shared Arabic RTL workspace with pharmacy business-date presets, search, contextual searchable customer filter, store/status/expiry filters, server-side paging/sorting, clear filter summaries, full-filter count/value summaries, and separate legacy history coverage/default period.
- Sales day/week/month trend aggregation and previous-period comparison. Historical insertion chronology remains explicitly separate from sale date and operating metrics.
- User-owned PostgreSQL favorites, recent reports, named filters, grouping/sort and column selections. Saved views validate report ID/version, permissions, filters and columns on read/write. Customer rows are redacted unless the caller has `customers.view`; store-bearing routes require `inventory.stores.view`.
- CSV with UTF-8 BOM and spreadsheet-formula protection. XLSX via ClosedXML with RTL sheet, Arabic headings, filter/source metadata, typed integer/date fields, and money/rational quantity preserved as text to avoid Excel precision loss. Export uses the full filtered result with a 10,000-row explicit rejection limit.
- Branded A4 landscape browser print style, repeated table headers and non-splitting rows. Full filtered results print with a 10,000-row safety cap; oversized results are rejected rather than truncated. CSV/XLSX provide the complete filtered result.
- Isolated PostgreSQL browser fixture with 70 posted sales, a return, 8 stock positions across two stores, and 3 historical documents/lines. It includes anonymous/registered customers, fractional quantities, dates, and long Arabic names.
- Domain-owned read contracts for operational Sales and archived Sales in Sales, grouped stock availability in Inventory, and legacy financial-evidence/refresh coverage in LegacyImport. Reports maps them to stable API DTOs.
- PostgreSQL grouped result pages, deterministic ordering, group details, full-scope totals, prior-period comparisons, metric availability and historical coverage for the operational Sales, stock availability and historical Sales reports.
- Grain-safe Sales group measures: invoice totals only at invoice/date/customer/store/employee grain, line totals at product and compatible header dimensions, and payment-allocation totals only at payment-method grain. No invoice/payment or header/line join fanout.
- Stock groups split by product/store/unit/expiry status; they report stock-position, available-position and sellable-position counts separately. Physical and sellable quantities are returned only where the group stays within a unit and its numeric quantity is known; mixed-unit totals are null and explicitly marked.
- Historical sales grouping uses source insertion chronology and verified customer/store/employee links, counts only, and never promotes raw amounts or dates to operational measures. Unmapped product lines remain a separate evidence group.
- Typed grouped endpoints and detail routes are available for the three reports. Sensitive customer, employee and payment-method dimensions are permission checked before group labels or totals are returned.

## R1-B delivery (2026-12-17)

- All three reference reports use grouped R1-A endpoints, with dimension-appropriate measures, visible group subtotals, separate full-filter totals, server pagination, and lazy group details that retain the original scope and cancel obsolete requests.
- Sales supports business date, customer, store, product, employee and payment method grouping. Invoice, sale-line and payment-allocation measures remain at their own grains. A customer-list contextual link opens Sales Analysis with the authorized customer filter applied.
- Stock supports product, store, unit and expiry grouping; physical, available, sellable, zero and unestablished positions are separate. Incompatible units never share a quantity total. Decimal display removes insignificant trailing zeroes as text without numeric conversion; rational detail quantities remain exact.
- Historical sales supports chronology, product, customer, store and cashier/inserted-by actor grouping. It remains source evidence, not operational revenue or financial activity.
- The shared output menu exports the current detail/group mode to CSV or XLSX. Full-result printing pages through the server at 100 rows per request, refuses more than 10,000 rows, includes pharmacy identity, period/filter metadata, generated time, full-scope totals and group rows, and keeps the document mounted through `afterprint`.
- Reports Center, Sales invoices, Inventory stock and customer lists provide permission-aware report entry points. Sales Analysis reads `customerId` from route search parameters.
- Added reusable `GroupedReportTable`, `ReportOutputMenu`, `ReportPrintDocument`, bounded `fetchAllReportPages`, and exact decimal-text formatting.

### R1-B populated browser evidence

Real Chromium ran against `pharmacore_test_reports_20261216`; no synthetic data was written to `pharmacore_dev`. The named disposable fixture contains 70 posted sales over 70 days, 8 stock positions in two stores, and 3 historical documents/lines. The authenticated workflow exercised all 6 Sales dimensions, all 4 Stock dimensions, all 5 Historical dimensions, lazy expansion, saved views and columns, CSV/XLSX outputs, detailed and grouped print, original-source navigation, and the customer contextual route (10 matching invoices within its selected 30-day range). Checks completed at 1920, 1440, 1366, 1280, 1024, 768 and 390 px with no horizontal document overflow.

Populated desktop/mobile and print-preview captures are stored in `evidence/2026-12-17/`. Chromium generated an operational Sales PDF with more than one page and downloaded XLSX files with valid ZIP headers. Fixture data is synthetic and isolated.

### R1-B verification

- Backend Release build: passed with zero warnings/errors.
- Focused backend report/workbook/redaction/populated-fixture tests: 6 passed, including PostgreSQL customer-group reconciliation for all 70 invoices.
- `npm run typecheck` — passed; `npm run lint` — passed; `npm run test -- --run` — 18 files / 105 tests passed; `npm run build` — passed (Vite 7.3.8, 1,945 modules; largest initial chunk 461.05 kB / 144.16 kB gzip, no size warning).
- Real Chromium populated reporting workflow: passed against the isolated PostgreSQL fixture database, including all group dimensions, context route, exports, full-result print and viewport checks.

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
| Opening stock positions (all statuses) | 9,691 |

Application-service timings over 30 sequential samples against the actual imported data (warm measurements after the first sample):

| Report | p50 | p95 | Max |
|---|---:|---:|---:|
| Sales analysis (no modern invoices) | 4.5 ms | 7.0 ms | 7.9 ms |
| Stock availability (9,691 positions) | 112.0 ms | 147.4 ms | 150.8 ms |
| Historical activity (25,839 headers / 41,135 lines) | 145.6 ms | 175.3 ms | 177.2 ms |

The new grouped service queries were measured in 30 sequential samples against `pharmacore_dev`, separating the first cold call from 29 warm calls: Sales business-date groups cold 11.9 ms, warm p50 9.5 ms / p95 11.4 ms / max 11.4 ms; Inventory unit groups cold 179.9 ms, warm p50 151.5 ms / p95 170.5 ms / max 171.0 ms. The inventory query returns grouped counts for all 9,691 positions and 3,778 `(product, store, unit)` groups. Historical grouped reconciliation covers 25,839 headers and 41,135 lines.

The historical query uses the current EF migration index state; the current representative plan on `pharmacore_dev` uses a sequential scan/top-N sort for a 25,839-header one-day customer slice at 22.0 ms, with 11,168 shared-buffer hits and 3,891 reads, plus the indexed line-document lookup. No new index was justified from this modest-volume observation. These are local measurements, not production guarantees.

## Authenticated browser and HTTP evidence

A real Chromium run used the actual API and PostgreSQL on isolated `pharmacore_test_reports_20261216` at separate ports (the user's local server stayed running). The populated run exercised saved-view create/restore with column visibility, sales/stock/history filters, invoice/source navigation, CSV, XLSX download, and PDF print generation. Horizontal page-overflow checks passed at 1920, 1440, 1366, 1280, 1024, 768, and 390 px. Print preview/PDF were generated from Chromium.

| Authenticated endpoint | Population | Cold | Warm p50 | Warm p95 | Warm max |
|---|---|---:|---:|---:|---:|
| Sales analysis | 30 matching of 70 fixture invoices | 335.6 ms | 24.2 ms | 40.8 ms | 50.9 ms |
| Stock availability | 8 fixture positions | 116.7 ms | 23.1 ms | 25.7 ms | 26.5 ms |
| Historical activity | 3 fixture documents | 92.5 ms | 18.3 ms | 33.3 ms | 52.0 ms |

R1-A authenticated HTTP samples used a test-only permission principal and a connection forced read-only by PostgreSQL session configuration; the app host ran the real authorization/controller/service pipeline against `pharmacore_dev`. At 30 sequential requests per endpoint, separating first-call cold latency from 29 warm requests: Sales grouped cold 2,279.2 ms / warm p50 14.9 ms / p95 53.0 ms / max 105.0 ms; Inventory grouped cold 428.0 ms / warm p50 140.3 ms / p95 161.5 ms / max 190.0 ms; Historical grouped cold 222.3 ms / warm p50 80.0 ms / p95 111.8 ms / max 116.6 ms. Eight concurrent stock-group HTTP requests completed in 466.1 ms total (per-request p50 446.1 ms / p95 460.6 ms).

Each grouped endpoint has 30 HTTP samples at concurrency 1 (first sample reported separately above). `pharmacore_dev` has no operational sales in the tested 30-day window, so the first Sales HTTP sample includes runtime/JIT startup and is not representative of steady-state. These results do not establish performance at growth-scale volumes. No simultaneous POS or inventory write workload was run.

### Populated browser screenshots

All screenshots contain synthetic data from the disposable report fixture, not pharmacy records.

![Reports Center populated at desktop width](evidence/2026-12-17/reports-center-1440.png)

![Sales Analysis populated at desktop width](evidence/2026-12-17/sales-analysis-1440.png)

![Stock Availability populated at desktop width](evidence/2026-12-17/stock-availability-1440.png)

![Historical Sales Activity at desktop width](evidence/2026-12-17/historical-sales-1440.png)

![Sales Analysis print preview](evidence/2026-12-17/sales-analysis-print-preview.png)

![Sales Analysis grouped print preview](evidence/2026-12-17/sales-analysis-grouped-print-preview.png)

![Stock Availability grouped print preview](evidence/2026-12-17/stock-availability-grouped-print-preview.png)

![Historical Sales grouped print preview](evidence/2026-12-17/historical-sales-grouped-print-preview.png)

![Stock Availability at mobile width](evidence/2026-12-17/stock-availability-390.png)

## Verification run

- `dotnet build backend/src/PharmaCore.Api/PharmaCore.Api.csproj -c Release --no-restore -p:UseAppHost=false` — passed, 0 warnings/errors before final frontend-only refinement.
- `dotnet test ... --filter ReportRegistryTests|ReportWorkbookBuilderTests|ReportsBrowserFixtureSeedTests|ReportsCustomerRedactionTests` — passed, 5 tests; PostgreSQL fixture tests used the named isolated database.
- `ReportsReadOnlyDatabaseVerificationTests` — passed against verified local `pharmacore_dev`; read-only transaction, no fixture writes. Includes six Sales and four Stock dimensions, historical groups, expandable details, full-result/page reconciliation, and EXPLAIN plans.
- `ReportsGroupedHttpPerformanceTests` — passed against `pharmacore_dev` through the HTTP, controller, authorization and PostgreSQL query pipeline. Uses a test-only permission principal and PostgreSQL-enforced read-only connections; a restricted principal received 403 for customer grouping.
- `npm run typecheck`, `npm run lint`, `npm run test -- --run` — passed (99 frontend tests before the last column/print UI refinement; typecheck/lint rerun after it).
- Authenticated Playwright real-browser populated workflow — passed; PDF print and XLSX ZIP output were checked.
- Authenticated HTTP performance workflow — passed with the measurements above.

## Earlier R1 follow-up record

### Verified follow-up changes (2026-12-17)

- Sales comparison now labels invoice-count and invoice-value changes separately and uses the corresponding API percentages. The trend chart now has a definite plot height and a server-provided peak value axis; the existing populated screenshot showed the prior percentage-height defect.
- Inventory exact rational quantities display as exact mixed quantities when applicable (for example, `103/8` as `12 7/8`) while retaining numerator and denominator in the detail title.
- Per-user default column selections are persisted separately from named saved views. The API validates report and column permissions on write and filters unavailable columns on read.
- Report headers no longer show the raw configured timezone identifier.
- Populated screenshots below were refreshed during the R1-B browser run.

Follow-up verification:

- API Release build — passed, zero warnings/errors.
- Focused report registry and workbook integration tests — passed, 3 tests.
- Frontend typecheck, lint, and tests — passed, 101 tests.
- The prior R1 verification entry noted a missing explicit connection in that session. This is superseded by the R1-A read-only database test below, which passed without printing credentials or writing to the database.

## R1-A delivery (2026-12-17)

- Added operational Sales, Inventory and historical Sales grouped read APIs with server-side filtering, aggregation, group pagination and expansion. LegacyImport exposes its own migration evidence summary contract; Reports only maps the owned facts into presentation DTOs.
- Customer/store/employee group headers and details reconcile to invoice/line populations; payment allocations remain their own grain. Previous-period comparison reports count and amount changes independently for invoices, lines and payment allocations.
- Stock grouping preserves unit boundaries. Mixed-unit groups have no aggregate quantity and set `hasMixedUnits`; separate physical and sellable counts/quantities prevent expiry/store/status from being conflated.
- `pharmacore_dev` remained query-only: the integration test verified `transaction_read_only=on`, executed report/group/detail queries and rolled back. Source counts and operational counts above were read from the actual database.
- Read-only PostgreSQL plans used `EXPLAIN (ANALYZE, BUFFERS)`. The stock grouping over 9,691 positions / 3,778 groups took 14.8 ms with 1,435 shared buffer hits. The historical one-day customer grouping scanned 25,839 headers in 22.0 ms (15,059 shared buffer hits/reads) and used the existing indexed line-document lookup. Operational sales for the measured 30-day window are zero, so their plan is intentionally reported as a no-row baseline.
- R1-A API contract reference: [grouped reporting API handoff](R1A_FRONTEND_HANDOFF.md); R1-B UI delivery is complete as recorded above.

R1 overall is not complete until these separate requirements are closed:

1. Direct authenticated forbidden-response coverage for every sensitive report/filter/export endpoint and restricted employee browser scenarios. Current tests cover owner flows and restricted Sales customer grouping; the full endpoint/browser matrix remains open.
2. Report queries under concurrent POS/inventory writes and a larger representative growth dataset with actual query plans.
3. Cost foundation required by R0: purchase unit cost and packaging are retained on draft/operational purchase lines, but immutable receipt-layer cost capture, deterministic cost release, residual allocation under concurrency, and original-cost return restoration do not yet exist. Therefore COGS, valuation, turnover and profitability remain unavailable; legacy opening-stock costs remain unknown.

Do not claim R1 complete or production-scale performance until the above work and reconciliation is verified.

## R1-B final UX and output correction (2026-12-17)

- Consolidated all three report filters into the shared toolbar. Search has a full-width phone row, date presets remain compact, secondary filters collapse on phones, and column/saved-view actions live in a compact menu that closes after applying changes. Historical source, store, customer, actor and grouping filters now use the same shared toolbar instead of a separate page row.
- Sales Analysis always renders accessible invoice cards on phones, independent of saved desktop columns; invoice number, commercial total, date, store, permitted customer, line count and invoice navigation remain visible. The populated 30-of-70 fixture case was verified at 390px, including pagination and the records on the current page.
- Stock availability now returns Inventory-owned `sellable` and `nonSellableReason` values per row plus a filtered sellable-position count. The report applies the POS identity rules, including active store, modern provenance, valid expiry and supported batch evidence; physical and sellable balances remain separately labeled and exact rational quantities remain text. The fixture verifies expired physical stock is not sellable. This corrected a confirmed grouped-report discrepancy: legacy opening evidence had been counted as sellable even though POS excludes non-modern inventory. No R1-C costing work was added.
- Print output isolates the report document from the application shell, removes sorting controls, uses Arabic labels and report-specific print widths, and uses compact A4 landscape rows. Actual Chromium PDFs were rendered and each page visually inspected; Sales Analysis has 2 pages with a repeated table heading, Stock Availability 1 page, and Historical Sales 1 page. Grouped PDFs for all three reports are also included.
- Reports Center favorites and recent history are compact rather than oversized single-item panels. Regression coverage checks responsive overflow at 1920, 1440, 1366, 1280, 1024, 768 and 390px, visibility of sales cards, saved-column/view behavior, collapsible history filters, expired-stock sellability, grouped results, and generated multi-page PDF output.

Final evidence artifacts in `evidence/2026-12-17/` include refreshed desktop/mobile/grouped screenshots and six actual PDFs: `sales-analysis.pdf` (2 pages), `sales-analysis-grouped.pdf`, `stock-availability.pdf`, `stock-availability-grouped.pdf`, `historical-sales.pdf`, and `historical-sales-grouped.pdf`. The authenticated run used synthetic fixtures only on `pharmacore_test_reports_20261216`; no operational development or pharmacy data was used or modified.

Final correction verification:

- `dotnet build backend/src/PharmaCore.Api/PharmaCore.Api.csproj -c Release --no-restore -p:UseAppHost=false` — passed with 0 warnings and 0 errors.
- `dotnet test backend/tests/PharmaCore.IntegrationTests/PharmaCore.IntegrationTests.csproj -c Release --no-restore --filter FullyQualifiedName~ReportsBrowserFixtureSeedTests` — passed, 2 PostgreSQL tests on `pharmacore_test_reports_20261216`.
- `npm run typecheck`, `npm run lint`, `npm run test -- --run` — passed; 105 frontend tests.
- `npm run build` — passed; Vite transformed 1,945 modules and emitted route-level report chunks (Sales Analysis 21.03 kB, Stock Availability 18.56 kB, Historical Sales 19.36 kB); no oversized-chunk warning.
- `npm run test:e2e:real -- reports-real.spec.ts` — passed in authenticated Chromium against the isolated PostgreSQL fixture. It verified saved-view/column behavior, expandable groups, all three reports, mobile navigation/results, seven viewport widths, and actual PDF generation. `pdfinfo` confirmed the page counts above; every generated page was inspected.
- `git diff --check` — passed.

The remaining R1-C cost layer, concurrent write verification and growth-scale load campaign remain outside this R1-B correction and are still open as listed above.

## R1-C costing foundation follow-up (2026-12-18)

See [R1-C costing implementation status](R1C_COSTING_IMPLEMENTATION_STATUS.md) for the selected receipt-layer policy, changes, migrations, verification, and remaining acceptance gates. The Inventory cost-layer foundation, posting hooks, limited permissioned cost summary, authenticated dashboard verification, evidence-backed opening-cost review/approval, and explicit adjustment loss classification are implemented. R1-C remains open: full valuation/COGS/profit/loss reports, acquisition-cost allocation, consumed unknown-cost corrections, bulk file preview/import, and the complete PostgreSQL reconciliation/concurrency acceptance matrix are not complete. R1-D load/concurrency and overall R1 acceptance remain separate.




