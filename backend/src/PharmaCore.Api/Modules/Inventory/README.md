# Inventory module

Inventory owns the future stock source of truth. The delivered backend foundation persists store locations, stock identities, immutable movement intents, opening-baseline drafts, count sessions, legacy snapshots, and explicit reconciliation state. Operational posting and approval remain blocked behind the unresolved legacy/business decisions listed below.

The module depends on ProductsCatalog only through `IProductsCatalogReader`. It does not reference ProductsCatalog entities, private services, or legacy database connections. No stock quantity, unit conversion, store assignment, batch, expiry, movement, adjustment, count, transfer, or migration replay is implemented until the documented owner decisions are approved.

The existing read route is `/inventory/stock` and uses `inventory.stock.view`. Backend-only core routes are documented in `docs/modules/inventory/09_BACKEND_API_AND_FRONTEND_HANDOFF.md`. A missing opening balance is represented by a nullable quantity and explicit evidence/reason fields; it is never rendered as zero. Quantities crossing the API boundary are invariant decimal strings; no silent rounding is allowed.
