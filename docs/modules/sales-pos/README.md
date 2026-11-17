# Sales and POS Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-17
**Owner:** Sales/POS
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own cashier workflows, sale documents, sale lines, customer selection, payments, receipts, returns, and cancellation/reversal intent. Inventory and Cash/Financial own their posted effects.

## Legacy evidence

- `Sales_header` (24,667), `Sales_details` (39,768), `Back_sales_header` (1,183), and `Back_sales_details` (1,388) are primary transaction sources.
- Candidate detail-to-header/product and header-to-store/employee joins are near-complete; customer matching is sparse (40 matched and 24,616 orphan/sentinel candidates).
- Receipt/shift/cash-related tables and sales status flags need operational interpretation.

## Actors and workflows

Cashiers scan/search, choose علبة/شريط where applicable, select a customer when required, take payment, and post a sale. Returns reference original documents or enter an approved exception path. A sale cannot reduce stock twice or be silently edited after posting.

## Ownership and consumers

Sales owns cart/document lifecycle, sale-line historical snapshots, payment intent, and return authorization. Inventory applies stock movements; Customers supplies identity; Cash/Financial posts tender; Reports reads finalized documents.

## Migration and reconciliation

Preserve sale/return/header/line identifiers, timestamps, cashier/store/customer references, quantities, prices, discounts, and statuses. Reconcile document counts, line counts, totals, stock effects, customer orphans, and return linkage. Do not map sentinel customers to a real customer.

## Risks and open decisions

Resolve price snapshot rules, payment/tender model, shift closure, negative stock behavior, offline/duplicate posting, return eligibility, customer sentinel semantics, and receipt printing boundaries.

**Readiness:** NOT READY — POS posting, payment, and customer semantics are unresolved.
