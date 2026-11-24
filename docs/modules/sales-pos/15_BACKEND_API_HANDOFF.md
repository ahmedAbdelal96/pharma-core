# Sales/POS backend handoff

This handoff describes the implemented backend slice consumed by the real React POS. Frontend routes and components now live under `frontend/src/modules/sales/`; this document remains the source for the API boundary, not for UI business calculations.

`GET /api/sales/pos/context` is the POS store gate: it returns `READY` only when exactly one active modern store exists and returns `BLOCKED` with an operator-safe message otherwise.

## Commands

- `GET /api/sales/resolve-identifier?value=...&kind=...` resolves an exact product identifier through ProductsCatalog.
- `GET /api/sales/pos/products?search=...&storeLocationId=...&page=...&pageSize=...` is the bounded cashier read: product identity, approved packaging snapshot, active selling prices, and store-scoped stock detail. It does not load the catalog or require inventory-management permission.
- `POST /api/sales/checkout` is the authoritative checkout command. Send quantities and money as decimal strings. Omit `allocations` for the unique permitted default cash drawer; otherwise send CashDrawer, InstaPay, Wallet, Credit, or a split whose exact sum equals `totalText`.
- `GET /api/sales`, `GET /api/sales/{id}` provide bounded history/detail and immutable receipt snapshot data.
- `POST /api/sales/returns` links each line to `originalSaleId` and `originalSaleLineId`; send an explicit reason, quantity text, disposition, refund method, and optional exact refund amount text.
- `GET /api/sales/{id}/return-eligibility` returns exact sold/returned/remaining quantities and the server-derived refund ceiling for each line.
- `POST /api/sales/{id}/print-attempts` records print outcome only. It never repeats posting effects.
- `GET /api/cash-financial/checkout-context/{storeLocationId}` returns eligible store-scoped accounts and the money policy.
- `GET /api/cash-financial/movements?accountId=...&page=...&pageSize=...` provides paged financial history.
- `GET /api/cash-financial/customers/{customerId}/receivables?page=...&pageSize=...` provides paged receivables with collection allocation references.
- `POST /api/cash-financial/collections` accepts explicit allocations when a customer has more than one outstanding invoice. The allocation sum must equal the payment exactly; the backend never silently distributes an ambiguous payment.

## Frontend safety

Do not calculate quantity conversion, line totals, money splits, or refund totals with JavaScript `number`. Keep input state as strings, render response `PriceText`, `TotalText`, `QuantityText`, and rational numerator/denominator fields as received, and show an explicit blocked state when the backend returns an exact result that is not representable under the approved operational scale.

Use the returned idempotency/recovery key for retries. A same-key retry with the same canonical payload returns the original result; changing material content returns `409`. A successful digital tender is only operator-attested. `financialMovementIds` and receipt snapshots are evidence of the committed backend effect, not a provider confirmation.

Returns with `Available` disposition increase available stock only after Inventory validation. `Quarantine` and `Rejected` preserve the return movement and attribution but do not increase available stock. The backend remains the source of truth for stock, payment, credit, permissions, and concurrency conflicts.

Inventory sale posting is a typed in-process contract. It carries the sale-line product, sale store, selected unit, approved packaging definition/version, exact quantity, and stock identity. Inventory locks and validates the identity and balance inside the posting transaction; a mismatched product/store, unestablished balance, unknown batch, missing verified expiry, or expired identity cannot create a sale, stock, financial, or receivable effect.

Refunds are capped by the captured sale-line price and exact returned quantity, then by cumulative prior refunds. A mixed-tender sale requires an explicit approved refund route and account. A pure credit refund reduces only the original outstanding receivable and is blocked after collection unless a separate correction policy is approved. Credit sales report `financialStatus=POSTED` when the receivable effect exists even if no cash movement exists.
