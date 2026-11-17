# Products and Catalog Migration and Reconciliation

| Field | Value |
|---|---|
| Status | PROPOSED — READY FOR OWNER REVIEW |
| Authority | [migration strategy](../../database/migration-and-reconciliation-strategy.md), [mapping matrix](../../database/sqlserver-to-postgresql-mapping.md), [legacy discovery](01_LEGACY_DISCOVERY.md) |
| Import status | No production import authorized or executed |
| Reconciliation principle | Every source row is transformed, preserved, rejected, or deferred with evidence |

## Migration ordering

1. Capture a dated, isolated, read-only source restore and run the existing inventory/data-quality checks.
2. Load source metadata and raw staging rows with a run ID and source tuple. Do not expose raw records in Git.
3. Stage lookup/reference candidates: `Product_units`, `Product_groups`, `Product_description`, `Product_Dose`, `Companys`, and `Vendor`, keeping company/vendor roles separate.
4. Stage `Products` by `product_id`, preserving all names, code fields, flags, price fields, unit-like values, refs, nulls, blanks, and audit values.
5. Create identifier candidates from every code/barcode-like source field, recording raw field provenance and collision status. Do not enforce an unverified global uniqueness rule.
6. Stage `Product_Vendor` associations and retain raw commercial fields without inventing effective dates or supplier role semantics.
7. Publish validated product identity mappings for dependent history. Inventory stages `Product_Amount` and change/update structures; Purchases/Sales stage their own lines and snapshot values.
8. Reconcile dependent references before any opening balance, purchase, sale, or return posting. `Back_Sales_details` remains Sales-owned return evidence and needs quantified header/original-line linkage.
9. Produce accepted, rejected, deferred, orphan, collision, and unresolved-semantic reports. Cutover requires owner approval and a rollback plan.

## Field mapping decisions

| Legacy source | Target decision | Status/rule |
|---|---|---|
| `Products.product_id` | `legacy_source_id` on the product mapping | Preserve exactly; do not use as new PK or merge key |
| Product Arabic/English/scientific names | Catalog identity fields plus raw provenance | Preserve null/blank distinction; do not deduplicate by name |
| All product code fields | Identifier candidates with field kind/provenance | Preserve every field; blank and duplicate values become review evidence |
| `product_print_barcode` | Barcode candidate only | Integer storage does not prove barcode semantics; preserve raw value and leading-zero risk |
| `company_id`/`Companys` | Company reference candidate | Preserve source ID; role manufacturer/distributor/owner remains open |
| `group_id`, `pd_id`, `Product_groups`, `Product_description` | Separate classification/reference candidates | Do not merge group and description or translate semantics from names alone |
| `Product_Dose` | Dose reference candidate | Preserve source vocabulary; do not equate with dosage form or active ingredient |
| `product_unit*`, `Product_units`, `product_sale_unit` | Raw unit/packaging evidence plus unresolved mapping | No ratio, base unit, or fractional policy is invented |
| Product and product/vendor price/discount fields | Raw decimal-compatible staging plus approved catalog inputs | No current-price or valuation authority until approved; no default zero for missing values |
| `Product_Vendor` | Product/supplier association | Exact candidate joins are preserved; Purchases owns supplier lifecycle and posting |
| `Product_Amount` and change/update tables | Inventory-owned source records | Products validates references; it does not migrate balances or movements |
| Purchase/sale/return detail product references | Owning document modules retain line snapshots and source IDs | Product mapping is a prerequisite; historical line values are not re-read from current catalog |
| `barcode_temp`, online copies/change tables | Preserve/defer according to workflow evidence | Do not promote temporary/sync structures to product truth |

## Reject and defer rules

Reject or quarantine a row when:

- the source primary key is missing or duplicated within its source table;
- a product line references a missing product and no approved deterministic mapping exists;
- an identifier collision cannot be resolved within the approved scope;
- a unit/packaging value cannot be interpreted without a conversion decision;
- company/vendor identity or role is ambiguous and the target constraint would invent a relationship;
- a price/quantity/date value is invalid for its target precision or business meaning;
- a deleted/active flag cannot be mapped without changing historical traceability;
- a historical line would be forced to use today's mutable product name, price, unit, or status.

Rejected rows remain queryable in isolated migration evidence with raw values, reason code, source tuple, and mapping-run ID. A deferred zero-row structure is still recorded; zero rows do not justify deleting the source table from the migration manifest.

## Idempotency and rerun

The deterministic idempotency key is `(source_system, source_table, source_primary_key, mapping_version)`. Re-running a mapping updates the same staging/mapping result only when the run is explicitly a new version; it does not create duplicate products or append duplicate identifier candidates. Imported target rows are linked to the mapping record and are never matched by name alone.

## Reconciliation evidence and thresholds

The initial acceptance threshold is exact accounting of source rows and keys, not an invented percentage:

| Reconciliation | Required evidence |
|---|---|
| Product master | 33,551 source rows classified as accepted, rejected, deferred, or preserved; counts sum exactly |
| Product identifiers | Every code/barcode-like field counted for null/blank/nonblank, duplicate candidates, accepted mappings, and collisions |
| Reference dictionaries | 47 units, 250 groups, 412 descriptions, 13 dose rows, and 1,221 companies classified exactly; no silent drop |
| Supplier association | 6,092 `Product_Vendor` rows classified; product/vendor candidate joins remain 6,092/6,092 unless a rerun explains a difference |
| Inventory reference | 9,692 `Product_Amount` rows classified with product/store/key coverage; no balance loaded from a missing product |
| Purchase history | 13,555 detail rows linked or explicitly rejected/deferred; header/detail counts reconciled |
| Sales history | 39,768 detail rows and 24,667 headers reconciled; documented candidate product coverage and the 21-row count gap investigated |
| Sales returns | 1,388 `Back_Sales_details` rows and 1,183 headers reconciled; original sale/detail linkage classified before stock/cash effects |
| Orphan evidence | `Shortcoming` unmatched product/vendor keys and all other orphan candidates reported, not dropped |
| Repeatability | Two identical runs produce identical mappings, counts, rejects, and collision sets |

Any unexplained count difference, missing source key, or silently defaulted value is a stop condition. Financial and stock reconciliation thresholds must be approved separately by the domain owners.

## Cutover boundary

No Products implementation or dependent Inventory/Purchases/Sales posting can be declared migration-safe until the product mapping, identifier collisions, unit blockers, and historical line coverage are approved. A production import requires a new explicitly authorized assignment, isolated rehearsal, source backup governance, and rollback evidence.
