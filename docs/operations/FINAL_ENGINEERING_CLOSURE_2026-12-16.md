# Engineering closure — 2026-12-16

This record closes the local development and release-engineering work that can be verified in the current environment. It is not production acceptance or a production cutover.

## Development database and recovery

- Target: local PostgreSQL 17 database `pharmacore_dev`; database identity was read from the local development configuration and confirmed before changes.
- Applied the pending migration `20261216115639_CatalogSearchIndexes`; no reset or recreation was performed. Five catalog search indexes were verified. Existing application migration history contains 44 entries.
- Pre-migration protected dump: `D:\PharmaCoreProtectedBackups\pharmacore_dev_pre_catalog_indexes_20261216_180518.dump`, 127,368,155 bytes, SHA-256 `AB952FC8ADA12838EE3C3F5729ED51E737889053C67FB169FE80A4FF980E8DDD`.
- Post-migration protected dump: `D:\PharmaCoreProtectedBackups\pharmacore_dev_post_catalog_indexes_20261216_180723.dump`, 127,370,646 bytes, SHA-256 `62734CDAD90709E4220AAEDD690BF8D6D9A805D6EB6BDB9B9CA10CD88772D6C0`; dump took 12.1 s. `pg_restore --list` passed.
- Isolated restore drill: `pharmacore_rc_restore_20261216_180723`, restore took 34.8 s. It was a separate database, never restored over the active development database. Migration state and representative counts matched: products 33,551; identifiers 86,743; stores 2; stock identities and balances 9,691 each; stock movements 0; customers 25; suppliers 161; historical sales 25,839; historical purchases 814; legacy financial evidence 26,904.
- Catalog search indexes were present after restore. PostgreSQL health returned 200. The unauthenticated identity endpoint returned 401, as expected. Successful interactive owner sign-in against the restored copy was not verified because the owner's permanent credential is not available to this rehearsal.
- A report-verification integration test ran with `transaction_read_only=on` and asserted the database name before reading. It confirmed stock availability buckets, accounts and movements, customer/supplier balances, and historical evidence counts; no writes were made.
- No original legacy backup or legacy database was changed.

## Read performance

Read timings below are local PostgreSQL 17/Npgsql measurements against imported `pharmacore_dev` data, with 30 repeated executions per query in a warm server-cache session. They measure the database query path, not end-to-end HTTP latency. Cold OS/server cache was not forcibly cleared because doing so would disrupt the active development server; no cold-cache claim is made.

| Query/workload | p50 ms | p95 ms | max ms | Samples |
| --- | ---: | ---: | ---: | ---: |
| Exact POS identifier | 0.33 | 1.05 | 8.28 | 30 |
| Arabic substring catalog lookup | 0.53 | 0.88 | 3.74 | 30 |
| POS search count | 1.88 | 2.99 | 3.20 | 30 |
| POS paged identifiers | 2.09 | 3.07 | 3.25 | 30 |
| Inventory product/store availability | 0.36 | 0.81 | 1.43 | 30 |
| Purchase supplier picker | 0.49 | 1.25 | 5.45 | 30 |
| Customer statement query | 0.18 | 0.37 | 3.44 | 30 |
| Supplier statement query | 0.16 | 0.41 | 4.06 | 30 |
| Financial account movement query | 0.16 | 0.69 | 4.49 | 30 |
| Reports aggregate query | 1.26 | 2.18 | 8.68 | 30 |
| Unified refresh status query | 0.17 | 0.39 | 3.74 | 30 |

`EXPLAIN (ANALYZE, BUFFERS)` confirmed the exact identifier B-tree, catalog GIN indexes, legacy-source B-tree, and inventory product/store and balance indexes were selected. The representative POS/catalog and stock plans showed zero shared read blocks in the warm session; availability server execution was 0.093 ms. No query/index rewrite was justified by these plans.

Concurrent read load used `pgbench`, 8 clients, 4 threads, 15 seconds, SELECT-only Arabic search, 159,296 samples, zero failures: average 0.741 ms (10,707 transactions/s), p50 0.714 ms, p95 0.967 ms, max 27.287 ms. Logs are under `D:\PharmaCoreProtectedBackups`.

Synthetic POS acceptance used only `pharmacore_test_rc_metrics_20261216`. A 2,000-product / 50-result search (20 samples) measured p50 27 ms, p95 39 ms, max 43 ms. A 100-line checkout measured p50 204 ms, p95 859 ms, max 859 ms; a five-batch 100-distinct-line checkout measured p50 194 ms, p95 246 ms, max 246 ms, without serialization failures. A prior suite reported one 16.14-second page outlier. The instrumented rerun did not reproduce it; on rerun the longest individual EF command was about 38 ms. Treat the earlier latency as an unreproduced host/request scheduling outlier and monitor it; root cause is not proven.

## Frontend and test closure

- Route-level `React.lazy` splitting covers 47 page components. Local production build reduced the initial JS chunk from 1,106.56 kB (284.4 kB gzip) to 420.25 kB (132.63 kB gzip), removing Vite's 500 kB warning. Largest individual page chunk was 92.88 kB.
- Typecheck, lint, and Vitest passed: 15 files, 92 tests. Chromium was installed for Playwright. A stale supplier test expected a status in the table after the UI had moved it next to the invoice title; the locator was corrected. The full mocked Chromium E2E rerun passed 24/24.
- Backend build passed with 0 warnings/errors. Backend unit tests passed 6/6. Focused `SalesPosAcceptanceTests` passed 25/25 against `pharmacore_test_rc_metrics_20261216` (PostgreSQL 17).
- The LocalDB-backed legacy-product promotion rehearsal was started against a generated sanitized fixture and an isolated `pharmacore_test_*` database. It does not read or modify the original backup. After 18 minutes it remained blocked without test progress or an active PostgreSQL/SQL Server request and was stopped; this specific real-browser promotion check is unresolved. The app was separately started from the Release artifact against the isolated restored database and health/auth challenge were verified.
- POS test diagnostics now record request percentiles and the maximum EF command duration so future outliers can be separated into app and query time.

## Release and operations

Release scripts under `scripts/release/` provide a staged clean `npm ci`/build, .NET Release publish, migration invocation with injected secret configuration, PostCutover startup with manifest/hash validation, HTTPS health check, ACL-restricted PostgreSQL backup and isolated restore. Output and backup paths must be outside the repository; restore accepts only a new `pharmacore_restore_*` or `pharmacore_test_*` database and refuses an existing target. Backup script rehearsal passed: 127,370,646 bytes, SHA-256 `0BE5ED2B28CAB3EC8C8DF61D981AA4C6AB7A9F94AE58CD612E096BD9C4990528`, 12.1 s, archive list verified, ACL restricted. Restore script `-WhatIf` validated target/archive safeguards. Release artifact rehearsal passed: 197 files; clean frontend install, audit (0 vulnerabilities), typecheck, lint, 92 unit tests, and build passed; .NET Release build/publish had 0 warnings/errors. The packaged API started from the artifact against the isolated restored PostgreSQL database in Production/PostCutover mode; health returned 200 and unauthenticated `/api/auth/me` returned expected 401. Artifact startup verifies the API assembly against its SHA-256 manifest.

The targeted `dotnet format --verify-no-changes` check reported existing charset/import-order/whitespace findings throughout `SalesPosAcceptanceTests.cs`, including lines outside the focused diagnostics change. These were not bulk-reformatted because that would create a broad formatting-only diff mixed into a performance-test change; `git diff --check`, .NET build, TypeScript, ESLint, and frontend tests are the scoped quality gates. A dedicated repository-wide formatting cleanup remains follow-up work.

Production readiness remains unclaimed. External acceptance is still needed for owner login/permissions, pharmacy-specific financial opening decisions, live hardware (printer/scanner), production domains/credentials/infrastructure, and operational recovery targets. Historical financial evidence remains preserved and review-only; this closure does not post balances or cut over operations.

