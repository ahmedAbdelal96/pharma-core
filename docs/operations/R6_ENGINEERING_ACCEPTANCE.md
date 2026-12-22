# R6 Release Engineering Acceptance (local rehearsal)

**State: IN PROGRESS — do not treat this record as production readiness.**

## Implemented

- ASP.NET Core can serve the SPA from `wwwroot` so a Windows package can use one local origin; unmatched API/health routes return 404 instead of SPA HTML.
- `Publish-Release.ps1` now creates a self-contained `win-x64` API, production UI, idempotent EF migration SQL, release manifest with per-file SHA-256, operator scripts, and a ZIP with a separate SHA-256.
- Windows scripts cover manifest-validated installation into versioned releases, encrypted per-user runtime configuration, owner bootstrap with forced password change, foreground/background start, stop/restart, optional logon startup, safe update, and configurable scheduled daily backups.
- PostgreSQL backup retention validates owned archive names with `pg_restore --list`, never removes the newest valid archive, and records a safe status/log without credentials.
- Arabic installation, backup, restore, update, legacy cutover and owner checklist are in `PHARMACORE_LOCAL_INSTALLATION_AR.md`.

## Evidence collected

- Backend Release build: passed, 0 warnings and 0 errors.
- Release staging completed backend self-contained `win-x64` publish, EF idempotent SQL generation, `npm ci` (0 vulnerabilities), frontend typecheck/lint, Vitest (20 files, 111 tests), and Vite production build (initial JS 437.13 kB / 136.18 kB gzip).
- Applying the generated idempotent migration SQL through `psql` against the verified isolated `pharmacore_test_r5` database succeeded. `pharmacore_dev` was not targeted.
- Release manifest/hash validation and installation into a new temporary versioned install directory passed. This was an artifact rehearsal, not a pharmacy install.
- PowerShell parser validation passed for release and Windows deployment scripts.

## Not yet accepted

- Published application startup, database-backed health, same-origin root/direct route/lazy asset serving and safe stop have passed against the installed artifact. Authenticated login/password change, CSRF, permission denial, real desktop shortcut launch and offline test have not yet been verified end-to-end.
- Full consolidated real-stack workflow campaign and final read-only `pharmacore_dev` reconciliation have not been run for R6.
- The R6 restore drill across salary, shortage, historical and financial counts is still pending.
- Manual backup and isolated restore scripts have passed; scheduled backup task registration/execution/retention, update success/failure recovery and restored application login remain pending.
- No Windows 11 8 GB workstation or physical printer/barcode scanner is available in this engineering evidence; those remain explicit owner/hardware acceptance gates.
- No production database, credentials, backup destination, owner account, or legacy cutover was tested or changed.

## Runtime compatibility

Operator scripts require PowerShell 7.7+ (`pwsh.exe`). Npgsql is loaded and exercised only under that supported PowerShell runtime; Windows PowerShell 5.1 is unsupported for deployment operations. The application payload remains self-contained .NET and requires no .NET SDK/runtime or Node installation.

## Published package startup evidence (PowerShell 7.7)

- Final release ZIP: `C:\Users\IT\AppData\Local\Temp\PharmaCore-R6-win-x64-00b03ca.zip`; 64,498,958 bytes; SHA-256 `B985879F10EFC66274848049869E520CD9259B3F511B882A943A2F9BF3811499`; manifest commit `00b03ca0db8a992d9d1732447628948db0e83135`.
- Installed from the final package with `Install-PharmaCore.ps1` into a new temporary versioned install directory, then launched with the packaged `Start-PharmaCore.ps1` under PowerShell 7.7. Process startup was 2.7 seconds and stop passed through the packaged stop script.
- Against isolated `pharmacore_test_r5`, `/health`, `/`, a direct `/inventory/shortages` route, and an asset referenced by the production index all returned HTTP 200. The package used `http://127.0.0.1:5198`; no development server was used. Combined request sequence measured 2.268 seconds; individual request p50/p95/max and memory were not measured.
- Npgsql assembly loading and `NpgsqlConnectionStringBuilder` construction were executed under PowerShell 7.7. This confirms the documented runtime choice; Windows PowerShell 5.1 remains unsupported.
- Startup, authentication/password change, CSRF/browser acceptance, scheduled backup, restore, safe update/recovery and final database reconciliation remain pending; this startup check is not the full R6 acceptance campaign.

## Backup and isolated restore script execution

- `Backup-Postgres.ps1` executed under PowerShell 7.7 against `pharmacore_test_r5`: archive `C:\Users\IT\AppData\Local\Temp\PharmaCoreR6_backup_111058\pharmacore_test_r5_20261222_111100.dump`, 732,134 bytes, SHA-256 `D8463D709FE0B982D179315312D657C0A9A2AC99829FEF53C06DA167F43FAF80`; `pg_restore --list` passed, restricted ACL was applied, and retention kept the last valid archive.
- `Restore-Postgres-Isolated.ps1` restored that archive into newly created `pharmacore_restore_r6_1112` in 1.9 seconds. It did not overwrite its source database. Record-level before/after comparison and restored application login remain pending.
