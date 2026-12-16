# PharmaCore

PharmaCore is an Arabic, RTL pharmacy management application built as an ASP.NET Core and React modular monolith. It includes identity and permissions, products and packaging, inventory, POS and sales, customers, suppliers and purchasing, cash and financial operations, legacy evidence/refresh, reports, and system settings.

## Local development

Prerequisites: .NET SDK 10, Node.js 20 or later, npm, PostgreSQL 17 or later, and (only for isolated legacy-backup analysis) SQL Server LocalDB.

1. Copy `backend/src/PharmaCore.Api/appsettings.Development.example.json` to the ignored `appsettings.Development.json`; configure a local PostgreSQL connection. Never commit this file or a real connection string.
2. Restore tools and apply EF migrations to the explicitly selected local database:

   ```powershell
   dotnet tool restore
   $env:PHARMACORE_MIGRATION_CONNECTION_STRING = "Host=localhost;Port=5432;Database=pharmacore_dev;Username=<local-user>;Password=<local-secret>"
   dotnet ef database update --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj --startup-project backend/src/PharmaCore.Api/PharmaCore.Api.csproj
   Remove-Item Env:PHARMACORE_MIGRATION_CONNECTION_STRING
   ```

3. For a first installation only, bootstrap the initial owner through the explicit command. Supply `PHARMACORE_BOOTSTRAP_PASSWORD` through a secure local prompt/secret mechanism, then change the temporary password at first login. Bootstrap cannot run again after identity/audit evidence exists.
4. In `frontend/`, run `npm ci` and `npm run dev`. Start the API with `dotnet run --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj --urls http://localhost:5080`. The frontend is normally at `http://localhost:5173`.
5. Check `GET /health` for database-backed readiness. Development Swagger is at `/swagger`.

Do not run demo/business seed scripts. Protect real `pharmacore_dev` records; synthetic integration/browser fixtures belong only in a verified disposable `pharmacore_test_*` database. Keep SQL Server LocalDB isolated and read-only for backup analysis. Never connect application runtime to the legacy system or alter original backup files.

Full local setup and verification instructions: [docs/development/SETUP.md](docs/development/SETUP.md). The current environment's dated evidence is in [docs/development/VERIFICATION.md](docs/development/VERIFICATION.md).

## Operational guidance

- Owner setup, pharmacy workflows, source-data safety, and module contracts are documented under `docs/modules/` and `docs/architecture/`.
- `PharmacyTime:TimeZoneId` defines business calendar behavior. The supported deployment default is `Africa/Cairo`; report boundaries, expiry checks, and finance business dates use this calendar, while persisted instants remain UTC.
- Legacy refresh is permitted only in explicitly configured pre-cutover mode. The fail-safe default is `PostCutover`; after operational cutover, use PharmaCore workflows as the source of truth and do not refresh legacy balances.
- Legacy financial records remain evidence when accounting direction or balance meaning is unresolved. No operational opening balance is inferred from ambiguous legacy codes.
- Production setup, migration, backup/restore, rollback, recovery, and owner cutover checks: [docs/operations/PHARMACORE_RELEASE_CANDIDATE_READINESS.md](docs/operations/PHARMACORE_RELEASE_CANDIDATE_READINESS.md).

## Verification commands

From the repository root:

```powershell
dotnet restore backend/PharmaCore.slnx
dotnet build backend/PharmaCore.slnx
dotnet test backend/tests/PharmaCore.UnitTests/PharmaCore.UnitTests.csproj

Push-Location frontend
npm ci
npm run typecheck
npm run lint
npm test -- --run
npm run build
Pop-Location
```

PostgreSQL integration and real-browser suites require `PHARMACORE_TEST_CONNECTION_STRING` to point to a verified disposable `pharmacore_test_*` database. Consult setup and verification docs for the real-browser environment variables; never point fixture suites at `pharmacore_dev`.
