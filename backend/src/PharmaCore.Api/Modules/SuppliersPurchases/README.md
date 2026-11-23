# Suppliers & Purchases

This module owns modern supplier records, supplier/product associations, purchase documents and line snapshots, goods receipts, and purchase returns.

ProductsCatalog remains the owner of product identity, units, and approved packaging. Inventory remains the only owner of stock identities, balances, movements, expiry/batch gates, exact conversion, and stock idempotency. This module calls Inventory through `IInventoryCoreService`; it does not write Inventory tables or implement another converter.

The purchase lifecycle is `Draft → Review → Approved → Receiving → Posted`. Draft/review/approval have no stock or financial effect. Receipt and return posting require explicit modern store/unit/stock identity evidence and use PostgreSQL advisory serialization per purchase document before cumulative eligibility checks. Return lines require a posted original receipt line and original Inventory movement.

Quantities cross the API as decimal text and are validated with `ExactRational`. Money is calculated by the backend with PostgreSQL numeric precision; no client total is trusted and no value is silently rounded. CashFinancial is not implemented, so receipts and returns remain `FinancialPostingPending`.

Posting is a typed boundary: receipts call `IInventoryCoreService.PostPurchaseReceiptAsync` and returns call `PostPurchaseReturnAsync`. These methods set `SourceModule=Purchases` internally and require `inventory.purchase.receive` or `inventory.purchase.return`; the generic movement API remains protected by `inventory.stock.adjust` and cannot be used to impersonate Purchases. The first trusted receipt may create an Inventory-owned `EstablishedZero` balance with evidence `PURCHASE_FIRST_RECEIPT_ESTABLISHMENT` when no opening balance exists. It never creates an opening-baseline row and never permits a Legacy identity.

Supplier and purchase reads are server-paged where collections can grow. Detail/edit/cancel/recovery contracts expose model-only PostgreSQL `xmin` tokens where mutation concurrency matters. Draft edits resolve the current approved packaging snapshot again and preserve selected unit, exact quantity text, bonus quantity, expiry, batch, and source evidence separately. Receipt completion includes the current receipt in cumulative lifecycle validation, so one full receipt reaches `Posted` and partial receipts remain `Receiving`.

Posting failures are persisted and recoverable with the same request key; an authorization denial is not converted into a false success and is returned as 403 after the failed state is saved. No receipt, return, draft edit, supplier edit, or packaging change creates a CashFinancial effect.

Legacy `Vendor`, `Companys`, purchase rows, and returns remain evidence until the documented D-019 through D-025 decisions and isolated reconciliation gate are complete. This module does not import, replay, or infer financial/stock meaning from legacy data.
