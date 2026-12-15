# Legacy Catalog Operational Readiness

**Evidence date:** 2026-12-15

**Source:** `stock_backup_2026_11_14_160000.bak`, SHA-256 `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358`

**Restore:** isolated SQL Server LocalDB database; `ONLINE` and `READ_ONLY` verified before profiling. The original backup was read only and is not modified.

## Verified source meaning

- The current restore has 113 user tables. The reported 114-table count was not reproduced; `Account_Tree` is one table containing 114 rows. See [the schema inventory](../../database/legacy-schema-inventory.md) and [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md).
- `Products` contains 33,551 rows. Product IDs and `product_code` are populated and unique. Four records have no Arabic display name but have English names; the display fallback uses the English source value without translating it.
- `product_print_barcode` is an integer print flag, not a barcode. It is `1` in 30,069 rows and `0` in 3,482. The source `Products` table supplies no product barcode. `barcode_temp` has two rows and has no verified product relationship. Do not turn this flag into an identifier. Barcode conflict count from this source is zero.
- The primary unit fields reference `Product_units` IDs. The source dictionary has 47 rows and repeated Arabic labels across distinct IDs; retain source IDs and do not merge on labels. Preserve `deleted` as raw source evidence. A referenced dictionary row remains usable even when its legacy deleted flag is set.
- Product 1-to-2 and 1-to-3 factors have transaction evidence: 39,685 of 39,747 sales detail rows and 1,381 of 1,388 return detail rows match a current product unit/factor. There are exceptions and 81/94 observed changes for the level-2/level-3 factors. Do not infer a conversion from a unit name alone.
- Positive explicit `sell_price`, `unit2_sell_price`, and `unit3_sell_price` values exist in 33,548, 33,547, and 33,548 rows respectively. Secondary values approximately match primary price divided by their factors in 32,749 and 32,741 cases (0.051 tolerance). These comparisons explain the likely relationship; they are not a reason to derive or rewrite a missing source price. Effective prices are activated from explicit positive source values and take effect at local operationalization time; they do not claim a historical effective date. Currency follows the target's configured EGP contract.
- Product active/deleted flags are evidence, not interchangeable lifecycle values. `deleted=1` is the source default and occurs on 26,153 rows that are active and have observed sales, purchase, stock, or product-change history. The 7,398 rows outside that eligible state stay inactive or in review. Stock, historical documents, and financial effects are not promoted.
- Purchases have no unit/conversion columns. Preserve purchase prices as evidence; do not use purchase history to invent a purchase unit.

## Deterministic promotion rules

1. Preserve source product identity as `(source lineage, Products, product_id)` and source references as `(source lineage, source table, source ID)`. Repeated imports are idempotent for the same backup and mapping version. A changed source row does not overwrite a manually changed or already operational product.
2. An eligible product requires source `active=1`, `deleted=1`, a unique non-empty `product_code`, a source unit 1 present in the approved source-ID dictionary, a usable display name, and an explicit positive `sell_price`. The product receives an approved single-level package with factor 1, an active price in EGP, and Active lifecycle.
3. A secondary level is included only when its source unit ID resolves to the approved source-ID dictionary and its raw conversion factor is a positive decimal. A secondary level is sellable only when its own source selling price is explicitly positive. Missing/invalid unit, factor, or price remains visible as a review reason; no price is derived. Unit order is preserved, and a third-level package is accepted only when level 2 is valid.
4. Repeated internal codes remain searchable evidence with `COLLISION`, and POS search excludes rejected and colliding identifiers. Exact resolution returns all colliding matches as ambiguous. The primary product code remains eligible only when unique.
5. The print flag is stored separately as raw evidence. Four English-only names use an English display fallback; no Arabic translation is synthesized.
6. Company, group, description, and unit candidates are keyed by stable legacy IDs and retain raw source names/status. The current ProductsCatalog has no canonical manufacturer/classification entity tables, so these are evidence-backed reference candidates and are not fabricated into modern relationships.

## Operational boundary

The promotion creates source-ID-linked catalog references and units, approved package definitions, explicit positive sale prices, and active lifecycle for eligible products. It does not import `Product_Amount`, stock balances, sales/purchase documents, returns, cash, or financial journals. Integration tests use only a disposable database named `pharmacore_test` or `pharmacore_test_*`.

## Verified development promotion

Backup SHA-256 above, run `54cf59be-d359-4842-9aa9-7dd61af33d34`, refreshed and promoted on 2026-12-15:

| Measure | Exact result |
|---|---:|
| Source / catalog products | 33,551 / 33,551 |
| Operationally ready and Active | 26,153 |
| Unresolved / inactive or review | 7,398 |
| Mapped reference candidates | 1,360 (784 company, 536 classification, 40 referenced unit IDs) |
| Distinct source unit dictionary rows linked | 47 |
| Approved package definitions | 26,153 |
| Effective explicit active prices | 36,360 |
| Products with secondary-level review needs | 25,854 |
| Identifier collision rows | 31 (29 internal-code rows, 2 fast-code rows) |
| Searchable barcode identifiers / actual source barcode conflicts | 0 / 0 |
| Rejected stale print-flag placeholders preserved as evidence | 30,065 |
| English-name display fallbacks | 4 |
| Imported stock / movements / sales / purchases / financial records | 0 / 0 / 0 / 0 / 0 |

The 25,854 secondary-level review count is a subset of the active, primary-ready products; it does not block primary-unit sales. The 7,398 unresolved products remain inactive. Recheck these values after each source-backup refresh; do not reuse counts from a different backup fingerprint.
