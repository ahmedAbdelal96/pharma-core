# PharmaCore development setup

The root `README.md` is the quick-start guide. This document records the non-negotiable local setup boundaries.

1. Install .NET SDK 10, Node.js 20+, PostgreSQL 17+, and (for isolated legacy analysis) SQL Server LocalDB. Docker is optional.
2. Copy `backend/src/PharmaCore.Api/appsettings.Development.example.json` to the ignored `appsettings.Development.json`; set a local `ConnectionStrings:PharmaCore` and never commit credentials.
3. From the repository root run `dotnet tool restore`, `dotnet restore backend/PharmaCore.slnx`, then apply migrations with `PHARMACORE_MIGRATION_CONNECTION_STRING` and `dotnet ef database update`.
4. Bootstrap the local owner once with `PHARMACORE_BOOTSTRAP_PASSWORD` and `dotnet run --project backend/src/PharmaCore.Api -- --bootstrap --username owner --display-name "مالك النظام"`. The password is one-time input and must be changed at first login.
5. Run `npm ci` from `frontend/`, then start the API on port 5080 and Vite on port 5173.
6. Use only verified disposable `pharmacore_test_*` PostgreSQL databases for integration tests. Normal development setup does not run demo/business seed scripts.
7. LocalDB analysis restores only an explicitly selected backup to an isolated database and marks the analysis copy read-only. Never point it at the live legacy server or modify original `.bak` files.

The frontend defaults to the Vite proxy and expects the API at `http://localhost:5080`. For a different origin, set `VITE_API_BASE_URL` in an ignored `frontend/.env.local` file.

The API uses PostgreSQL-backed opaque sessions in every environment. Configure the database and run the explicit Identity bootstrap command for a local owner account; no JWT signing key or anonymous settings write is required.
