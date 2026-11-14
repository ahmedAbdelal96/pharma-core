# PharmaCore agent guidance

Before changing this repository, every future development agent must read the authoritative architecture contract:

`docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`

The contract governs module ownership, dependency direction, the single ASP.NET Core runtime project, PostgreSQL/EF Core infrastructure, frontend module boundaries, security foundations, testing, and legacy-data protection. Do not modify that contract to justify an implementation shortcut.

## Repository rules

- Use the official product name `PharmaCore` in namespaces, project names, metadata, and documentation.
- Keep backend business behavior inside the owning module. Controllers stay thin; services own business logic; repositories are added only when they provide real value.
- Keep `Infrastructure/Database` responsible for DbContext, EF configurations, PostgreSQL setup, and migrations. Keep entities in their owning modules.
- Keep `Common` genuinely cross-cutting. Do not add generic base services, generic repositories, mediator/CQRS, queues, Redis, or microservices without an approved and measured need.
- Add one `DependencyInjection.cs` registration entry point per implemented module and keep `Program.cs` a short composition root.
- Keep frontend route/page/component/hook/service/type ownership inside modules; share only genuinely reusable code in `common/`.
- PostgreSQL is the application source of truth. Do not use EF Core InMemory as a substitute for integration tests.
- Never connect development code to the live legacy pharmacy database. Never commit `.bak` files, real pharmacy data, passwords, tokens, or production connection strings.
- Run the relevant backend and frontend checks before claiming a change is complete, and report anything not executed.

The current foundation intentionally contains only the approved technical `Platform` module. Products, Inventory, Sales, Purchases, Reports, LegacyImport, and pharmacy-specific authentication workflows require separate approved requirements.
