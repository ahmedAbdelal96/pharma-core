# R2 Financial Management — Final Closure

Updated: 2026-12-21

**Status: R2 COMPLETE — READY FOR R3 EMPLOYEES & PAYROLL.** This closure covers the R2 financial operations and compatibility gates. Historical R1/C costing acceptance remains a separate boundary.

R3 monthly salaries are now implemented in Employees and post through this module's existing `SALARIES` expense category and immutable movement contracts. See [R3 implementation status](../employees/R3_IMPLEMENTATION_STATUS.md) for the separate acceptance record.

## Delivered financial contracts and workflows

- CashFinancial owns typed accounts and immutable movements, classified expense and other-income documents, posting/reversal, internal transfers, owner contributions/withdrawals, customer collections, supplier settlements, and cashier shift open/close/review/handover.
- Sales persists exact discount and accepted-price snapshots, payment-fee policy/tender snapshots, and return allocation against original saved commercial values. Purchase receipt settlements post through the owning purchase/finance workflows.
- Account statements and financial reports use authorized server-side scopes and exact amounts. They separate operating income/expenses, owner capital, internal transfers, collections, supplier payments, payment fees, discounts/overrides, and reversals. Period totals use persisted pharmacy business dates. Owner-capital rows and aggregates are excluded for unauthorized users.
- Financial Activity, categories, account statements, cashier shifts, payment fees, owner capital, and sales discount/override reports use shared report filters, pagination, full-filter totals, saved views, exports and printing where supported.
- `FinancialDocumentsPage` initializes business-date state when opened. A4 print isolation and long Arabic content wrapping are corrected.
- Historical customer/vendor financial rows remain evidence. They do not post operational balances, payments, or movements.

## Final acceptance matrix

| Gate | Result and evidence |
|---|---|
| R2 schema | Five additive migrations applied after a protected backup. The database now reports 58 migrations, including `20261221094802_R2LegacyBackupSetIdentity`. EF reports no pending model changes. |
| Real source chronology and compatibility | The full two-position real-backup regression passed 1/1 on an isolated PostgreSQL test database. Position 1 and position 2 were separately restored to read-only LocalDB databases. It imported/replayed the older snapshot, created modern finance/sales/return/shift activity through services, imported/replayed the newer snapshot, tested conflict recovery, and restarted the application. Initial older/newer refresh durations were 148.9s/224.7s. Replays completed in 3.6s/3.9s. |
| Source counts | Position 1: `Gedo_Financial` 25,857, sales headers 24,648, sales lines 39,739, return headers 1,182, return lines 1,386. Position 2: 25,866, 24,656, 39,747, 1,183 and 1,388. Counts came from SQL `COUNT(*)`. |
| Modern-data preservation | The regression compared modern document, movement, account configuration, fee/discount, shift/reconciliation, inventory identity, exact-quantity and opening-baseline fingerprints before/after refresh. Modern effects remained unchanged. The valid source-owned change to an untouched legacy balance was accepted, while baselines with modern movements became `Discrepant` and retained their immutable quantities/snapshot IDs. |
| Duplicate and replay protection | Replays created no duplicate source mappings or historical documents. Final isolated run contained two legacy refresh runs for the two source positions, 9 modern account movements, one modern sale, one return, one cashier shift and one reconciliation. Historical documents did not post modern stock or cash effects. |
| Operational regression | Full backend run: 112 integration tests passed, 7 guarded tests skipped, 10 unit tests passed. Guarded PostgreSQL/report tests were then run separately and passed 6/6. Real-backup regression passed separately 1/1. |
| Browser workflows | Real Chromium verified financial and legacy-history screens, expense post/reversal on desktop and mobile, classified other-income posting, account-to-account transfer, customer collection across two receivables, Arabic A4 financial reports, and restricted inventory/purchasing/finance roles including denied report endpoints. Tests provision their own store and drawer against an isolated database. |
| Broader browser suite | The 53-test real-stack sweep completed with 37 passed, 7 failed, 1 skipped, and 8 not run. R2 expense, print, and role tests passed in that sweep. Remaining failures are tracked below and are not counted as R2 acceptance evidence. |
| Frontend | Clean staged `npm ci`, typecheck, lint, Vitest 20 files/111 tests, npm audit and production build all passed. Audit reported zero vulnerabilities. The initial JS bundle is 435.26 kB (135.82 kB gzip); report and operations routes remain split. |
| Architecture and migration checks | `scripts/check-architecture.ps1`, `git diff --check`, and EF pending-model check passed. |

## Protected database and backup reconciliation

- A pre-migration archive was created at `D:\PharmaCoreProtectedBackups\pharmacore_dev_pre_r2_final_20261221\pharmacore_dev_20261221_125220.dump`. Size 128,335,140 bytes, SHA-256 `1A5DF75A1F10CC22C403C22A74A8A4094C279244B317BD23574A30F8E15E6CC7`. Its `pg_restore` directory listing was valid.
- Restoring to a new `pharmacore_restore_r2_closure_20261221` database took 43.4s. Forward migrations were applied only to this restored database and to `pharmacore_dev`; the active development database was never reset.
- Read-only `pharmacore_dev` reconciliation: 33,551 products, 9,691 stock balances, 25,839 historical sales headers and 41,135 lines, 814 purchase documents and 13,616 lines, 26,904 historical financial evidence rows, 29,114 financial-evidence links, and 33,551 product mappings. It retains 9,692 opening-stock source snapshots. The current financial foundation has 1 system account, 0 operational financial documents and 0 account movements. No synthetic QA sales, returns or financial documents were introduced.
- Restored database counts matched for products (33,551), stock balances (9,691), sales evidence (25,839), purchase evidence (814) and financial evidence (26,904). API health returned 200 and anonymous identity returned the expected 401 against the restore.
- Original legacy backup SHA-256 before and after LocalDB verification: `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358`.

## Performance evidence

`profile-pharmacore-dev-reads.ps1 -Samples 30 -Explain` ran read-only against imported data. These are sequential SQL timings, separately reporting first sample and warm samples, not authenticated HTTP timings. Warm p50/p95/max in milliseconds were: exact identifier 0.46/1.09/13.74; POS search 2.12/3.84/6.20; paged POS identifiers 2.27/3.49/7.03; inventory availability 0.64/1.06/2.94; customer statement 0.19/0.60/6.62; supplier statement 0.20/0.61/8.17; financial movements 0.27/0.61/14.33; operational report aggregate 2.00/2.97/25.45; legacy refresh status 0.32/0.60/10.87. PostgreSQL plans used the existing identifier/trigram and stock indexes. First-sample outliers were recorded independently and were not used as warm percentiles.

The existing authenticated report fixture measurements are recorded in the dated R1 status and are not directly comparable with these SQL-only measurements. No unrelated performance rewrites were made.

## R1/R2 regression closure — 2026-12-21

- The original 53-test browser sweep is closed. Its 7 failures and 1 skipped test were reviewed, and the 8 then-unexecuted cases were included in the current 56-test inventory. The new cashier-shift workflow accounts for the increase from 53 to 56. Final authenticated Chromium run: **56 passed, 0 failed, 0 skipped, 0 not run** in 12.8 minutes, on newly created `pharmacore_test_r1c_e2e_20261221_171652_f615c0` with all 58 migrations and disposable-owner permissions provisioned.
- Coverage includes cashier shift open/close/handover and discrepancy review, POS cash/credit/wallet/mixed checkout and return, customer collections, supplier payments/receipts/returns, stock/transfer/write-off, cost review/valuation, reports, print/export, restricted roles, and LegacyImport. The shift discrepancy remains an observation and created no account movement.
- Root corrections: inventory cost review now seeds/uses its own verified store and stock baseline; inventory-loss verification posts and reads its own shortage movement; LegacyImport acceptance uses the byte-verified sanitized source copy; real-stack specs seed their own rows and scope assertions to their own IDs; supplier transfer acceptance selects its own same-store destination; credit tender state is read from the latest checkout callback when F9 is pressed immediately after selection.
- Playwright uses a production-built SPA and a small same-origin static/API test server (`frontend/scripts/real-e2e-server.mjs`). The Vite development/HMR server had failed to serve a lazy route during the original long sweep; the static server remained stable through the 64-request reporting concurrency check and full browser campaign.
- Isolated source copy used for upload: `sanitized-isolated-source-copy-16caeab5760c4634bf5695069db272a9.bak`, outside the repository, SHA-256 `5CFA5FE0098BA9989CBD9FD4A951F6A3B92B102B24DDB50F9A53A75E25F82237`. It was copied and hash-verified; the source file was not modified.
- Final read-only development reconciliation returned 58 migrations, 33,551 products, 9,691 stock balances, 25,839 historical sale headers / 41,135 lines, 814 purchase headers / 13,616 lines, 26,904 financial evidence rows / 29,114 links, 33,551 product mappings, and 9,692 opening-stock source snapshots. `pharmacore_dev` retains 1 system financial account, 0 financial documents, and 0 account movements.
- Frontend build, TypeScript typecheck, ESLint, focused inventory (12/12), focused LegacyImport, credit, transfer and reporting HTTP checks passed. The final full 56-test real-stack run is the browser acceptance record; no backend application source or schema was changed in this closure.

For the like-for-like HTTP harness comparison, the dated R1 baseline recorded sales 24.2/40.8ms, stock 23.1/25.7ms, and historical activity 18.3/33.3ms p50/p95. The final isolated HTTP campaign measured 30 sequential requests per report at sales 18.5/26.3ms, stock 25.5/31.9ms, and historical activity 14.6/16.9ms p50/p95 (maxima 43.7/32.5/20.3ms). At concurrency 8, sales returned 64/64 requests without errors at 35.7/82.0/227.0ms p50/p95/max and 107.1 requests/second. This harness database had 7 stock results and no sales/history rows, so these values verify service overhead and are not a claim about a high-volume HTTP workload. The imported-data SQL profile above is the real-data performance evidence.

## Print and release evidence

- Inspected financial A4 PDFs are in `evidence/2026-12-21/R2-financial-activity-a4.pdf` and `evidence/2026-12-21/R2-financial-categories-a4.pdf`. They use isolated report content and preserve Arabic labels, totals and page sizing.
- The release rehearsal passed in `D:\PharmaCoreRelease_R2_Final_20261221`: Release API build/publish had zero warnings/errors; staged `npm ci`, typecheck, lint, 111 Vitest tests, audit (0 vulnerabilities) and web build succeeded. This was a local isolated build rehearsal, not a production deployment or cutover.

## Original browser sweep baseline (superseded)

The initial 53-test sweep recorded the HTTP 500/cost-review, empty loss fixture, missing LegacyImport backup, cross-spec fixture dependencies, and cashier-shift coverage gaps. These items were closed and verified by the 2026-12-21 regression closure above; that final 56-test run supersedes the original incomplete result.

The financial operations menu no longer offers direct unclassified expense/other-income movements. Classified documents are the supported workflow for those operations. Focused Chromium runs verified expense posting and reversal, category-backed other-income posting, an internal transfer, customer collection across two receivables, supplier settlement after a completed purchase receipt, and cash/card/InstaPay sale and return flows. The sales POS suite passed 11/11. The supplier and purchase suite passed its nine non-navigation journeys, then its corrected navigation journey passed 1/1. Restricted roles, Arabic report print output, and desktop/mobile expense views also passed against isolated PostgreSQL. Test setup creates its own store/account where required.

There is no R2 financial balance decision inferred from ambiguous `Gedo_Financial` codes. Those rows remain historical evidence until an owner-approved mapping supports a future opening balance. The local operational cash drawer remains configuration-driven because the source did not establish a verified modern drawer balance.

No production infrastructure, domain, credentials, production cutover or R3/R4 scope was introduced.
