# PharmaCore R1 Reporting Foundation — Implementation Status

> Archived baseline report. See [the 2026-12-17 implementation status](R1_IMPLEMENTATION_STATUS_2026-12-17.md) for the current results and remaining gaps.

**Date:** 2026-12-16  
**Baseline:** `1235bf806884676092c8957ec4a38035e4ca0919`  
**Status:** Initial reporting slice delivered; R1 acceptance remains open.

## Delivered

- Static typed registry with three implemented definitions, filtered by each definition's full required permission set.
- Composed all-of report and export authorization; export actions audit report metadata.
- Three Arabic RTL workspaces: posted sales analysis, stock availability, and separately labeled historical sales activity with legacy cashier/record-entry attribution and explicit employee-link state.
- Server paging, bounded search, full-filter totals, stable sort tie-breaks, pharmacy business dates, cancellation, read-only repeatable-read snapshots, and capped CSV exports.
- Stock report filters by active store, stock state, and an inclusive future expiry window; exact quantities remain strings/rationals with their unit.
- Shared workspace date/search/print controls and report center favorites/recents. Favorites and recents are browser-local convenience only.

## Verification

`pharmacore_dev` was queried through a PostgreSQL `READ ONLY` transaction that asserted the connected database identity. It was rolled back. No fixture data was added, and existing rows were not changed.

| Read-only source result | Observed |
|---|---:|
| Posted modern sales | 0 |
| Stock positions | 9,691 |
| Available / established-zero positions | 3,385 / 6,306 |
| Historical sale and return headers / lines | 25,839 / 41,135 |
| Historical headers with matched product lines | 41,135 / 41,135 |
| Historical financial evidence still requiring review | 26,904 |

The read-only service benchmark ran 30 sequential samples per report after an unmeasured warm-up request on the actual imported development dataset. It measures in-process application service time (EF queries plus mapping), not HTTP middleware or cold-start latency.

| Report service | p50 | p95 | Maximum |
|---|---:|---:|---:|
| Sales analysis (empty modern sales population) | 2.7 ms | 4.2 ms | 5.9 ms |
| Stock availability (9,691 positions) | 61.3 ms | 88.7 ms | 91.2 ms |
| Historical sales activity (25,839 headers / 41,135 lines) | 115.8 ms | 138.2 ms | 138.5 ms |

An earlier 12-sample diagnostic showed historical activity p50 330.0 ms and max 574.6 ms. The cause was repeated full filtered line-count queries. The implementation now computes total and mapped line counts in one grouped query; the latest 30-sample run showed 115.8 ms p50 and 138.5 ms max. These timings are local development observations, not production or concurrency guarantees.

`EXPLAIN (ANALYZE, BUFFERS)` against `pharmacore_dev` found the stock page projection at 12.8 ms with 7,055 shared buffer hits. A historical header-list query proxy used a sequential scan of 25,839 headers and a top-N sort; its cold plan took 64.2 ms with 13,344 shared buffer reads. These source populations are modest; no index was added based on this single plan. Recheck plans if those tables grow materially.

The actual Chromium workflow passed against a newly created `pharmacore_test_reports_20261216` database with a dedicated disposable OWNER bootstrapped through the repository mechanism. It opened all three pages, exercised CSV export and the 30-day expiry request, and checked horizontal overflow at 1440, 1024, 768 and 390 px. Screenshots were visually inspected:

- [Reports Center at 1440 px](../../../frontend/test-results/reports-real-real-Chromium-41ebd-orting-reference-workspaces-chromium/reports-center-1440.png)
- [Sales analysis at 1440 px](../../../frontend/test-results/reports-real-real-Chromium-41ebd-orting-reference-workspaces-chromium/sales-analysis-1440.png)
- [Stock availability at 1440 px](../../../frontend/test-results/reports-real-real-Chromium-41ebd-orting-reference-workspaces-chromium/stock-availability-1440.png)
- [Historical activity at 390 px](../../../frontend/test-results/reports-real-real-Chromium-41ebd-orting-reference-workspaces-chromium/historical-sales-390.png)

The isolated browser database was intentionally not populated with pharmacy data. Browser screenshots therefore verify empty-state layout and actual request/permission wiring; they do not verify display of actual development records. The PostgreSQL service integration test separately verified real imported read data without modifying it.

## Remaining R1 acceptance gaps

- Implement and test server-owned user preferences, named saved views, version validation, and restore behavior. Current favorites/recents are localStorage only.
- Add shared result metadata/coverage, grouping/subtotals, comparison periods, and grouped Sales Analysis. Current Sales Analysis is a paged invoice list and returns no daily grouping series.
- Replace remaining direct cross-module reporting queries incrementally with small typed source-domain read contracts.
- Implement genuine `.xlsx` export and a branded/repeating-header print layout; current output is CSV plus browser print.
- Add fully populated operational browser scenarios, restricted-user/employee browser coverage, concurrent reader/operational load measurements, and HTTP-level p50/p95/max measurements.
- Validate display with realistic imported rows in a safe browser environment. No real pharmacy records were copied into the test database.

Until these are closed, do not claim that R1 is complete or that report performance targets are met.

## Commands and results

- `dotnet build backend/src/PharmaCore.Api/PharmaCore.Api.csproj --no-restore -p:UseAppHost=false -p:OutputPath=.artifacts/r1-build/` — PASS, 0 warnings/errors.
- Focused `ReportRegistryTests` and `ReportsReadOnlyDatabaseVerificationTests` — PASS (2 tests); real database test was read-only.
- `npm run typecheck`, `npm run lint`, `npm run test -- --run` — PASS (16 files / 99 tests), `npm run build` — PASS.
- Real Chromium report workflow — PASS (1 test, disposable PostgreSQL database). The API test host used an isolated output directory because the user's already-running development API held the default apphost file open.
- `scripts/check-architecture.ps1` — PASS.
