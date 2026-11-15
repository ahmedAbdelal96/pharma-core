# ASP.NET Core 10 implementation notes

## Project and runtime

PharmaCore targets .NET 10 in one Web SDK project. Use the existing namespaces, nullable reference types, implicit usings, solution, and package versions. Do not initialize another solution or introduce .NET 8 assumptions.

## Controllers and modules

Place controllers under Modules/<Feature>/Controllers/. Use [ApiController], explicit routes, explicit DTOs, and the existing authorization policy conventions. Keep actions thin and pass CancellationToken.

Place focused application rules in Modules/<Feature>/Services/. Inject PharmaCoreDbContext directly when it is the clearest solution; add a repository only for a real boundary or reusable query. Register concrete services through the module's DependencyInjection.cs.

## Common and infrastructure

Use the existing Common/Middleware/, Common/Exceptions/, Common/Authorization/, and pagination primitives. Do not replace them with response envelopes, a new request-id header, or another exception framework.

Use Infrastructure/Database/ for the DbContext, Npgsql setup, configurations, migrations, and design-time factory. Do not expose entities from controllers.

## Auth and configuration

AddCommonServices owns the JWT foundation and AuthPolicies.ProtectedApi. In Development the technical Platform policy may permit anonymous access; outside Development a signing key is required and protected endpoints require authentication. Do not invent user/role/login flows.

## Verification

Use dotnet format, dotnet build, dotnet test, the isolated PostgreSQL integration environment, scripts/check-architecture.ps1, and relevant API/E2E checks. Treat compiler, analyzer, database, authorization, and browser checks as separate evidence.

