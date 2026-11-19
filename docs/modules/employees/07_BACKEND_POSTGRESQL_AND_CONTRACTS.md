# 07 — Employees Backend, PostgreSQL, and Contracts

**Status:** IMPLEMENTED APPLICATION CONTRACT — IMPORT/CUTOVER OWNER APPROVAL REQUIRED

## Proposed ownership

The existing single ASP.NET Core runtime and one PostgreSQL DbContext remain the platform boundary. Future Employees code belongs under `Modules/Employees` with thin controllers, an owning service, DTOs, entity configurations under `Infrastructure/Database/Configurations/Employees`, and one module registration entry point. Do not add a generic repository or a second data source.

The current scaffolded entity is evidence, not a complete business contract: `Id`, nullable `LegacyEmployeeId` (`long`), code, Arabic/English names, phone, hire date, boolean `IsActive`, optional `UserAccountId`, and audit timestamps. Before implementation, replace the ambiguous boolean with the approved employment status contract and document the migration behavior; do not introduce an Employee `Locked` state.

## Contract shape

List/detail responses must use explicit projections, pagination, stable sorting, server-side filters, and field-level sensitive projections. A public Identity read contract supplies account-link/status summary. Employee mutations use optimistic concurrency. The approved provider design is an EF shadow `uint` generated-on-add/update concurrency token mapped by Npgsql 10.0.2 to internal PostgreSQL `xmin`; no physical `xmin` column or obsolete provider API is allowed.

The approved application slice now exposes `/api/employees` with paginated list/detail, jobs, account summaries, create/edit, lifecycle, link/unlink, and employee history endpoints. Controllers remain thin; Employees owns employment/job state and Identity owns account lifecycle. The API intentionally does not expose credentials, password hashes, raw legacy flags as operational status, or synthetic job data.
