# Inventory Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-17
**Owner:** Inventory
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own stock by branch/store, product, batch, expiry, quantity, adjustments, transfers, shortages, and stock history. It is the authoritative source for available inventory after approved posting.

## Legacy evidence

- `Product_Amount` (9,692) is the principal quantity/store source; candidate joins to `Products` and `Stores` are complete at the observed row count.
- `Stores` (2), `Shortcoming` (6,437), `Product_Unit` (11), and stock/expiry-related tables require semantic review.
- Shortcoming product matching is partial (2,450 matched; 3,983 unmatched in the documented candidate join) and must not be silently discarded.

## Actors and workflows

Staff receive stock through posted purchases, issue stock through posted sales, record returns and adjustments, perform counts, manage expiry/near-expiry, and reconcile shortages. Every change has a reason, actor, source document, and auditable before/after quantity.

## Ownership and consumers

Inventory owns balances, batches, movements, reservations if approved, and reconciliation results. Products supplies item identity; Purchases/Sales create movement intents; Reports reads posted movements; System Settings supplies store configuration only.

## Migration and reconciliation

Preserve store and product identifiers, raw quantity values, batch/expiry evidence, and unresolved shortage rows. Establish opening-balance policy and movement lineage before loading balances. Reconcile per store/product/batch and report unmatched/negative/overflow cases explicitly.

## Risks and open decisions

Resolve batch/expiry availability, unit conversion, negative-stock policy, valuation method, store/branch scope, transfer semantics, and whether legacy quantities are balance snapshots or derived movements.

**Readiness:** NOT READY — stock semantics and opening-balance evidence are incomplete.
