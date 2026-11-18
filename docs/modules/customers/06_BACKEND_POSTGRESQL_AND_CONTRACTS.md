# Customers — Backend, PostgreSQL, and Cross-Module Contract Candidates

## Design status

The concepts below are candidates for a later approved implementation. This assignment creates no entity, EF configuration, migration, endpoint, or service. The target remains one ASP.NET Core modular monolith and one PostgreSQL DbContext.

## Candidate ownership model

| Concept | Owner | Candidate data and rules | Evidence gate |
|---|---|---|---|
| Customer identity | Customers | Generated target ID, source mapping, approved display identity, lifecycle, concurrency token | Duplicate/identity policy D-036/D-037 |
| Source mapping | LegacyImport with Customers public import contract | Source system/table/key, raw reference classification, mapping/reject/defer reason, import run | Deterministic source tuple and rerun policy |
| Contact profile | Customers | Minimal approved contact fields, null/blank preservation, privacy classification | Privacy/search policy and retention |
| Classification reference | Customers | Source class/area IDs and provenance; no hidden discount/credit meaning | D-039/D-040 |
| Eligibility policy | Customers | Approved customer selection/credit/contract result, not a balance | Product and CashFinancial contract approval |
| Duplicate review | Customers | Candidate pair, evidence type, decision, survivor, actor, reason, review timestamp | D-037 and authorization review |
| Historical attribution | Sales/LegacyImport | Immutable customer attribution snapshot and source reference | Sales contract and reconciliation gate |

## Identifier and constraint candidates

- Generate a target identity; preserve `Customer.customer_id` in a source mapping table keyed by `(source_system, source_table, source_id)`.
- Do not use raw `0` as a target customer key. Represent walk-in as an explicit attribution value owned by Sales.
- Do not make customer code, phone, mobile, or name globally unique until scope, normalization, privacy, and duplicate policy are approved.
- Enforce optimistic concurrency on editable customer profile state and unique source mappings; duplicate review is an explicit workflow, not a database-side merge.
- Keep historical snapshots immutable and separate from the current customer profile.
- Use PostgreSQL `decimal` with explicit precision only for an approved financial contract; Customers does not store an independently editable balance.
- Use date-only/UTC policy only after the relevant field semantics are approved; preserve source timestamp/blank states during migration.

## API contract candidates

Future endpoints, if approved, use the existing direct DTO and `PagedResult<T>` conventions, `/api/<module>` routes, ProblemDetails, cancellation tokens, and correlation ID. Candidate operations are:

- paginated customer search with allowlisted filters/sorts;
- create/update with validation and concurrency token;
- read detail with privacy-safe fields and source/reconciliation state;
- request duplicate review and approve/reject with explicit permission;
- read eligibility/financial summary through public contracts, never direct EF access;
- read historical customer attribution through Sales/Reports contracts.

Controllers remain thin; service rules stay in Customers. No generic repository, mediator, event bus, cross-module private entity import, or internal HTTP call is justified by this discovery.

## Authorization, audit, and privacy

- Backend authorization is authoritative for search, read, create, edit, retire, duplicate review, import review, and financial-summary access.
- Audit records actor, action, target/source reference, reason, result, correlation ID, and concurrency outcome without logging contact values or account amounts unnecessarily.
- Object-level access must prevent a user from inferring a protected customer's existence through 404/403 differences where policy requires concealment.
- Query projections select only fields needed for the caller; all lists paginate in SQL with stable ordering.

## Public cross-module contracts

Customers publishes identity resolution and eligibility results. Sales publishes immutable document/attribution facts. CashFinancial publishes reconciled balance/credit/payment results. Reports publishes read-only reconciled views. Identity/Employees publishes actor/authorization context. LegacyImport publishes staged source and reconciliation contracts. No module writes another module's private tables or maintains a second financial truth.
