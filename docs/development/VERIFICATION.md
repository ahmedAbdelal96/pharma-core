# PharmaCore verification record

This file is intentionally evidence-based. Update it only with commands that were actually run and their observed result.

## Baseline

- .NET SDK: 10.0.402
- Node.js: 24.15.0
- PostgreSQL services detected locally: 17 and 18
- `psql` is not on PATH; PostgreSQL binaries are installed under `C:\Program Files\PostgreSQL\<version>\bin`.

## Full-system integration hardening — 2026-12-16

- **Scope/correction:** Standardized pharmacy business-day behavior on the server-configured `Africa/Cairo` calendar for reports, expiry eligibility, stock operations, and purchase returns; exposed the business date/timezone to the web client. Removed a frontend module import cycle, replaced unsafe System Settings HTML preview rendering with React-rendered preview content, and improved large-catalog search with separate unioned search branches and PostgreSQL trigram indexes. Forward migration `20261216115639_CatalogSearchIndexes` was applied to disposable test databases only.
- **Real-data boundary:** `pharmacore_dev` was accessed read-only. The read-only report verification observed 33,551 catalog products (26,153 active, 7,398 draft), 9,691 stock identities/balances (3,385 available and 6,306 zero), 625 expired and 168 near-expiry positions, no modern sales/returns/receipts or cash/account movements, and 26,904 historical financial evidence rows all awaiting review. No migration or synthetic mutation was run against this database; the original legacy backup was not modified.
- **Backend:** Build PASS (0 warnings/errors); unit tests PASS (6); full PostgreSQL integration suite PASS (97, 1 intentional read-only-connection skip) on `pharmacore_test_rc_integration_20261216`. `dotnet ef migrations has-pending-model-changes` PASS. Fresh migrations, including catalog indexes, ran on disposable PostgreSQL 17.
- **Frontend:** Clean `npm ci` from copied lockfile manifests PASS in an ignored isolated directory; strict typecheck, ESLint, Vitest (15 files/92 tests), production build, and `npm audit --audit-level=low` PASS against that exact lockfile dependency tree (0 vulnerabilities). The locked build produced 1,106.56 KB minified JavaScript / 284.40 KB gzip and emitted a Vite bundle-size advisory. In-place `npm ci` was blocked because the already-running local Vite process held the Windows LightningCSS native binary; the project lockfile was not changed.
- **Browser:** Full authenticated Chromium run PASS (46 passed, 1 skipped) against a fresh disposable PostgreSQL 17 database and sanitized LocalDB fixture. It exercised POS recovery/concurrency/payments/returns, product packaging/search, inventory receiving/counts/transfers/reversals, supplier purchasing and partial/full goods receipt, cash operations, reports, settings, and the unified legacy refresh. The one skipped product-promotion rehearsal requires `PHARMACORE_LEGACY_E2E_BACKUP_NAME` and a separate isolated LocalDB source. A separate real-browser employee-role journey PASS (1) created users through Identity, changed temporary passwords in the UI, and verified Inventory Controller, Purchasing, and Finance roles against their actual screens; cashier acceptance is included in the full run.
- **Governance/security:** architecture checks and negative fixtures PASS; final-review and legacy-ownership checks PASS; legacy coverage PASS (113/113 tables classified exactly once); permission catalog PASS (103 unique permissions) and scanner regression PASS (ordinary `.map`/`.error` members ignored while an unknown permission literal is rejected); backend audit PASS (0 errors, 0 warnings); frontend audit PASS (0 errors, 9 UX/formatting heuristics, no errors). NuGet and npm audits report 0 vulnerabilities. `git diff --check` PASS.
- **Measured search evidence:** the prior real-catalog combined substring query measured 1,442 ms cold and about 306 ms warm before adding indexes/query branches. A 33,551-product/86,743-identifier synthetic PostgreSQL plan exercised the GIN trigram branch and union plan at about 18 ms. The migration was intentionally not applied to `pharmacore_dev`, so no post-migration real-database latency claim is made.
- **POS workload benchmark:** focused PostgreSQL integration benchmarks passed on the isolated `pharmacore_test_rc_integration_20261216` database. A 2,000-product catalog page (50 items, 20 samples) measured p50 26 ms / p95 56 ms with 15 SQL commands per request. A representative 100-result search (25 items, 10 samples) measured p50 395 ms / p95 505 ms with 15 commands. Checkout of 100 lines against one product (5 samples) measured p50 154 ms / p95 769 ms; 100 lines across 500 products in five batches measured p50 202 ms / p95 280 ms, with 32 commands per request and no observed deadlock or serialization failure. One separate correctness-page request after the representative search samples took 16.14 seconds; it was excluded from the timed sample and remains a latency outlier to investigate in production-like profiling. These are synthetic test results, not guarantees for live workstations or production data.
- **Formatting note:** repo-wide and changed-C# `dotnet format --verify-no-changes` did not pass; it reports many existing whitespace/import-order findings in dense service files, including files outside this assignment's change set. Formatting was not applied wholesale because doing so would create unrelated broad churn. The compiler, integration suite, and architecture audits pass.
- **Still required before production cutover:** deploy/rehearse the catalog migration in the production-like target; complete owner verification of financial openings and unresolved legacy meanings; configure production secrets/origins, exercise actual printer/scanner hardware, and run a protected backup/restore drill. The bundle advisory and formatter baseline are engineering follow-ups, not evidence of failed runtime behavior.

## Clean local workspace — 2026-12-15

- Workspace is `D:\Web\full-projects\pharma-core`, branch `dev`. `appsettings.Development.json` is local and ignored by Git.
- PostgreSQL 17 service `postgresql-x64-17` is running. The verified `pharmacore_dev` database was recreated at the owner's direction, then all 28 migrations were applied from an empty UTF-8 database.
- The only populated records are the platform installation, 103 permission definitions, 8 built-in roles, 304 role-permission links, and the bootstrapped `owner` account/credential/role/audit/session. Employee, catalog, store, inventory, supplier, customer, purchase, sale, financial, and legacy-staging tables all contain 0 rows. No physical `xmin` columns exist.
- The owner was created through `--bootstrap`; the initial password is random and must be changed at first login. The secret is not stored in this document or repository.
- SQL Server LocalDB 17 (`MSSQLLocalDB`) is running. The LocalDB integration acceptance test uses a sanitized generated fixture and removes its temporary databases/files.
- Backend: restore/build PASS; 4 unit tests PASS; 82 integration tests PASS against a disposable `pharmacore_test_*` PostgreSQL database, including LocalDB acceptance. Architecture checks PASS; backend audit reports 0 errors and 0 warnings. NuGet vulnerability audit reports no vulnerable packages.
- Frontend: clean `npm ci` PASS; npm audit reports 0 vulnerabilities; typecheck, lint, 92 unit tests, and production build PASS.
- Chromium E2E: 24 tests PASS, including responsive mobile navigation. The obsolete mobile-sidebar expectation was replaced with a real top-navigation journey after fixing the mobile dropdown interaction.
- Runtime smoke: API `/health` PASS, Vite frontend HTTP 200, owner login HTTP 200 with forced password change. No legacy backup was read or modified.
- Remaining build note: Vite reports the main JavaScript bundle is about 1 MB minified; production build succeeds.

## Required checks

| Check | Command | Result |
|---|---|---|
| Backend format | `dotnet format backend/PharmaCore.slnx --verify-no-changes --no-restore` | PASS; 0 files modified |
| Backend build | `dotnet build backend/PharmaCore.slnx` | PASS; 0 warnings, 0 errors |
| Backend unit tests | `dotnet test backend/tests/PharmaCore.UnitTests/PharmaCore.UnitTests.csproj` | PASS; 2 passed, 0 failed |
| Backend integration tests | `PHARMACORE_TEST_CONNECTION_STRING=... dotnet test backend/tests/PharmaCore.IntegrationTests/PharmaCore.IntegrationTests.csproj` | PASS; 4 focused tests and 8 total integration tests against isolated UTF-8 PostgreSQL 17 |
| Fresh migration rehearsal | `dotnet ef database update --project backend/src/PharmaCore.Api --connection ...` | PASS; applied the initial, foundation, and compatibility migrations cleanly to an isolated PostgreSQL 17 database |
| Frontend typecheck | `npm --prefix frontend run typecheck` | PASS; 0 errors (strict TypeScript) |
| Frontend lint | `npm --prefix frontend run lint` | PASS; 0 warnings, 0 errors |
| Frontend unit & component tests | `npm --prefix frontend test -- --run` | PASS; 8 test files, 49 tests passed (100%) |
| Frontend production build | `npm --prefix frontend run build` | PASS; built in 9.94s (1694 modules transformed) |
| Playwright E2E browser tests | `npm --prefix frontend run test:e2e` | PASS; 4 tests passed across Desktop, Tablet, and Mobile viewports |
| Architecture governance | `powershell -File scripts/check-architecture.ps1` | PASS; all boundaries and contracts respected |
| Architecture violation rejection | `powershell -File scripts/test-architecture.ps1` | PASS; all deliberate violation fixtures rejected as expected |
| Backend architecture audit | `python .agents/skills/backend-architect/scripts/audit_backend.py .` | PASS; 0 errors, 0 warnings |
| Frontend architecture audit | `python .agents/skills/pharma-frontend-architect/scripts/audit_frontend.py .` | PASS; 0 errors, 0 warnings |

The integration and migration rehearsal checks used an isolated temporary PostgreSQL 17 instance on port 55432. All tests, migrations, and assertions ran against real PostgreSQL. The temporary test cluster was cleanly stopped and removed upon completion. The legacy backup `docs/old_database/stock_backup_2026_11_14_160000.bak` remained completely untouched and untracked.

## Database foundation phase (2026-11-15)

- Isolated LocalDB restore: `PharmaCoreLegacyAnalysis_20261115` from backup set `FILE = 2`; 113 user tables analyzed with metadata and safe aggregates only.
- Legacy source findings: 0 declared foreign keys, 0 user views, 0 user routines, 0 table triggers; verified join evidence and data-quality findings are in `docs/database/`.
- New migrations: `20261115143257_FoundationIdentitySettingsEmployees` and `20261115150742_LegacyIdentityCompatibility`.
- Implemented tables: `pharmacy_profiles`, `user_accounts`, `roles`, `permissions`, `user_roles`, `role_permissions`, and `employees`; existing `platform_installations` migration preserved.
- Clean PostgreSQL 17 rehearsal: PASS against isolated `pharmacore_foundation_clean_20261115` on port 55432.
- Existing-schema upgrade rehearsal: PASS against isolated `pharmacore_foundation_upgrade_20261115` on port 55432.
- Foundation integration tests: PASS; 4 focused tests and 8 total integration tests against isolated UTF-8 PostgreSQL 17 after the compatibility correction.
- Backend unit tests: PASS; 2 tests.
- Backend build/format/architecture checks/backend audit: PASS; see `docs/database/migration-and-test-execution-record.md` for exact commands.
- Frontend checks: NOT RUN; no frontend files or screens were changed in this database phase.

## Corrective assignment record

### Corrected issues

- Platform status now uses the centralized `ProtectedApi` policy. Development permits the technical endpoint for local foundation work; Identity and System Settings use authenticated PostgreSQL-backed session cookies in every environment.
- The obsolete JWT signing-key startup requirement is no longer part of the current session-based architecture.
- Platform installation metadata is read explicitly with a bounded query. Missing or duplicate records are logged server-side and returned as safe `503 ProblemDetails` without database internals.
- Runtime environment reporting now comes from the actual hosting environment; the persisted environment column remains for migration compatibility but is no longer authoritative for runtime status.
- Shared shadcn/ui primitives and the `cn` utility now live under `frontend/src/common/`, matching the approved architecture. The unused pass-through `RouteGuard` was removed.
- Architecture checks now cover controller ownership, Common-to-module dependencies, module private implementation imports, frontend alias and relative private imports, shared UI placement, and circular frontend dependencies.

### Final Foundation Acceptance Hardening

- **Contract Reconciliation**: Reconciled all documentation conflicts across `AGENTS.md`, `PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`, `CANONICAL_MODULE_BLUEPRINT.md`, `.agents/skills/backend-architect/SKILL.md`, and `.agents/skills/pharma-frontend-architect/SKILL.md`. Standardized canonical module structure across frontend and backend.
- **Backend Contract Alignment**: Synchronized `PageRequest` and `PagedResult<T>` with frontend `BackendPageRequest` and `BackendPagedResult<T>` (`page` and `pageSize`, 1-based on transport).
- **Trace ID & Exception Handling**: Updated `GlobalExceptionHandler` to propagate the exact `X-Correlation-ID` header into `ProblemDetails.traceId`, matching structured logs and frontend `ApiError`.
- **Status Truthfulness**: Updated `TopBar` and `PlatformStatusPanel` to accurately distinguish between HTTP 401/403 authentication requirements, HTTP 503 database unavailability, and network connection dropouts. Eliminated fake personas and dead links.
- **Shared UI Primitives**: Hardened `DataTable`, `Pagination`, `Combobox` (with async search and debounce cancellation), `FormField`, `SearchField`, and all overlays (`Dialog`, `Sheet`, `ConfirmDialog`, `DetailDrawer` with strict focus trapping, Escape handling, and scroll lock reference counting).
- **Centralized Design System**: Centralized semantic CSS color tokens (`teal`, `blue`, `green`, `amber`, `red`, `purple`, `slate`) in `index.css` and removed arbitrary ad-hoc hex values across UI primitives.
- **Domain Arithmetic & Dates**: Hardened zero-float arbitrary precision decimal string parsing, EGP currency formatting, box/strip breakdowns, and strict calendar validation with FEFO month-end semantics.
- **Automated Verification**: Expanded Vitest suite to 49 comprehensive unit/component tests, Playwright E2E suite across 3 viewports, and verified fresh migration application on clean PostgreSQL 17.

### Remaining limitations

- The current Identity foundation and the bounded System Settings slice are implemented; first-install still requires the explicit bootstrap command.
- The Platform endpoint is anonymous only in Development through the centralized authorization policy; settings writes require the server-side session and canonical permissions.
- The temporary PostgreSQL test server is local-only and is stopped after verification.

## System Settings correction acceptance (2026-11-22)

- Backend build: PASS; `dotnet build backend/PharmaCore.slnx --no-restore`, 0 warnings and 0 errors.
- Backend unit tests: PASS; 2 passed.
- Backend integration tests: PASS; 21 passed, 0 failed, 0 skipped against an isolated PostgreSQL 18 cluster on port 55432. Coverage includes fresh migrations, validation, authorization, audit assertions, stale-token `409`, and the absence of a physical `xmin` column.
- Fresh migration rehearsal: PASS; all migrations, including `20261122090612_SystemSettingsConfiguration`, applied to the disposable PostgreSQL database.
- Frontend typecheck/lint/build: PASS.
- Frontend unit/component tests: PASS; 9 files, 54 tests.
- Mocked Playwright E2E: PASS; 8 passed, including both corrected Identity selectors and print isolation.
- Real Chromium→API→PostgreSQL acceptance: PASS; 2 passed sequentially against a fresh disposable database. The Employees journey bootstraps/logs in through the current Identity flow, creates a real employee through the UI, and opens its detail page; the Settings journey covers saves/reloads, receipt and label preview/print isolation, scanner input, stale `409`, direct-deny `403`, and audit-visible mutations.
- Architecture checks and violation fixtures: PASS.
- Python architecture audit scripts: NOT RUN; the Windows `python` command is only a Microsoft Store alias in this environment.
- Physical printer/scanner acceptance and legacy `bar_type`/format decoding: DEFERRED by design; no hardware or legacy semantics were claimed.

## Products & Catalog operational slice (2026-11-22)

- Backend build: PASS; `dotnet build backend/PharmaCore.slnx --no-restore`, 0 warnings and 0 errors after the final cleanup.
- Products PostgreSQL acceptance: PASS; 3 focused tests against the isolated PostgreSQL 18 cluster on port 55432. Coverage includes create/search/edit, source tuple preservation, leading-zero identifier preservation, explicit ambiguous resolution, duplicate review, stale-token `409`, lifecycle retire/restore, direct-deny barcode permission, audit evidence, and absence of a physical `xmin` column.
- Frontend typecheck/lint/build: PASS; `npm run typecheck`, `npm run lint`, and `npm run build` from `frontend`.
- Frontend unit/component tests: PASS; 9 files, 54 tests.
- Mocked Chromium acceptance: PASS; 9 tests, including the Products search, ambiguity dialog, full-page detail, audit, and edit flow.
- Real Chromium acceptance: PASS; 3 sequential tests against a fresh isolated PostgreSQL 18 database on port 55432. It covers the existing Employees and System Settings flows plus Products create, reload, edit, duplicate barcode ambiguity, audit, and direct-deny `403`. The real-browser config uses the canonical trusted frontend origin `http://localhost:5173`.
- Deferred by design: stock, prices, pack conversion, expiry/batch semantics, company/vendor ownership, and legacy import/cutover. No runtime connection to the legacy SQL Server database was used.

## Sales/POS deep legacy validation design — 2026-11-24

- Backup provenance: PASS; `stock_backup_2026_11_14_160000.bak`, SHA-256 `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358`, size `125,996,544` bytes; `RESTORE HEADERONLY` confirmed database `stock`, backup set `FILE=2`, and finish `2026-11-14 18:58:54`; `RESTORE FILELISTONLY` confirmed `stock_Data`/`stock_Log`.
- Analysis boundary: PASS; `(localdb)\MSSQLLocalDB`, `PharmaCoreLegacyAnalysis_20261117`, `ONLINE`, `MULTI_USER`, and `READ_ONLY=True` were verified before the bounded profile. A previously suspended agent-owned profile session was terminated after it exhausted LocalDB memory; no other sessions remained. The isolated analysis database was returned to and reverified as `READ_ONLY`.
- Bounded Sales/POS profile: PASS; `scripts/profile-legacy-sales-pos-bounded.sql` returned 10 aggregate result sets and no source rows. It confirmed exact counts `Sales_header=24,656`, `Sales_details=39,747`, `Back_sales_header=1,183`, `Back_Sales_details=1,388`, complete candidate header/product/snapshot joins, 12 duplicate return-pair groups with 12 excess rows, 89 fractional sale amounts, 2,479 null sale expiries, and the documented payment/flag anomalies.
- Full Sales/POS profile: historical execution remains recorded in the module study; a fresh full rerun was **NOT RUN TO COMPLETION** because the constrained LocalDB session entered `RESOURCE_SEMAPHORE`. The bounded guarded profile is the repeatable current validation path; no result from the interrupted run was used as evidence.
- Documentation: PASS; `docs/modules/sales-pos/10_...` through `14_...` were added, the module README and UX study were aligned with the current Dialog/no-Drawer frontend contract, and no Sales/POS entities, migrations, APIs, or React screens were added.
- Architecture governance: `scripts/test-architecture.ps1`, `scripts/check-legacy-ownership.ps1`, `scripts/check-legacy-table-coverage.ps1`, and `scripts/check-final-review.ps1` PASS. `scripts/check-architecture.ps1` FAILED on a pre-existing Frontend private import (`suppliers-purchases` → `products-catalog/hooks`); this backend/documentation task did not alter Frontend files.
- Backend/frontend builds and feature tests: NOT RUN by design; this task added only documentation and a read-only SQL profile, with no application implementation change.

## Final engineering closure (2026-12-16)

See [`docs/operations/FINAL_ENGINEERING_CLOSURE_2026-12-16.md`](../operations/FINAL_ENGINEERING_CLOSURE_2026-12-16.md) for the local catalog migration, pre/post migration backups and isolated restore drill, representative imported-data PostgreSQL timings and plans, bundle measurements, test results, and deployment rehearsal. The release scripts live under `scripts/release/`. The real LocalDB-backed promotion E2E remained blocked without progress; do not represent it as passed.
