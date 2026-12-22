# R6 Engineering Acceptance

**Status: R6 ENGINEERING COMPLETE — RELEASE CANDIDATE READY.** This is local engineering acceptance only. Pharmacy owner cutover, production credentials/infrastructure, printer/scanner and target-workstation acceptance remain pending.

## Final Windows release

- Output: `D:\Web\full-projects\PharmaCore-Releases\PharmaCore-win-x64-56b7a89.zip`
- ZIP size: 64,479,578 bytes
- ZIP SHA-256: `42F6977DCAE3D1CE3DD8F96A80C752F9071835110BA4184082DC6B2CED87D283`
- Manifest source commit: `56b7a89e8fc804439bd11c88af9e5016d25d01bd`; 744 payload files; self-contained `win-x64`; no `api/appsettings.Development.json`.
- The release artifact was built by `scripts/release/Publish-Release.ps1` under PowerShell 7.7. Backend Release build passed with 0 warnings/errors. `npm ci` found 0 vulnerabilities; frontend typecheck, lint and 111 tests across 20 files passed. Vite build entry: 437.13 kB (136.18 kB gzip).
- The ZIP was installed and updated through the published Windows scripts in the isolated installation `C:\Users\IT\AppData\Local\Temp\PharmaCoreR6_published_final_1c06bc3`; its active release points to manifest commit `56b7a89e8fc804439bd11c88af9e5016d25d01bd`. Installed API started in 3.5 seconds after the successful update; packaged `/health`, SPA root, a direct route and a lazy asset returned 200. `hostpolicy.dll` and `coreclr.dll` were present. The application needs no .NET SDK, Node.js or internet access on the workstation.

### Deployment correction discovered and verified

`DbConnectionStringBuilder.ConnectionString` was being resolved as a PowerShell dictionary key by the migration helper. The update therefore rejected the configured migration identity after its protected test backup. `scripts/release/Postgres-Connection.ps1` now calls the .NET property setter through reflection. A focused sentinel-value parser check passed under Windows PowerShell 5.1 and PowerShell 7.7. The published update then passed against the isolated campaign database.

The successful update validated the manifest, made and verified a pre-update PostgreSQL archive, applied only the packaged idempotent forward migration SQL, switched the active-release pointer and restarted the API. A controlled invalid backup destination was rejected before migration; the pointer stayed on the previous release and the prior API recovered to `/health` 200. No restore or schema rollback was attempted.

The desktop shortcut was executed from the stopped state against the installed package with the isolated test-data directory temporarily supplied as its argument. It started the packaged API and `/health` returned 200. The original shortcut arguments were restored afterward. The normal operator shortcut uses `%LOCALAPPDATA%\PharmaCore\data`; an operator must configure that data directory before first launch, as described in the Arabic installation guide.

## Authentication and local-only operation

Authenticated Chromium against the installed published app verified:

- Existing owner sign-in reached `/platform`.
- A test account was created by the Identity application service in `pharmacore_test_r6_campaign`; its one-time password forced `/identity/me/password`, and the password-change flow returned to `/platform`.
- The restricted test account received HTTP 403 for `/api/users`; a cookie-authenticated mutation without a trusted Origin received HTTP 403.
- The browser blocked non-local requests; the login page and assets loaded with 0 external requests.
- The restored application also started against `pharmacore_restore_r6_1112`; owner login reached `/platform`.

No password or connection string is recorded here. Temporary backup credentials and the invalid-target fixture were removed after their tests. Scheduled test tasks were unregistered.

## Backup and restore evidence

- Existing protected archive: `C:\Users\IT\AppData\Local\Temp\PharmaCoreR6_backup_111058\pharmacore_test_r5_20261222_111100.dump`, 732,134 bytes, SHA-256 `D8463D709FE0B982D179315312D657C0A9A2AC99829FEF53C06DA167F43FAF80`. `pg_restore --list` passed; ACL restriction was applied.
- Existing restore `pharmacore_restore_r6_1112` completed in 1.9 seconds. A second temporary, uniquely named test restore from the same archive took 2.8 seconds and was removed after verification.
- Deterministic row-content hashes over JSON representations, ordered per table, matched across all 88 public tables for business data. The existing restore had three expected authentication differences after its successful login: `user_sessions` (1 to 2), `security_audit_log` (21 to 22), and the user account's last-login state. No business table differed.
- Archive source counts: 1 stock balance/identity, 2 stock movements, 1 shortage, 2 cost layers, 2 purchase documents/lines, 0 sale documents/lines, 0 monthly salary obligations/payments, and 0 financial documents/account movements. This particular R6 archive is a small isolated test snapshot, not the real pharmacy source. R1–R5 operational workflows were exercised in the separate campaign database through application APIs.
- Scheduled backup was registered with a separate `PharmaCore R6 Test - ...` task name and the explicit disposable-database guard. The PowerShell 7 scheduled action executed successfully, produced a verified 842,760-byte archive (SHA-256 `327D71C627F77C9D735E84247E18A6EC6B31AE23C82DE976E503C075997CE9EF`), and the run log recorded `removed_verified_old=1` after an aged valid archive fixture. After update, a task registered from manifest commit `56b7a89` again completed successfully; the task action used `pwsh.exe` and referenced the updated release. It produced an 844,194-byte archive, SHA-256 `D5610557B7763C8E777873651B3BF431298889D022CD0E55FA6617F33012CF52`, in 0.7 seconds. Both temporary tasks were removed.

## Regression and performance

- The consolidated authenticated Chromium R1–R5 campaign ran against a clean isolated PostgreSQL campaign database: **54 passed, 0 failed**, in 4.2 minutes. It covered cashier shifts, employees/salaries, financial operations, costing/loss reports, inventory, packaging and products, R2 financial/print paths, reports, POS/sales/returns, shortages, staff permissions, purchasing and settings. The three expensive legacy source-import specs were intentionally not rerun because the release-script-only correction did not affect their contract; prior accepted import evidence remains applicable.
- The final published app then received focused authentication, password-change, permission, CSRF and local-network checks. The frontend release gate ran 111 tests (20 files); backend Release compilation had 0 warnings/errors.
- Final published HTTP measurements used Windows, local PostgreSQL 17 and `pharmacore_test_r6_campaign`, one cold request plus 30 warm authenticated sequential samples per report: sales analysis cold 383.7 ms; warm p50 21.1 ms / p95 28.8 ms / max 39.5 ms (no matching modern sales rows); stock availability cold 235.0 ms; warm p50 29.6 ms / p95 33.9 ms / max 63.5 ms (23 matching positions); historical sales cold 130.6 ms; warm p50 15.9 ms / p95 20.0 ms / max 27.4 ms (0 rows for the selected dates).
- Reused R1–R5 workload evidence: POS search 158 ms, checkout-to-receipt 226 ms; sales-analysis concurrency 8, 64 samples, p50 36.7 ms / p95 80.9 ms / max 160.8 ms / 0 errors; XLSX export 7,858 bytes in 72.2 ms. These are local isolated-test measurements, not pharmacy-workstation guarantees.
- Final installed API process sample: working set 176 MiB, private bytes 100.9 MiB. Disk free at closure: C: 6.75 GiB; D: 5.05 GiB.

## Read-only development reconciliation

`pharmacore_dev` was not reset or written. A repeatable-read, read-only transaction verified 88 public tables and 60 applied EF migrations. Representative counts: 33,551 catalog products; 86,743 identifiers; 52,303 packaging definitions and 78,749 packaging levels; 36,360 prices; 9,691 stock identities/balances; 26,904 legacy financial evidence rows; 25,839 historical sales headers and 41,135 lines; 814 historical purchase headers and 13,616 lines; 161 suppliers; 25 customers. Modern stock movements, operational sales/purchases, financial documents/account movements, salary obligations/payments and shortages are 0 in this database snapshot. No connection string was printed. The original SQL Server backup was not accessed or modified.

## Install and verify

1. Extract the ZIP to a protected local release folder.
2. Run `ops\Install-PharmaCore.ps1` under PowerShell 7.7+.
3. Configure the runtime database through `ops\Set-PharmaCoreConfiguration.ps1` using the intended local operational PostgreSQL database and a least-privilege runtime account. Do not configure the pharmacy workstation to a test/restore database.
4. Run the one-time `ops\Initialize-PharmaCoreDatabase.ps1` only for a verified fresh operational database and bootstrap the owner through its forced-password-change flow.
5. Launch `PharmaCore.lnk` or `ops\Start-PharmaCore.ps1`; verify `/health`. Use the packaged backup/update scripts for subsequent operations.

**Release manifest commit:** `56b7a89e8fc804439bd11c88af9e5016d25d01bd`. This acceptance record is committed separately and does not change the package payload.
