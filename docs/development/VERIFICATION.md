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
| Backend tests | `dotnet test backend/PharmaCore.slnx --no-build` | PASS; 6 passed, 0 failed |
| Frontend typecheck | `npm run typecheck` | PASS |
| Frontend lint | `npm run lint` | PASS |
| Frontend tests | `npm test -- --run` | PASS; 2 tests passed |
| Frontend build | `npm run build` | PASS; Vite production bundle generated |
| Migration apply | `dotnet dotnet-ef database update ...` | PASS; database already up to date |
| PostgreSQL integration | `PHARMACORE_TEST_CONNECTION_STRING=... dotnet test ...` | PASS; 4 integration tests passed against isolated PostgreSQL |
| Playwright smoke | `npm run test:e2e` | PASS; Chromium smoke test passed |
| Architecture guard | `scripts/check-architecture.ps1` | PASS |
| Architecture rejection fixtures | `scripts/test-architecture.ps1` | PASS; alias, relative, circular, and backend Common violations rejected |
| Live API status | `GET /health`, `GET /api/platform/status`, Swagger JSON | PASS; API 200, connected PostgreSQL, Swagger 200 |

The integration and live checks used an isolated temporary PostgreSQL 17 instance on port 55432. The Browser plugin was not available, so Playwright Chromium was used for browser verification.

## Corrective assignment record

### Corrected issues

- Platform status now uses the centralized `ProtectedApi` policy. Development permits the technical endpoint for local foundation work; non-Development environments require authenticated JWT access.
- Production startup still fails when `Authentication:Jwt:SigningKey` is missing, and this behavior is covered by a unit test.
- Platform installation metadata is read explicitly with a bounded query. Missing or duplicate records are logged server-side and returned as safe `503 ProblemDetails` without database internals.
- Runtime environment reporting now comes from the actual hosting environment; the persisted environment column remains for migration compatibility but is no longer authoritative for runtime status.
- Shared shadcn/ui primitives and the `cn` utility now live under `frontend/src/common/`, matching the approved architecture. The unused pass-through `RouteGuard` was removed.
- Architecture checks now cover controller ownership, Common-to-module dependencies, module private implementation imports, frontend alias and relative private imports, shared UI placement, and circular frontend dependencies.

### Remaining limitations

- The complete authentication/login/role workflow remains intentionally unimplemented pending approved pharmacy-specific requirements.
- The Platform endpoint is anonymous only in Development through the centralized authorization policy; production requires a configured JWT signing key and authenticated caller.
- The temporary PostgreSQL test server is local-only and is stopped after verification.
