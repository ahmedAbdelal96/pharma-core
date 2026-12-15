# Sales module

Sales owns posted sale documents, immutable line/pricing/packaging snapshots, checkout idempotency, returns, receipt snapshots, and print-attempt metadata. It orchestrates only the public ProductsCatalog, Inventory, CashFinancial, Customers, and SystemSettings contracts.

`POST /api/sales/checkout` is the authoritative checkout command. Omitted allocations mean one default cash drawer for the selected store; explicit allocations must sum exactly to the server-calculated total. `POST /api/sales/returns` links every line to the original posted sale line and Inventory movement. Both commands are transactional and idempotent.

POS checkout and product search are restricted to the database-enforced primary pharmacy store. Other active Inventory locations are not silently selected for sales; the primary store is resolved from `store_locations.is_primary`.

`LegacySalesArchive` stores real legacy sale/return headers and lines in a separate read-only evidence archive. It exposes server-paged `/api/sales/legacy` history, preserves source IDs, raw commercial/payment fields, missing invoice metadata, source cashier names and IDs, and composite return-line attribution. The importer never creates operational Sale/SaleReturn records, inventory movements, refunds, or financial postings. Return lines resolve only by `(sales_id, details_id)`; repeated references remain separate archived rows and are flagged.

The React Sales module keeps historical documents separate from new invoices and presents translated Arabic source fields without exposing raw JSON. The original source employee selection intentionally excludes usernames, passwords, salary, contacts, and permission flags; archived employee names/IDs are display attribution only, with no current account or grant.
