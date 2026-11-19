# PharmaCore

PharmaCore is a PostgreSQL-first pharmacy management platform foundation built as a simple modular monolith. This repository currently contains engineering infrastructure and one deliberately technical `Platform` verification slice. It does not contain guessed pharmacy business workflows or legacy data.

## Repository layout

```text
backend/
  PharmaCore.slnx
  src/PharmaCore.Api/
    Modules/Platform/
    Infrastructure/Database/
    Common/
    Extensions/
  tests/PharmaCore.UnitTests/
  tests/PharmaCore.IntegrationTests/
frontend/
  src/app/
  src/modules/platform/
  src/common/
  e2e/
docs/architecture/
docs/development/
```

Read `AGENTS.md` and the authoritative architecture contract before extending the system.

## Prerequisites

- .NET SDK 10.x
- Node.js 20+ and npm
- PostgreSQL 17+ for database-backed verification
- A browser runtime for Playwright smoke checks

The repository includes a local `dotnet-ef` tool manifest. Docker is optional; the application does not require the legacy SQL Server backup or a legacy database to run.

## Configuration

The API reads `ConnectionStrings:PharmaCore` from `backend/src/PharmaCore.Api/appsettings.Development.json` when running in Development. Keep this file local and never commit real credentials or production connection strings.
The current local development database is `pharmacore_dev`; keep the database name consistent with that file.

PowerShell example for a dedicated local database:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
```

The integration test uses the separate `PHARMACORE_TEST_CONNECTION_STRING` variable. Keep that database isolated from any other application database.

Authentication is intentionally only a foundation. In Development, the technical status endpoints are anonymous until the approved login/role design exists. Outside Development, the API requires `Authentication:Jwt:SigningKey` and fails startup when it is missing.

## Database migrations

From the repository root:

```powershell
dotnet tool restore
dotnet dotnet-ef database update `
  --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj `
  --startup-project backend/src/PharmaCore.Api/PharmaCore.Api.csproj
```

The foundation migrations preserve `platform_installations` and add only the justified database foundation for the
next approved order: pharmacy profile, user identity, roles, permissions, assignments, and employee identity. They do
not mirror the legacy SQL Server schema and do not seed legacy records or credentials.

To analyze the legacy backup, first restore it into a uniquely named isolated SQL Server/LocalDB database, then run the
read-only analyzer from the repository root:

```powershell
& .\scripts\legacy-db\Analyze-LegacyDatabase.ps1 `
  -ServerInstance "(localdb)\PharmaCoreLegacyAnalysis_20261115" `
  -Database "PharmaCoreLegacyAnalysis_20261115" `
  -ConfirmIsolatedRestore
```

The analyzer writes metadata and safe aggregate reports under `docs/database/`; it never reads source values into the
repository and must never be pointed at a live pharmacy database.

## Run the API

```powershell
dotnet run --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj --urls http://localhost:5080
```

Useful development endpoints:

- `GET http://localhost:5080/health`
- `GET http://localhost:5080/api/platform/status`
- `GET http://localhost:5080/swagger/index.html`

## Run the frontend

```powershell
cd frontend
npm install
npm run dev
```

The Vite development proxy forwards `/api` and `/health` to `http://localhost:5080`. Set `VITE_API_BASE_URL` in `frontend/.env.local` only when using a different API origin.

## Quality checks

Backend:

```powershell
dotnet restore backend/PharmaCore.slnx
dotnet build backend/PharmaCore.slnx
dotnet test backend/PharmaCore.slnx
```

Frontend:

```powershell
cd frontend
npm run typecheck
npm run lint
npm test -- --run
npm run build
```

Architecture safety check:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/check-architecture.ps1
powershell -ExecutionPolicy Bypass -File scripts/test-architecture.ps1
```

Run the real PostgreSQL integration test with a dedicated database:

```powershell
$env:PHARMACORE_TEST_CONNECTION_STRING = "Host=localhost;Port=5432;Database=pharmacore_integration;Username=pharmacore;Password=<local-password>"
dotnet test backend/tests/PharmaCore.IntegrationTests/PharmaCore.IntegrationTests.csproj
```

If the variable is absent, the integration test is skipped and must be reported as unverified—not as a pass.

## End-to-end smoke test

When the API and frontend dev server are running:

```powershell
cd frontend
npx playwright install chromium
npm run test:e2e
```

The smoke test covers the real `/platform` route and the connected status state. Browser-plugin verification is preferred when available; Playwright is the local fallback.

## Legacy database boundary

The existing SQL Server system is a mandatory requirements and compatibility source because PharmaCore replaces the current pharmacy system. Before designing a related module, investigate the corresponding legacy tables and semantics from a dated, isolated, read-only restore. Do not attach it to PharmaCore runtime, connect ordinary application code to it, copy its schema blindly, or commit the backup/real pharmacy data. Any import path requires explicit field/identifier/relationship mappings, deterministic transforms, rejection rules, and count/key/financial reconciliation evidence; no password hashes are reused.

## Current limitations

- No pharmacy business entities or workflows are approved in this foundation assignment.
- Authentication has no login/user/role workflow yet.
- Production Windows Service packaging and deployment are intentionally deferred.
- The verification record in `docs/development/VERIFICATION.md` must be updated with the actual local database and E2E results after each environment run.
