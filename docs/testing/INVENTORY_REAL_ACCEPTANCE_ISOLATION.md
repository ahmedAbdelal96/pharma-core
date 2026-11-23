# PharmaCore — Inventory Real-Stack Acceptance Test Isolation & Runtime Guide

## Objective
This document outlines the fail-closed isolation architecture for real Chromium E2E acceptance tests (`frontend/e2e-real/`).
To protect development, staging, legacy, and production databases from accidental state pollution or test data contamination, the test suite strictly enforces execution against an explicitly designated disposable test database.

## Fail-Closed Preflight Protection
Before executing any browser operations, permission mutations, or data seeding, `frontend/e2e-real/helpers/disposable-preflight.ts` executes a two-tier fail-closed check:
1. **Environment Declaration**: `PHARMACORE_DISPOSABLE_DATABASE="true"` or `PHARMACORE_ACCEPTANCE_DISPOSABLE_DB="true"` must be explicitly declared in the test process, or the test connection string must target `pharmacore_test`.
2. **Live Backend Database Identity Inspection**: The test preflight queries the anonymous `GET /api/platform/database-identity` endpoint on the running ASP.NET Core process. It extracts the actual database name from the active EF Core connection and validates:
   - The database name cannot contain `dev`, `prod`, `staging`, or `legacy`.
   - The database name must explicitly match `pharmacore_test` or end with `_test`, with `isDisposableTestDatabase: true`.
   - If an unrelated running API process (e.g. pointing to `pharmacore_dev`) is detected, the suite aborts immediately with a clear error message, preventing any accidental mutation of development or production databases even if the local environment flag was accidentally set.
   - Credentials, hosts, and raw connection strings are never exposed over the API boundary.

## Starting the Isolated Test Environment

### 1. Disposable PostgreSQL Database Setup
Ensure PostgreSQL is running locally and create/migrate the dedicated test database `pharmacore_test`:

```powershell
$env:PHARMACORE_TEST_CONNECTION_STRING="Host=localhost;Port=5432;Database=pharmacore_test;Username=postgres;Password=PostgreSQL123"
dotnet run --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj -- --bootstrap --username owner --password "Owner1234!" --display-name "System Owner"
```

### 2. Running the Isolated Backend API
Start the ASP.NET Core API process pointing strictly to the disposable database on port 5080:

```powershell
$env:ConnectionStrings__PharmaCore="Host=localhost;Port=5432;Database=pharmacore_test;Username=postgres;Password=PostgreSQL123"
$env:PHARMACORE_DISPOSABLE_DATABASE="true"
dotnet run --project backend/src/PharmaCore.Api/PharmaCore.Api.csproj --launch-profile http --urls http://localhost:5080
```

### 3. Running the Frontend Dev Server
In a separate shell:

```powershell
npm --prefix frontend run dev
```

### 4. Executing the Real Acceptance Suite
Run Playwright with the disposable database flag:

```powershell
$env:PHARMACORE_DISPOSABLE_DATABASE="true"
npm --prefix frontend run test:e2e:real -- -g "Real Chromium Inventory Acceptance Suite"
```

## Scoped Data Lifecycle & Non-Destructive Cleanup
- All synthetic test records (medicines, units, stores, movements, count sessions) use unique random run-scoped identifiers (e.g. `test-${Date.now()}`).
- Tests never issue broad `DELETE FROM` statements across foundational tables.
- Permission override tests operate on isolated disposable user accounts (`test_operator_*`) and never corrupt or lock the shared system `owner` credential.
