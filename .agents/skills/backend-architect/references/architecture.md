# PharmaCore backend architecture

This reference supplements the approved contract at docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md. It describes decisions already made in this repository; it is not a generic project template.

## Structure

    backend/src/PharmaCore.Api/
    ├── Common/                    # cross-cutting only
    ├── Extensions/                # shared service registration
    ├── Infrastructure/Database/  # one DbContext, mappings, migrations
    ├── Modules/<Feature>/         # owning module
    │   ├── Controllers/
    │   ├── Services/
    │   ├── Interfaces/
    │   ├── DTOs/
    │   ├── Entities/
    │   └── DependencyInjection.cs
    ├── Program.cs
    └── PharmaCore.Api.csproj

The project has one runtime .csproj. Tests may be separate projects. Do not add Domain/Application/Infrastructure projects, microservices, or generic framework layers.

## Ownership and dependencies

    HTTP controller -> module service -> DbContext or useful repository -> PostgreSQL
                                  \-> another module's approved public contract

Controllers stay thin. Services own rules and orchestration. A repository is optional and must solve a real query/reuse/testability problem. Common code never imports a module. A module never imports another module's private controller, repository, or implementation service. The architecture check script provides lightweight enforcement; it is not compile-time isolation.

Entities stay in the owning module. EF configurations and migrations stay in Infrastructure/Database. Public API payloads use explicit DTOs.

## DI and composition

Each implemented module owns one DependencyInjection.cs. Program.cs composes services, middleware, CORS, authentication/authorization, health, Swagger in Development, and controllers. Do not move feature registration into Common or Program.cs.

## Transactions and integrity

Use a service-owned transaction for a multi-table business write. Keep it short and do not call remote systems inside it. Use database constraints and unique indexes as the final correctness boundary. Add optimistic concurrency or idempotency only when the approved workflow needs them.

## Adding a module

Before coding, confirm the approved use case, actors, contract, data ownership, invariants, and error behavior. Add only the folders and files the feature needs. Register the module, add a migration when schema changes, add unit/integration tests, and update docs. Do not create empty future modules.

