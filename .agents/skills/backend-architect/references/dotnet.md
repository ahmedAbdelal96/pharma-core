# ASP.NET Core: stack notes, kernel map, EF Core guidance, verified gotchas

Read this when the project is .NET. Generic rules live in the other references; this is how they land in ASP.NET Core.

## Contents
1. Versions and what was verified
2. Bootstrapping a project
3. The kernel map
4. Gotchas we hit
5. Data access with EF Core / Dapper
6. Options, logging, resilience, jobs, versioning
7. Testing
8. Differences on .NET 9 / 10

---

## 1. Versions and what was verified
- Templates target **net8.0** and use only APIs available since .NET 8 (C# 12 primary constructors, `required`, collection expressions, `IExceptionHandler`, built-in rate limiter).
- **Verified** with the .NET 8 SDK: the kernel and a generated module build with 0 errors/0 warnings and were exercised over real HTTP: 401/403 problem bodies, envelope, validation shape, unknown-property rejection, duplicate and optimistic-concurrency 409s, pagination caps, sort whitelist, injection attempts, rate limit with `Retry-After`, health endpoints, security headers, audit entries with field-level changes.
- **Not compiled by the author** (NuGet unavailable in the sandbox): `Common/Integrations/JwtAuthentication.cs` (JwtBearer), `Common/Integrations/SwaggerSetup.cs` (Swashbuckle), and the `Tests/` project (xunit, Mvc.Testing). First step in a real project: `dotnet build && dotnet test`, fix package-version drift.

## 2. Bootstrapping a project
```
python scripts/scaffold.py init dotnet <dir> --namespace Company.Product
python scripts/scaffold.py module dotnet <dir> "Purchase Order"          # auto-registered in Program.cs
dotnet build && dotnet test
```
Then: fill `.backend/profile.md`, set `Jwt:Secret` via environment/user-secrets, replace the in-memory repository with EF Core/Dapper, add the first migration, replace `LoggerAuditWriter` with a DB writer.

## 3. The kernel map (`Common/`)
| File(s) | Responsibility |
|---|---|
| `Errors/AppException.cs`, `ErrorCodes.cs` | typed errors with stable codes |
| `Errors/GlobalExceptionHandler.cs` | `IExceptionHandler`: the only mapper; SQLSTATE mapping (walks `InnerException`), generic 500, one log line with traceId |
| `Errors/ProblemFactory.cs`, `ProblemJsonResult.cs` | the one problem shape; model-state errors sanitized into `errors[]` |
| `Http/RequestIdMiddleware.cs` | `X-Request-Id` in/out, `TraceIdentifier`, log scope |
| `Http/CurrentUser.cs` | `ICurrentUser` from validated claims (`sub`, `tid`, `permission`) |
| `Http/ResponseEnvelope.cs` | `{ data }` / `{ data, meta }` result filter; `SkipEnvelope` |
| `Pagination/*` | `PagedQuery`, `PagedResult<T>`, `CursorPage<T>`, `SortResolver` whitelist, `CursorCodec` |
| `Security/Permissions.cs` | `[HasPermission("x:y")]`, dynamic policy provider, handler (`*` = super admin) |
| `Security/ProblemAuthorizationResultHandler.cs` | 401/403 with the standard body (framework default is empty) |
| `Security/JwtOptions.cs` + `Integrations/JwtAuthentication.cs` | validated options (fail fast), pinned-alg JWT bearer, no claim remapping |
| `Audit/Audit.cs` | `AuditService`, `IAuditWriter`, `[Audit]` action filter, `AuditChanges.Compute`, `Redactor` |
| `Extensions/KernelExtensions.cs` | `AddCommonKernel` / `UseCommonPipeline`: controllers + JSON strictness, problem details, auth, rate limit, CORS, forwarded headers, security headers, health |

Pipeline order: forwarded headers -> request id -> exception handler -> security headers -> HSTS -> status-code pages -> CORS -> rate limiter -> authentication -> authorization -> docs -> endpoints (health endpoints are anonymous and exempt from rate limiting).

## 4. Gotchas we hit (do not rediscover them)
1. **`[Produces("application/json")]` on a controller** overrides the content type of problem results produced by MVC (model validation) with plain JSON. Model-validation failures use `ProblemJsonResult`, which bypasses it.
2. **Authorization failures have empty bodies by default.** `IAuthorizationMiddlewareResultHandler` (provided) writes the standard problem after the framework sets status and `WWW-Authenticate`.
3. **`AddProblemDetails` stamps its own `traceId`.** `CustomizeProblemDetails` overrides it with our request id and adds `code`/`timestamp` so framework-generated 404/405 look like ours.
4. **.NET 8 logs every handled exception** from `ExceptionHandlerMiddleware` as `fail:` with a stack, even expected 409s. Set that category to `None` in `appsettings.json` (our handler logs once, at the right level); .NET 9+ has `SuppressDiagnosticsCallback`.
5. **Unknown JSON properties** are ignored by default: set `UnmappedMemberHandling = Disallow` (done) to block mass assignment; sanitize the framework message (it names server types).
6. **`required` + `init` DTOs** make missing members a binding error; non-nullable reference types are implicitly `[Required]`.
7. **Invalid GUID in a `{id:guid}` route returns 404** (routing constraint), not 400. Acceptable; document it.
8. **`DbException.SqlState`** is available on the base class, so the handler maps Npgsql errors without referencing Npgsql.
9. **`Guid.CreateVersion7()` and `System.Threading.Lock` are .NET 9+**; the template uses `Guid.NewGuid()` and `object` locks on net8.
10. **Never block on async** (`.Result`, `.Wait()`): the audit script flags it. Pass `CancellationToken` through every async call so abandoned requests stop work.
11. **Partial/`PATCH` with `null`:** DTO members are nullable = "not provided"; clearing a field needs an explicit operation or JSON Merge Patch.

## 5. Data access with EF Core / Dapper
**EF Core + Npgsql (default choice for CRUD-heavy modules)**
- `DbContext` is **Scoped**; one per request. Repositories take it by constructor; services never see it. The service method is the transaction boundary: `await using var tx = await db.Database.BeginTransactionAsync(ct)` ... `SaveChangesAsync` ... `CommitAsync` (or rely on a single `SaveChanges` which is already atomic when everything is in one unit).
- Map to the conventions: `UseSnakeCaseNamingConvention()` (EFCore.NamingConventions) or explicit names, `timestamptz` <-> `DateTimeOffset` (UTC only; Npgsql rejects non-UTC offsets), `numeric(19,4)` <-> `decimal`, `uuid` <-> `Guid`.
- **Optimistic concurrency**: either Npgsql's `xmin` (`[Timestamp] uint Version` / `.UseXminAsConcurrencyToken()`; maps `DbUpdateConcurrencyException` to `VersionConflictException`) or an explicit `int version` column with `IsConcurrencyToken()` and `ExecuteUpdateAsync(... WHERE version = @v)`. Expose the version to clients either way.
- **Reads**: `AsNoTracking()`, project to DTOs with `Select(...)`, paginate in the query (`OrderBy(...).ThenBy(x => x.Id).Skip().Take()`), `AsSplitQuery()` for multi-collection includes, no lazy loading, `ExecuteUpdate/ExecuteDelete` for set-based changes. Never `ToList()` then page. Detect N+1 by logging SQL in development (`LogTo`, `EnableSensitiveDataLogging` only in dev).
- **Soft delete + tenancy**: global query filters (`HasQueryFilter(x => x.DeletedAt == null && x.TenantId == _tenant.Id)`) as the application layer; Postgres RLS behind it. Remember `IgnoreQueryFilters()` is a bypass to audit.
- **Migrations**: `dotnet ef migrations add Name`, **read the generated code and the script** (`dotnet ef migrations script --idempotent`), apply in the deploy pipeline with a DDL role, not at app startup in production. Apply expand/contract rules (database reference); `migrationBuilder.Sql("CREATE INDEX CONCURRENTLY ...", suppressTransaction: true)` for online indexes.
- **Unique/FK violations** surface as `DbUpdateException` with an inner `PostgresException`: the handler maps them; services keep friendly pre-checks.

**Dapper** for hot read paths, reports and bulk operations: parameterized SQL only (never string interpolation), explicit column lists, `NpgsqlDataSource` for pooling, `COPY`/`UNNEST` for bulk. Mixing EF (writes) and Dapper (reads) in the same module is fine when each repository documents which it uses.

## 6. Options, logging, resilience, jobs, versioning
- **Options**: bind sections to typed classes with `AddOptions<T>().BindConfiguration("Section").ValidateDataAnnotations().ValidateOnStart()`; secrets from environment/user-secrets/secret store; never inject `IConfiguration` into services.
- **Logging**: Serilog (`UseSerilog`, `RenderedCompactJsonFormatter`, `Enrich.FromLogContext`, `ReadFrom.Configuration`) or the built-in JSON console formatter; message templates not interpolation; `LoggerMessage` source generators on hot paths; redact via destructuring policies. Add OpenTelemetry (`AddOpenTelemetry().WithTracing/WithMetrics`, OTLP exporter).
- **Resilience**: `Microsoft.Extensions.Http.Resilience` (`AddStandardResilienceHandler()`) or Polly v8 for every outbound `HttpClient`: timeouts, retries with jitter on idempotent calls, circuit breaker. Typed clients via `IHttpClientFactory`.
- **Background work**: `BackgroundService` for simple loops; **Hangfire** or Quartz for scheduled/durable jobs (idempotent handlers, retry, dashboard locked down); MassTransit/Wolverine only when a broker is required. Outbox table + publisher worker for reliable events.
- **API versioning**: `Asp.Versioning.Mvc` when you need multiple live versions (templates use a literal `/api/v1`).
- **Validation**: DataAnnotations for shape; FluentValidation when rules grow (register validators, convert failures to `InvalidInputException`); business rules stay in services.
- **Mapping**: static `From()` methods or Mapster; avoid reflection-heavy mapping on hot paths.
- **Layering enforcement**: `NetArchTest.Rules` tests: Common must not depend on Modules; a module must not reference another module's Repositories/Entities; Controllers must not reference DbContext or repositories.
- **Health**: add `AddNpgSql(connectionString, tags: ["ready"])` (AspNetCore.HealthChecks.NpgSql) or a custom check running `SELECT 1`.
- **Rate limiting**: built-in `AddRateLimiter` (partition by user id, else IP); stricter named policies on login/reset (`[EnableRateLimiting("auth")]`); use a distributed limiter (Redis) with several instances.
- **Security**: `app.UseHsts()` in production, HTTPS redirection at the proxy, data protection keys persisted for multi-instance (cookies/antiforgery), `[RequestSizeLimit]` on upload endpoints, `Kestrel` limits (`MaxRequestBodySize`, header timeouts).

## 7. Testing
- `Tests/` is a separate xUnit project (scaffolded): `ApiFactory` (WebApplicationFactory with header-based test authentication and an in-memory audit writer), service tests, API matrix tests per module.
- Use **Testcontainers.PostgreSql** for integration tests: start one container per test run, apply migrations, reset between tests with Respawn or transaction rollback. Do not use EF's InMemory/SQLite providers for anything that touches constraints, SQL or concurrency.
- `TimeProvider` (built in since .NET 8) and an `IIdGenerator` abstraction make time and ids deterministic; `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`.
- Keep the header-based test authentication handler in the test project only.

## 8. Differences on .NET 9 / 10
- Set `<TargetFramework>` to the SDK's LTS; the code compiles unchanged.
- Use `Guid.CreateVersion7()` for ids; `System.Threading.Lock` for locks.
- Use `ExceptionHandlerOptions.SuppressDiagnosticsCallback` instead of the logging filter.
- Built-in OpenAPI (`Microsoft.AspNetCore.OpenApi`, `AddOpenApi()`) can replace Swashbuckle; keep the same security scheme and XML-doc approach, and generate `openapi.json` at build for the frontend types.
- Check release notes for changed defaults in Identity/JWT handlers when upgrading.
