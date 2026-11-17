# Suppliers and Purchases Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-17
**Owner:** Suppliers/Purchases
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own supplier master data, purchase orders/documents, receiving, purchase returns, line-level costs, and supplier balances where explicitly approved. It requests inventory movements; Inventory owns the posted stock effect.

## Legacy evidence

- `Vendor` (161), `Gedo_Vendors` (833), `Purchase_header` (811), `Purchase_details` (13,555), `Back_purchase_header` (3), and `Back_purchase_details` (61) are primary sources.
- Purchase header joins to vendor/store/employee are complete in the candidate analysis; detail-to-header/product joins are complete for the observed rows.
- Temporary/order tables and vendor financial tables require classification before migration.

## Actors and workflows

Staff select a supplier, receive a document, capture الأصناف and quantities, record سعر الشراء and batch/expiry evidence, approve/post, and process purchase returns. Drafts are not stock movements; posting is explicit and idempotent.

## Ownership and consumers

Purchases owns supplier and document lifecycle, line snapshots, and posting intent. Inventory owns resulting movements; Products supplies catalog identity; Cash/Financial consumes payable/cash effects; Reports consumes posted documents.

## Migration and reconciliation

Preserve supplier/document/line identifiers, dates, prices, discounts, taxes/charges, quantities, and raw status values. Reconcile header/detail totals, supplier links, product links, store and employee references, returns, and rejected lines without defaulting missing money to zero.

## Risks and open decisions

Clarify vendor-vs-distributor identity, document status/posting semantics, cost/discount/tax rules, duplicate invoice policy, returns valuation, and treatment of incomplete/temporary purchase records.

**Readiness:** NOT READY — posting and monetary semantics require approval.
