# Inventory module

Inventory owns the future stock source of truth, but the currently delivered slice is read-only. `IInventoryReadService` provides permission-protected product search and detail responses that distinguish `NOT_ESTABLISHED` stock from a known zero or an approved balance.

The module depends on ProductsCatalog only through `IProductsCatalogReader`. It does not reference ProductsCatalog entities, private services, or legacy database connections. No stock quantity, unit conversion, store assignment, batch, expiry, movement, adjustment, count, transfer, or migration replay is implemented until the documented owner decisions are approved.

The frontend route is `/inventory/stock` and uses `inventory.stock.view`. A missing opening balance is represented by a nullable quantity and explicit evidence/reason fields; it is never rendered as zero.
