# Products and Catalog Backend and Database Contracts

| Field | Value |
|---|---|
| Status | IMPLEMENTED PACKAGING CONTRACT — LEGACY CONVERSION STILL GATED |
| Architecture | One ASP.NET Core runtime, module-owned entities, one DbContext, centralized EF configuration/migrations |
| Implementation status | Products identity plus packaging/unit entities, API, PostgreSQL migration, permissions, audit, exact preview, and public Inventory reader are implemented |
| Dependencies | Inventory, Purchases, Sales consume narrow public in-process read contracts |

## Design constraints

ProductsCatalog must remain a module in the existing modular monolith. Controllers, services, DTOs, EF entities, and configurations are future implementation concerns and must follow the canonical module blueprint. No generic repository, CQRS/mediator layer, microservice, queue, or legacy SQL Server connection is justified by this discovery.

PostgreSQL is the future runtime source of truth. The source backup is evidence for a deterministic import, not a runtime dependency or a schema to mirror.

## Candidate target concepts and fields

| Target concept | Candidate fields | Requiredness/constraint posture | Source mapping |
|---|---|---|---|
| `CatalogProduct` | New UUID; source system/table/key; Arabic/English name; scientific-name raw value; notes; raw lifecycle/flag values; approved classification refs; created/updated actor and time; concurrency token | Source tuple unique; names may remain nullable until business rule; do not make raw codes globally unique | `Products.product_id`, names, scientific name, flags, refs, audit fields |
| `ProductIdentifier` | Product UUID; kind; raw value; normalized value; source field; provenance; conflict/review state; optional validity | Unique only within an approved scope; blank values excluded; collision records retained | `product_code`, `product_fast_code`, `product_int_code`, `product_int_code1..14`, `product_print_barcode`, `barcode_temp` evidence |
| `UnitDefinition` | Source unit ID/code/name; approved label; lifecycle/raw values | Source unit ID unique within source; no conversion invariant until approved | `Product_units` |
| `ProductPackagingDefinition` | Product UUID; unit references; conversion numerator/denominator or opaque source values; approval/evidence state | Conversion must pass positive/integer/fraction policy only after owner decision; unresolved values cannot be used for posting | `product_unit1..3`, `product_unit1_2`, `product_unit1_3`, `product_sale_unit`, transaction unit fields |
| `ProductClassificationReference` | Product UUID; reference kind; source ID; display label; evidence state | Separate group/description/dose kinds; no accidental merging | `group_id`, `pd_id`, `Product_groups`, `Product_description`, `Product_Dose` |
| `ProductCompanyReference` | Product UUID; source company ID; role/status/evidence | Do not call manufacturer, distributor, or owner until verified | `Products.company_id`, `Companys` |
| `ProductSupplierAssociation` | Product UUID; source vendor ID; vendor code; raw buy/sell/tax/discount inputs; provenance | No effective-date claim without a source field; supplier lifecycle owned by Purchases | `Product_Vendor`, `Vendor` |
| `CatalogCommercialInput` | Product/association scope; raw sale/cost/tax/discount values; source field; observed time/evidence | Decimal policy and authority must be approved; not historical transaction truth | `Products`, `Product_Vendor`, price/change tables |

These are bounded design concepts, not a final migration schema. A field is not added merely because a legacy column exists; a relevant source field is preserved, rejected, or deferred with a written decision.

## Identifiers and constraints

- Use a new PostgreSQL application identity; preserve `legacy_source_system`, `legacy_source_table`, and `legacy_source_id` for deterministic reconciliation.
- Do not make `product_code`, `product_fast_code`, `product_int_code`, or `product_print_barcode` globally unique before aggregate collision analysis.
- Store raw identifier values and normalized lookup values separately; normalization must be deterministic, reversible to the raw value, and documented for Arabic/Latin/leading-zero handling.
- Treat empty/whitespace values as missing for lookup purposes only after preserving the raw value. Do not silently convert them to `NULL` in migration evidence.
- Add foreign keys only for target relationships whose source/owner mapping is approved. The absence of a legacy FK is not evidence against a target FK, and a name match is not evidence for one.
- Use optimistic concurrency for mutable catalog records according to the existing Npgsql/EF Core contract; never overwrite a concurrent correction silently.

## Search and indexing

The future implementation should use database-level filtering, stable ordering, and bounded pagination. Candidate indexes are:

- normalized Arabic/English name search appropriate to measured PostgreSQL query plans;
- exact normalized identifier lookup with conflict-aware result handling;
- source tuple lookup for import/reconciliation;
- approved classification/supplier filters;
- audit/lifecycle filters only when the workflow requires them.

Index choice must be measured against realistic catalog data. Do not add a broad search engine, cache, or full-text infrastructure before query evidence requires it.

## Contract shape and errors

Future endpoints, if approved, use the existing `/api/<module>` direct DTO contract, `ProblemDetails`, correlation ID, backend authorization, and SQL pagination. The module service owns rules; controllers remain thin. Proposed business outcomes include:

- `200` for a search/detail result;
- `201` for an approved create;
- `400` for malformed input;
- `401`/`403` for authentication/permission boundaries;
- `404` for unavailable authorized records;
- `409` for duplicate/concurrency conflicts;
- `422` only for an approved valid-but-unperformable catalog rule.

No endpoint is authorized by this document.

## Read contracts for dependent modules

Use public in-process interfaces owned by ProductsCatalog. They return immutable DTOs/records and explicit result states. Inventory, Purchases, and Sales must not reference ProductsCatalog EF entities or private services.

| Contract | Consumers | Required result |
|---|---|---|
| Search/resolve by identifier | Sales, Purchases, Inventory | No match / one match / ambiguous matches; stable source/product identity |
| Product identity lookup | All dependent modules | Names, source ID, approved codes, lifecycle/evidence state |
| Approved unit options | Inventory, Purchases, Sales | Only approved definitions; unresolved conversion clearly excluded |
| Historical reference validation | LegacyImport, Purchases, Sales, Inventory | Deterministic source product resolution with reject reason when unavailable |
| Transaction snapshot | Purchases, Sales | Catalog values copied into the owning line snapshot at document time |

ProductsCatalog exposes no stock mutation, sale posting, purchase posting, payment, batch allocation, or price-calculation command to these consumers.

## Implemented packaging contract

The implemented files are under `backend/src/PharmaCore.Api/Modules/ProductsCatalog/` and `frontend/src/modules/products-catalog/`.

- `GET /api/products/units` and `POST /api/products/units` manage the source-aware unit dictionary.
- `GET /api/products/{productId}/packaging` returns the latest approved definition (or the requested version); history is paged at `/packaging/history`.
- `POST /api/products/{productId}/packaging` creates a new draft version. Levels are ordered 1–3, level 1 must have factor `1`, and active units are explicit IDs rather than name matches.
- `POST /api/products/{productId}/packaging/{definitionId}/approve` requires a PostgreSQL `xmin` concurrency token and a reason. It supersedes the old approved version and records `PRODUCT_PACKAGING_APPROVED` audit evidence.
- `POST /api/products/{productId}/packaging/preview` uses the invariant `units_per_reference_unit = units at this level per one level-1 unit`, so conversion is `quantity × toFactor ÷ fromFactor`. Independent examples are `1 علبة = 3 شرايط`, `1 علبة = 30 قرص`, `1 شريط = 10 أقراص`, `10 أقراص = 1 شريط`, `1 شريط = 1/3 علبة`, and `1 قرص = 1/30 علبة`. Same-level conversion is identity and reverse conversions preserve the exact rational result.
- Packaging request quantities/factors cross the React/API boundary as decimal text; the backend/PostgreSQL authoritative values remain `decimal`/`numeric`. Responses return decimal results as text or an explicit exact numerator/denominator pair. `EXACT_RATIONAL` is never silently rounded and does not authorize stock posting.
- `POST /api/products/{productId}/packaging/preview` returns `EXACT` when a decimal is exact and `EXACT_RATIONAL` with numerator/denominator when it is not. No silent rounding is allowed.
- Creating a draft never replaces the approved reader version. The UI selects the returned draft explicitly, approvals use that draft's own `xmin` token, history pagination requests the selected server page, and competing approvals return `409` while preserving the single approved version.
- Inventory reads only `IProductPackagingReader.GetApprovedSnapshotAsync`; it does not write or infer stock. Approved packaging is a reference snapshot and does not change `NOT_ESTABLISHED` stock status.

Legacy rows remain `VERIFIED` only as reported aggregate observations, `INFERRED` where the report supports a factor interpretation, and `UNKNOWN` until the guarded SQL script runs on an isolated read-only LocalDB restore. No automatic legacy import is enabled by this contract.

## Security, audit, and observability

Backend authorization protects create/edit/retire, identifier resolution where sensitive, and migration evidence. Audit records actor, action, before/after or source evidence, reason, correlation ID, and outcome without logging credentials or full sensitive pharmacy records. Errors expose safe ProblemDetails only. Product APIs, when implemented, require object-level access checks and concurrency tests.
