# Products and Catalog Domain Model and Data Ownership

| Field | Value |
|---|---|
| Status | PROPOSED — READY FOR OWNER REVIEW |
| Owner | ProductsCatalog |
| Authority | Existing architecture contract, [business invariants](../../architecture/BUSINESS_INVARIANTS_AND_DATA_OWNERSHIP.md), [legacy discovery](01_LEGACY_DISCOVERY.md) |
| Implementation status | Design only; no entities or tables are being created |

## Ownership rule

The target model is a cleaner PostgreSQL replacement, not a copy of SQL Server tables. Every target record keeps a deterministic source mapping where needed. ProductsCatalog owns product identity and catalog meaning; LegacyImport owns staging and evidence; other modules consume public read contracts and own their own writes.

## Proposed bounded concepts

These are target concepts justified by the source evidence, not an implementation authorization.

| Concept | Owner | Evidence | Proposed responsibility | Explicitly not responsible for |
|---|---|---|---|---|
| Catalog product | ProductsCatalog | `Products` 33,551 rows and product identity/name/code fields | Canonical product record, source identity, names, preserved raw lifecycle flags, approved classification references | Stock, batches, sale posting, purchase totals |
| Product identifier | ProductsCatalog | Multiple code fields in `Products`; barcode-like fields and `barcode_temp` | Raw and normalized candidate identifiers with type/provenance/conflict status | Assuming a global unique barcode or choosing an arbitrary duplicate |
| Unit vocabulary | ProductsCatalog | `Product_units` 47 rows | Source unit labels/codes and approved vocabulary | Product conversion, stock quantity, fractional-unit policy |
| Product packaging definition | ProductsCatalog with Inventory validation | `product_unit*`, `product_sale_unit`, transaction unit fields | Product-specific packaging relationships only after evidence/owner approval | Inventing box/strip/tablet ratios or updating stock |
| Product classification reference | ProductsCatalog | `Product_groups`, `Product_description`, `Product_Dose` | Preserve source references and approved labels | Equivalence, therapeutic alternatives, legal classification without evidence |
| Company/manufacturer reference | ProductsCatalog candidate; supplier identity remains Purchases-owned | `Products.company_id` and `Companys` | Preserve company source identity and role classification | Equating `Companys` with `Vendor` or asserting manufacturer meaning |
| Product-supplier association | ProductsCatalog association read model; Purchases owns supplier lifecycle | `Product_Vendor` 6,092 and exact product/vendor joins | Preserve product/vendor link and raw commercial fields | Supplier balance, posting, or historical price effective dates not in source |
| Catalog commercial input | ProductsCatalog candidate | Product and product/vendor price/discount fields | Display/review source prices and approved current catalog inputs | Authoritative historical sale price, purchase cost, tax, valuation |
| Source mapping/reconciliation record | LegacyImport | Every relevant source table and key | Source table/key, mapping run, transform version, reject reason, reconciliation result | Business ownership or silent defaulting |

## Identity proposal

The canonical identity is a new application identity plus a source identity tuple:

`(source_system, source_table, source_primary_key)` → `catalog_product_id`

`Products.product_id` is preserved as a source key. It is not reused as the PostgreSQL primary key, and it is not a merge key across systems. Product names, codes, and company names are alternate evidence, never automatic identity proof.

The model must support multiple identifiers per product, raw and normalized values, identifier kind, provenance, collision status, and historical validity. A unique constraint on a code or barcode is allowed only after a scoped collision profile and owner decision. Blank values are not identifiers.

## Unit and packaging boundary

The source exposes a unit vocabulary and several unit-like numeric fields, but the evidence does not prove which field is a conversion factor, which is a selected sale unit, or whether the values are global/product-specific/transaction-specific. Therefore:

1. preserve all raw unit fields and source references;
2. model a conversion as an approved product-specific relation with source evidence and validity, not as a hard-coded ratio;
3. do not allow Inventory/Purchases/Sales to post quantity through an unresolved conversion;
4. represent unresolved or non-integral values as an explicit mapping exception, never by rounding silently;
5. define a base stock unit, partial-pack policy, rounding, and reconciliation only after targeted aggregate profiling and pharmacy owner approval.

## Cross-module ownership

| Consumer | ProductsCatalog public read contract | Consumer owns |
|---|---|---|
| Inventory | Resolve product; read approved packaging/unit identity; validate a source product reference; display names/codes | Batches, expiry, balances, movements, adjustments, transfers, shortage state |
| Purchases | Resolve product; read supplier associations and approved unit options; capture catalog snapshot inputs | Supplier document, purchase-line quantity/cost/discount/bonus/tax snapshots, posting and return intent |
| Sales | Resolve exact/ambiguous product/barcode; read approved sellable unit options and display identity | Cart, sale-line price/discount/quantity snapshots, payment, posting, return/reversal |
| Reports | Read product identity and source mapping with freshness/evidence metadata | Metric definition, query/read model, reconciliation view |
| LegacyImport | Submit staged source identity/mapping candidates and receive validation outcomes | Run IDs, transforms, rejects, counts, key coverage, rerun idempotency |

## Public in-process contract shape

The future contract should be narrow and typed, not internal HTTP or a generic repository:

- `ResolveProductByIdentifier` → `NoMatch`, `SingleMatch`, or `AmbiguousMatches` with source/product IDs and display-safe identity;
- `SearchCatalog` → server-paginated product summaries with stable sort and evidence/lifecycle indicators;
- `GetProductIdentity` → names, source IDs, approved codes, identifier conflicts, and references;
- `GetApprovedUnitOptions` → only approved unit definitions with conversion status and source evidence;
- `ValidateProductReference` → deterministic validation for a staged historical line without changing stock or a transaction;
- `GetCatalogSnapshotForTransaction` → immutable input for Purchases/Sales to store on their own line, never a live pointer for historical totals.

All contracts return explicit ambiguity and unresolved states. They do not expose EF entities, allow callers to write Products, or calculate stock/money/expiry. Inventory remains the only owner of stock balances and movement effects; its separate study documents the legacy snapshot/movement uncertainty and required conversion-validation boundary.

## Lifecycle and audit

The target may have a lifecycle such as draft, active, retired, and migration-rejected only after owner approval. Raw `active`/`deleted` values remain separate fields until their meaning is verified. Every correction records actor, time, reason, source mapping, and concurrency token. Referenced products are retained for history; a future merge is a reviewed mapping operation, not deletion.
