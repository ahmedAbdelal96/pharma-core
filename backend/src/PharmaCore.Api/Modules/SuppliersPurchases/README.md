# Suppliers & Purchases

This module owns modern supplier records, supplier/product associations, purchase documents and line snapshots, goods receipts, and purchase returns.

ProductsCatalog remains the owner of product identity, units, and approved packaging. Inventory remains the only owner of stock identities, balances, movements, expiry/batch gates, exact conversion, and stock idempotency. This module calls Inventory through `IInventoryCoreService`; it does not write Inventory tables or implement another converter.

The purchase lifecycle is `Draft → Review → Approved → Receiving → Posted`. Draft/review/approval have no stock or financial effect. Receipt and return posting require explicit modern store/unit/stock identity evidence and use PostgreSQL advisory serialization per purchase document before cumulative eligibility checks. Return lines require a posted original receipt line and original Inventory movement.

Quantities cross the API as decimal text and are validated with `ExactRational`. Money is calculated by the backend with PostgreSQL numeric precision; no client total is trusted and no value is silently rounded. CashFinancial is not implemented, so receipts and returns remain `FinancialPostingPending`.

Legacy `Vendor`, `Companys`, purchase rows, and returns remain evidence until the documented D-019 through D-025 decisions and isolated reconciliation gate are complete. This module does not import, replay, or infer financial/stock meaning from legacy data.
