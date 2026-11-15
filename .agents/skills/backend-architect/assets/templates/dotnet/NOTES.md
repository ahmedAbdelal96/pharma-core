# .NET foundation: what is verified and what to do first

## Layout
- `Common/` shared kernel: errors, problem details, envelope, pagination, permissions, audit, request id, edge protection.
- `Modules/<Name>/` one folder per feature: Controllers, Services, Repositories, Entities, Dtos (+ errors, permissions, README).
- `Tests/` xUnit project (service tests + API tests through WebApplicationFactory).

## Verification status of these templates
Built with the .NET 8 SDK and exercised over real HTTP (401/403 problem bodies, envelope, validation shape, unknown-property
rejection, duplicate/optimistic-concurrency conflicts, pagination caps, sort whitelist, injection attempt, rate limit with
Retry-After, health endpoints, security headers, audit entries with field changes).

NOT compiled or executed by the author (they need NuGet packages that were not reachable):
- `Common/Integrations/JwtAuthentication.cs` (Microsoft.AspNetCore.Authentication.JwtBearer)
- `Common/Integrations/SwaggerSetup.cs` (Swashbuckle.AspNetCore)
- the whole `Tests/` project (xunit, Microsoft.AspNetCore.Mvc.Testing)

Your first steps: `dotnet build`, `dotnet test`. If a package version drifted, fix it there. Everything else is framework-only.

## Before production
1. Replace the in-memory repository of each module with EF Core (Npgsql) or Dapper, register it as Scoped, add the migration.
2. Replace `LoggerAuditWriter` with a database writer (append-only `audit_logs`).
3. Supply `Jwt:Secret` from environment/secret store (>= 32 chars). The app refuses to start without it.
4. On .NET 9+: use `Guid.CreateVersion7()` for ids and `ExceptionHandlerOptions.SuppressDiagnosticsCallback` instead of the
   log filter for `ExceptionHandlerMiddleware` in appsettings.json.
5. Add readiness checks (`AddCheck(..., tags: ["ready"])`) for the database and other dependencies.
