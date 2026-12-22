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

- Published application startup, same-origin route refresh/lazy assets, authentication and CSRF against the installed artifact have not been verified end-to-end.
- Full consolidated real-stack workflow campaign and final read-only `pharmacore_dev` reconciliation have not been run for R6.
- The R6 restore drill across salary, shortage, historical and financial counts is still pending.
- Update failure/recovery and scheduled backup task execution/retention need an isolated operational rehearsal.
- No Windows 11 8 GB workstation or physical printer/barcode scanner is available in this engineering evidence; those remain explicit owner/hardware acceptance gates.
- No production database, credentials, backup destination, owner account, or legacy cutover was tested or changed.
