# Release candidate operations and owner acceptance

This runbook describes the current deployable application and safe operational boundaries. It does not authorize a production cutover. Confirm the pharmacy's local rules, workstation hardware, account balances, and owner acceptance before treating PharmaCore as the operational source of truth.

## Runtime and configuration

Supported baseline: .NET 10, Node.js 20+ to build the frontend, PostgreSQL 17+, and a supported Windows or Linux host with the configured timezone database. SQL Server LocalDB is only for isolated legacy analysis, not runtime.

For Windows workstation installs, use the self-contained `win-x64` artifact from `scripts/release/Publish-Release.ps1`. The release includes the .NET runtime and production React files under `api/wwwroot`; production serves SPA routes and `/api` from `http://127.0.0.1:5080`. The operating workstation does not need an SDK, Node.js, a Vite server, or internet access. PostgreSQL 17 remains a separate service and its client tools (`psql`, `pg_dump`, `pg_restore`) are required for migration/backup/recovery operations. See the Arabic [local installation guide](PHARMACORE_LOCAL_INSTALLATION_AR.md).

The catalog-search migration enables PostgreSQL's bundled, trusted `pg_trgm` extension and adds GIN indexes for substring search. Confirm the extension files are installed with the PostgreSQL server package and that the migration role can create the trusted extension in the target database; rehearse the forward migration before production.

Configure these values from the deployment environment/secret store; do not copy local `appsettings.Development.json`:

| Setting | Purpose |
|---|---|
| `ConnectionStrings__PharmaCore` | PostgreSQL runtime connection; use a restricted application role and secret store. |
| `Frontend__Origin` | Canonical browser origin permitted by CORS. |
| `Security__Csrf__AllowedOrigins__0` | Same trusted browser origin for cookie-authenticated mutations; add only explicitly approved origins. |
| `PharmacyTime__TimeZoneId` | Pharmacy calendar, currently `Africa/Cairo`; persisted instants remain UTC. |
| `LegacyImport__Mode` | Keep `PostCutover` for operational production. It is the fail-safe default and blocks legacy mutations. |
| `LegacyImport__BackupDirectory` / `AnalysisDirectory` | If legacy analysis is enabled, use separately access-controlled local paths with adequate disk space. |
| `Logging__File__Directory` and retention | Writable log location with restricted access and monitored disk capacity. |

Do not put passwords, credentials, backups, customer records, or source SQL in the repository, logs, or build artifacts. Run the app under a dedicated OS identity with least privilege. Restrict network access to the API and PostgreSQL. HTTPS termination, certificate renewal, host patching, firewall, and OS backup are responsibilities of the deployment environment.

## Build and deploy

1. Build from a reviewed commit with `scripts/release/Publish-Release.ps1`. It creates a self-contained Windows package, idempotent EF forward migration SQL, production UI in the API web root, release manifest, per-file SHA-256 values and a ZIP with its own SHA-256. Normal use is one loopback origin; do not expose either API or PostgreSQL publicly.
2. Record the deployed commit and artifact hashes. Confirm the current PostgreSQL version, connectivity, available disk, latest successful backup, and the migration list.
3. Put application instances into maintenance/read-only mode through the deployment gateway or stop them. Capture a consistent PostgreSQL backup before schema change.
4. Apply EF migrations once using a deployment identity and an explicitly supplied connection, for example:

   ```powershell
   $env:PHARMACORE_MIGRATION_CONNECTION_STRING = '<secret-store-injected connection string>'
   dotnet ef database update --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj --startup-project backend/src/PharmaCore.Api/PharmaCore.Api.csproj
   Remove-Item Env:PHARMACORE_MIGRATION_CONNECTION_STRING
   ```

   In the Windows package, `Invoke-Migrations.ps1 -MigrationScriptPath <package>\ops\PharmaCore.Migrations.sql` applies that idempotent EF-generated script through a PostgreSQL-version-matched `psql`, with the secret supplied only in process environment.

   Review pending migration SQL and rehearse it against a recent sanitized copy before production. Migrations are forward-only; never rewrite an applied migration.
5. Deploy the matching API and frontend artifacts, set production configuration, keep `LegacyImport:Mode=PostCutover`, then start the API and verify `GET /health` and authorized login. `/health` is a database-backed readiness check. Do not expose development Swagger in production.
6. Run the owner smoke checks below, confirm logs and database health, then reopen workstations. Keep the pre-deployment backup and previous artifacts until the observation window passes.

## Backup and restore

Back up PostgreSQL with a version-matched client and a restricted backup identity. Use a protected destination outside the application workspace, encrypt according to the pharmacy's retention policy, and verify the resulting file's size and SHA-256. A custom-format backup example:

```powershell
$env:PGPASSWORD = '<secret-store-injected password>'
pg_dump --host <db-host> --username <backup-user> --format=custom --file <protected-path> --dbname <database>
Get-FileHash -Algorithm SHA256 -LiteralPath <protected-path>
Remove-Item Env:PGPASSWORD
```

Never pass pharmacy credentials in shell history. Prefer a protected `.pgpass`/secret injection mechanism where supported. Do not store backups in the repository or web root.

Restore drills must target a newly created, empty, isolated database with access restricted from application workstations. Do not restore over the live database as a test. Verify restore completion, migration state, row/count checks, login, and `/health`; record the backup hash, target identity, start/end time, and results. If recovery is needed, stop writes first, identify the last consistent backup and any separately retained WAL/PITR window, restore to an isolated target, reconcile with the owner, and only then schedule a controlled endpoint switch. This repository does not configure or claim continuous archiving/PITR automatically; the database operator must provision and test it.

## Rollback and recovery

Application binaries can be rolled back to the prior artifact only when the intervening schema changes are backward-compatible with that version. Do not try to reverse EF migrations by dropping columns or tables. If a migration is not backward-compatible or data integrity is in doubt, stop writes and restore the verified pre-deployment backup to a recovery target; reconcile transactions created after that backup with the owner before any endpoint switch. Preserve logs, correlation IDs, database backup hashes, and migration output. Do not use the legacy SQL Server backup as a PharmaCore recovery source.

For a failed request, record its correlation ID, preserve the operator's workflow evidence, and retry only after checking whether an idempotent operation already posted. For database unavailability, stop new posting, retain the workstations' safe state, check PostgreSQL reachability/storage, then restore connectivity and reconcile pending receipts/sales/payments before resuming.

## Health and daily monitoring

- Poll `GET /health` from the host monitor; alert on non-200 status and sustained latency. It verifies PostgreSQL readiness, not business correctness.
- Review `/platform/logs` with the appropriate permission and the [logging/monitoring guide](PHARMACORE_LOGGING_AND_DAILY_MONITORING.md). Logs use UTC event timestamps and configured local-day rotation; never export credentials or raw pharmacy payloads.
- Monitor PostgreSQL disk, connections, locks, failed backups, migration state, and backup retention. Periodically perform an isolated restore drill.
- Verify frontend/API origins, HTTPS, session login, workstation time zone, receipt printer/scanner, and permission-denied behavior after a deployment.
- Treat stock and finance discrepancies as reconciliation work. Do not repair them with direct SQL or replay history.

## Owner acceptance checklist before cutover

### Data and operations

- [ ] Owner has approved catalog references, packaging, prices, primary store, and opening stock reconciliation.
- [ ] Every real legacy opening balance has a source, date, and approved direction; unknown financial evidence remains unposted. The currently imported 26,904 historical financial records are evidence, not operational postings, and source balance meanings remain unresolved.
- [ ] Customer/supplier opening balances and cash drawer opening balances are explicitly reviewed and approved, including verified zero versus not-yet-reviewed.
- [ ] Owner has exercised a normal cash sale, supported credit sale, collection, purchase and receipt, purchase settlement, sale return, purchase return, cash movement, transfer, reversal, and reconciliation using approved operational data.
- [ ] Owner has reviewed reports against the same posted documents and confirmed no historical legacy sale/purchase/return was replayed into stock or live cash.
- [ ] POS workstation store, printer, barcode scanner, cashier permissions, receipt, and recovery behavior have been accepted on the actual hardware.

### Security and recovery

- [ ] Owner and staff accounts have named individuals, least-privilege roles, changed passwords, and tested recovery; no shared development preset remains enabled.
- [ ] Production secret store, trusted Origin/CSRF allowlist, HTTPS, firewall, host identity, database role, and log access have been reviewed.
- [ ] A recent database backup has a verified hash and a completed isolated restore drill; retention and recovery owner/contact are documented.
- [ ] The deployment commit/artifacts, migration results, `/health`, error monitoring, and rollback decision owner are recorded.
- [ ] `LegacyImport:Mode` remains `PostCutover`; the original legacy system and backup are preserved read-only until separately authorized retirement.

## Current release blockers and evidence boundary

The local implementation and automated acceptance are not evidence of production deployment or cutover. The R6 engineering record documents local package/install rehearsal only. It has not established target-pharmacy deployment, hardware acceptance, backup destination acceptance, owner credential acceptance or cutover. The legacy financial evidence has not established safe opening-balance amounts or classification for all records; obtain explicit, evidence-backed owner/accounting review before enabling those balances. Do not describe PharmaCore as production-ready until these checklist gates are completed in the target environment.
