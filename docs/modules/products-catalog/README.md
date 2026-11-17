# Products and Catalog Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-17
**Owner:** Products/Catalog
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own the pharmacy item catalog: product identity, names, barcodes, packaging, units, pricing inputs, classifications, and supplier associations. It does not own stock balances or sale posting.

## Legacy evidence

- `Products` (33,551), `Product_Amount` (9,692), `Product_Vendor` (6,092), `Product_Unit` (11), `Product_Company` (1), and product classification tables are relevant sources.
- Candidate joins match `Product_Amount`→`Products` and `Product_Vendor`→`Products` at the observed child-row counts; supplier matching must still be validated.
- Product, unit, barcode, and price columns require semantic profiling before target constraints are chosen.

## Actors and workflows

Authorized staff search by name/barcode, inspect packaging and prices, maintain catalog corrections, and select products in Purchases, Sales/POS, Inventory, and Reports. Barcode scans must resolve deterministically or stop with an actionable ambiguity.

## Ownership and consumers

Products owns canonical product identity and catalog attributes. Inventory owns stock and batches; Purchases owns purchase-line snapshots; Sales owns sale-line snapshots; Reports consumes both canonical and historical snapshots.

## Migration and reconciliation

Preserve legacy product IDs and every relevant barcode/unit/pack relationship. Profile duplicate barcodes, missing names, numeric sentinels, and unit conversions. Reconcile product counts, barcode uniqueness, supplier links, and line references; reject ambiguous matches instead of inventing products.

## Risks and open decisions

Decide canonical product identity, barcode scope, pack-vs-unit model, controlled-drug/classification needs, historical price ownership, and treatment of discontinued/duplicate records.

**Readiness:** NOT READY — unit, barcode, and duplicate policies are unresolved.
