# Local development setup

This guide targets the current modular PharmaCore application. The root [README](../../README.md) has the short path; this page records safe setup details.

## Requirements

- .NET SDK 10.x.
- Node.js 20+ and npm.
- PostgreSQL 17+ for the application and PostgreSQL-backed tests.
- SQL Server LocalDB only when analyzing a dated legacy backup in an isolated read-only database.
- Chromium for real-browser acceptance tests.

Docker is optional. No application runtime connection to SQL Server or the legacy pharmacy system is supported.

## Local database and owner

Create a local PostgreSQL database named `pharmacore_dev`, then copy `backend/src/PharmaCore.Api/appsettings.Development.example.json` to `backend/src/PharmaCore.Api/appsettings.Development.json` and configure `ConnectionStrings:PharmaCore`. The development settings file is ignored by Git and must not be committed.

Apply forward migrations only to the database identity you selected:

```powershell
dotnet tool restore
$env:PHARMACORE_MIGRATION_CONNECTION_STRING = "Host=localhost;Port=5432;Database=pharmacore_dev;Username=<local-user>;Password=<local-secret>"
dotnet ef database update --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj --startup-project backend/src/PharmaCore.Api/PharmaCore.Api.csproj
Remove-Item Env:PHARMACORE_MIGRATION_CONNECTION_STRING
```

On a genuinely empty first-install database, bootstrap once. Omitting the password environment variable makes the command prompt without echoing the password. Change the initial password through the application after first sign-in. Never reuse legacy passwords or include a password in a command line or repository file.

```powershell
dotnet run --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj -- --bootstrap --username owner --display-name "مالك الصيدلية"
```

The bootstrap command is intentionally one-time and fails when identity/audit evidence already exists. For an existing database, use its existing account recovery workflow rather than rerunning bootstrap.

## Start the application

In one terminal:

```powershell
cd backend/src/PharmaCore.Api
dotnet run
```

The default `http` launch profile selects `Development` and listens on `http://localhost:5082`. The installed Production runtime keeps port `5080`, so both can run at once. `appsettings.Development.json` is loaded automatically for the development database connection; it stays local and ignored by Git.

In another terminal:

```powershell
cd frontend
npm run dev
```

Open `http://localhost:5173`. Vite proxies `/api` and `/health` to port 5082 by default. The API's `/health` includes PostgreSQL readiness; development Swagger is at `http://localhost:5082/swagger`.

Production settings live in `appsettings.Production.json`. The connection string is supplied by the installed runtime's protected configuration and is never stored in that file. Production serves the built frontend and API together on `127.0.0.1:5080`.

## Time and security configuration

`PharmacyTime:TimeZoneId` is the pharmacy's business calendar. The configured default is `Africa/Cairo`. Keep event timestamps in UTC; derive local business dates, daily report buckets, expiry decisions, and financial operation dates through the shared backend calendar. The frontend obtains its business date and zone from `/api/platform/business-time` rather than the workstation clock.

Production must provide PostgreSQL through `ConnectionStrings__PharmaCore` from a secret store/environment, set the canonical `Frontend__Origin` and `Security__Csrf__AllowedOrigins__0`, and configure `PharmacyTime__TimeZoneId`. A fresh installer starts in `PreCutover` so the owner can import the old backup before using PharmaCore; once the old system is no longer the source of truth, set the installed runtime to `PostCutover`. Normal production defaults remain `PostCutover`. Do not copy local development settings into production. Review [release-candidate operations](../operations/PHARMACORE_RELEASE_CANDIDATE_READINESS.md) before deployment.

## Tests and fixtures

Keep `pharmacore_dev` free of synthetic/demo business records. Integration and real-browser tests create synthetic fixtures only after verifying a disposable database whose name begins `pharmacore_test_`. Set `PHARMACORE_TEST_CONNECTION_STRING` and `ConnectionStrings__PharmaCore` to that same isolated database for the corresponding test run. Never point fixture tests at `pharmacore_dev` or a production database. The read-only reports database verification accepts a separate `PHARMACORE_REPORTS_READONLY_CONNECTION_STRING` and must be granted read-only credentials.

```powershell
dotnet test backend/tests/PharmaCore.UnitTests/PharmaCore.UnitTests.csproj
dotnet test backend/tests/PharmaCore.IntegrationTests/PharmaCore.IntegrationTests.csproj

Push-Location frontend
npm ci
npm run typecheck
npm run lint
npm test -- --run
npm run build
Pop-Location
```

For real Chromium, use `npm run test:e2e:real` from `frontend/` with the disposable DB variables described above. The config refuses an already-running API, performs a database preflight, and runs sequentially.

## Legacy backup boundary

Use the documented LocalDB restore/analyzer scripts with a uniquely named, isolated restore explicitly marked read-only. Keep source `.bak` files unmodified. A fresh installation starts in `PreCutover` for the initial backup import. After the owner accepts the imported data and PharmaCore becomes the source of truth, switch the installed runtime to `PostCutover`.
