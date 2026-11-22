# PharmaCore development setup

The root `README.md` is the quick-start guide. This document records the non-negotiable local setup boundaries.

1. Create a dedicated PostgreSQL development database for PharmaCore. Ordinary application development does not require a legacy runtime, but legacy compatibility investigation is mandatory before designing a corresponding module and must use only a dated, isolated, read-only SQL Server restore.
2. Copy `backend/src/PharmaCore.Api/appsettings.Development.example.json` to the ignored `appsettings.Development.json` and configure `ConnectionStrings:PharmaCore` for local Development. The real development file is intentionally not tracked; keep credentials out of Git and use environment variables or user secrets for shared/production-like environments.
3. Apply EF Core migrations with the repository-local `dotnet-ef` tool.
4. Start the API on port 5080 and the Vite frontend on its reported local port.
5. Run unit, integration, frontend, and Playwright checks separately so skipped or blocked checks remain visible.

The frontend defaults to the Vite proxy and expects the API at `http://localhost:5080`. For a different origin, set `VITE_API_BASE_URL` in an ignored `frontend/.env.local` file.

The API uses PostgreSQL-backed opaque sessions in every environment. Configure the database and run the explicit Identity bootstrap command for a local owner account; no JWT signing key or anonymous settings write is required.
