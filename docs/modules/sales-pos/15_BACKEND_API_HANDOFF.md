# Sales/POS backend handoff

This handoff describes the implemented backend slice for the future React POS. No frontend application files are part of this delivery.

## Commands

- `GET /api/sales/resolve-identifier?value=...&kind=...` resolves an exact product identifier through ProductsCatalog.
- `POST /api/sales/checkout` is the authoritative checkout command. Send quantities and money as decimal strings. Omit `allocations` for the unique permitted default cash drawer; otherwise send CashDrawer, InstaPay, Wallet, Credit, or a split whose exact sum equals `totalText`.
- `GET /api/sales`, `GET /api/sales/{id}` provide bounded history/detail and immutable receipt snapshot data.
- `POST /api/sales/returns` links each line to `originalSaleId` and `originalSaleLineId`; send an explicit reason, quantity text, disposition, refund method, and optional exact refund amount text.
- `POST /api/sales/{id}/print-attempts` records print outcome only. It never repeats posting effects.
- `GET /api/cash-financial/checkout-context?storeLocationId=...` returns eligible store-scoped accounts and the money policy.

## Frontend safety

Do not calculate quantity conversion, line totals, money splits, or refund totals with JavaScript `number`. Keep input state as strings, render response `PriceText`, `TotalText`, `QuantityText`, and rational numerator/denominator fields as received, and show an explicit blocked state when the backend returns an exact result that is not representable under the approved operational scale.

Use the returned idempotency/recovery key for retries. A same-key retry with the same canonical payload returns the original result; changing material content returns `409`. A successful digital tender is only operator-attested. `financialMovementIds` and receipt snapshots are evidence of the committed backend effect, not a provider confirmation.

Returns with `Available` disposition increase available stock only after Inventory validation. `Quarantine` and `Rejected` preserve the return movement and attribution but do not increase available stock. The backend remains the source of truth for stock, payment, credit, permissions, and concurrency conflicts.
