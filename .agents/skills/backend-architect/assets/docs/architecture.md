# Architecture

> Keep this short and true. Update it in the same change that alters the architecture.

## Style
Modular monolith. Each module owns its data and exposes only its service. Shared kernel in `common/`.

## Request flow
request -> request-context -> throttle -> authenticate -> authorize -> validate -> controller -> service -> repository -> database
response <- envelope <- (audit) <- service result. Errors -> one global filter -> problem+json.

## Modules
| Module | Owns | Depends on |
|---|---|---|

## Data
Database: PostgreSQL. Migration tool: <tool>. Naming: snake_case. IDs: <uuid v7 | bigint>. Money: numeric(19,4) + currency code.

## Cross-cutting decisions
See `docs/adr/`.

## Operations
Environments, health endpoints (/health/live, /health/ready), log format, how to run migrations, how to roll back.
