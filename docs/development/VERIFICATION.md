# PharmaCore verification record

This file is intentionally evidence-based. Update it only with commands that were actually run and their observed result.

## Baseline

- .NET SDK: 10.0.402
- Node.js: 24.15.0
- PostgreSQL services detected locally: 17 and 18
- `psql` is not on PATH; PostgreSQL binaries are installed under `C:\Program Files\PostgreSQL\<version>\bin`.

## Required checks

| Check | Command | Result |
|---|---|---|
| Backend format | `dotnet format backend/PharmaCore.slnx --verify-no-changes --no-restore` | PASS |
| Backend build | `dotnet build backend/PharmaCore.slnx --no-restore` | PASS; 0 warnings, 0 errors |
| Backend tests | `dotnet test backend/PharmaCore.slnx --no-build` | PASS; 2 passed, 0 failed |
| Frontend typecheck | `npm run typecheck` | PASS |
| Frontend lint | `npm run lint` | PASS |
| Frontend tests | `npm test -- --run` | PASS; 2 tests passed |
| Frontend build | `npm run build` | PASS; Vite production bundle generated |
| Migration apply | `dotnet dotnet-ef database update ...` | PASS; database already up to date |
| PostgreSQL integration | `PHARMACORE_TEST_CONNECTION_STRING=... dotnet test ...` | PASS; real PostgreSQL test passed |
| Playwright smoke | `npm run test:e2e` | PASS; Chromium smoke test passed |
| Architecture guard | `scripts/check-architecture.ps1` | PASS |
| Live API status | `GET /health`, `GET /api/platform/status`, Swagger JSON | PASS; API 200, connected PostgreSQL, Swagger 200 |

The integration and live checks used an isolated temporary PostgreSQL 17 instance on port 55432. The Browser plugin was not available, so Playwright Chromium was used for browser verification.
