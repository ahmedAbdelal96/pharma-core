# Sales module

Sales owns posted sale documents, immutable line/pricing/packaging snapshots, checkout idempotency, returns, receipt snapshots, and print-attempt metadata. It orchestrates only the public ProductsCatalog, Inventory, CashFinancial, Customers, and SystemSettings contracts.

`POST /api/sales/checkout` is the authoritative checkout command. Omitted allocations mean one default cash drawer for the selected store; explicit allocations must sum exactly to the server-calculated total. `POST /api/sales/returns` links every line to the original posted sale line and Inventory movement. Both commands are transactional and idempotent.

POS checkout and product search are restricted to the database-enforced primary pharmacy store. Other active Inventory locations are not silently selected for sales; the primary store is resolved from `store_locations.is_primary`.

The module does not import legacy sales, expose EF entities, calculate a second packaging conversion, or mutate Inventory tables directly. React/POS screens are a later delivery.
