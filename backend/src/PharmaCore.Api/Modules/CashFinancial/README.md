# CashFinancial module

CashFinancial owns store-scoped cash drawers and digital tender accounts, signed cash movements, customer receivables and collections, supplier payables/payments/refunds, purchase-return credits, opening-balance approval, and cash-count reconciliation. Account movements are append-only at both the application and PostgreSQL trigger boundary. Corrections to manual movements use permissioned compensating entries; sales and purchase effects must be corrected through their owning documents. Digital payment references are `OPERATOR_ATTESTED`; no provider settlement is claimed.

All EGP amounts retain up to four decimal places and reject additional precision; no money is rounded by the API. Idempotency keys serialize concurrent attempts and posted movements are immutable. Transfers create paired movements in one transaction and are reversed as a pair. Supplier purchase liabilities are posted only when the full modern receipt completes; posted purchase returns apply a supplier credit without replaying stock. Supplier payments and refunds allocate to outstanding invoice/return amounts. Customer collections allocate against receivables in the same transaction.

Opening balances are explicit, reasoned, dated, and optionally linked to legacy evidence. A second user with `cash.adjustment.approve` must approve; the target must have no existing operational ledger activity both when the request is created and when it is approved. A confirmed zero is stored as an approved opening record with no movement. Legacy financial evidence remains review-only and is never auto-posted. Cash reconciliation records counted versus book amount and variance for review; it never changes book balance.

The `/financial-operations` RTL screen supports manual cash operations, customer collection for a single open invoice, supplier payments/refunds, opening-balance review, and cash reconciliation. Customers with multiple open invoices must use explicit allocations from the existing customer receivables workflow. The existing `/financial-accounts` and `/financial-history` pages remain the account and historical-evidence workspaces. Supplier purchase receiving may include an optional partial or full cash-drawer payment on the final receipt; the receipt, payable, payment allocation, and account movement commit together and share durable idempotency. An unpaid remainder stays payable.

For R4 operating reporting, this module exposes read-only classified expense and operating other-income category summaries/details from posted documents and immutable movements. A reversal is dated by its own persisted `BusinessDate` and appears as a signed compensating category effect in that activity period. The report excludes the `SALARIES` category to avoid duplicating Employees' monthly salary obligation and never treats capital, transfers, collections, settlements or opening balances as operating income/expense.

## Owner account-flexibility contracts (2026-12-30)

- `GET /api/cash-financial/customers/{customerId}/balance` returns the server-aggregated signed balance over **all** receivables and `CustomerCreditEntry` rows (never a page): positive `balanceText` = عليه (`OWED_BY_CUSTOMER`), negative = له (`OWED_TO_CUSTOMER`), zero = خالص (`SETTLED`), plus `owedText`, `creditText`, and `creditLimitText` (null = open/unlimited).
- `POST /api/cash-financial/collections` accepts any free amount (`amountText` or `amount`): partial, full, overpayment, or advance deposit (توريد) at zero balance. Allocations are optional; empty means FIFO oldest-first across every open invoice, and any excess becomes a `CustomerCreditEntry`. The result carries balance before/after and `creditCreatedText`.
- Sales tender contract (`ICashFinancialService.PostSaleSettlementAsync`): allocations may mix `CashDrawer`, `InstaPay`, `VodafoneCash`, `Wallet`, `Safe`, `Credit` (آجل receivable; optional customer limit, null = open, cap applies to the signed balance with limit/before/resulting in the error), and `CustomerCredit` (pay from the customer's له balance, consumed FIFO via `CustomerCreditConsumption`, no cash movement). Sale refunds with `Credit` reduce receivables first and turn any surplus into customer credit; `CustomerCredit` refund puts the whole value into credit.
- Supplier statement returns signed `balanceText`/`direction` and `maxPayableLimitText` (null = open). Supplier payment overpayment stays as له عند الصيدلية (negative payable) instead of blocking; posting a purchase payable enforces the optional limit with limit/before/resulting numbers.
- Shifts are flexible observations, not accounting entries: opening a shift closes any previous open shift on the drawer as `ClosedWithoutCount` (audited), the opening count is whatever the next cashier found, closing without a count is allowed, and variance is owner information (`Closed`), not a forced `NeedsReview`. `RequireCashierShift` defaults to false and only blocks when the owner explicitly enables it on a drawer.
- Expenses are one step: `POST /api/cash-financial/documents` with `postImmediately=true` (the default) saves and posts together; category may be identified by `categoryId` or `categoryCode`, `description` defaults to the category name, and `businessDate` defaults to the pharmacy business date. Category creation generates the code when omitted. `GET /api/cash-financial/accounts/options` and `GET /api/cash-financial/categories` provide combobox data (drawer/الخزنة/إنستاباي/فودافون كاش labels) to expense recorders.

## Statement pagination and printing (2026-12-30 gap closure)

- Account statement display pages at 15, but printing never prints just
  the visible page: `GET .../accounts/{id}/statement/print` returns the
  complete filtered period from one RepeatableRead snapshot, bounded at
  10,000 rows; beyond the bound it rejects with a clear Arabic validation
  error instead of truncating, while totals always cover the full period.
- Supplier statement (`GET .../suppliers/{id}/statement`) is server-paged
  (`page`/`pageSize`, max 100, optional `search` on invoice/document
  reference) and returns `totalItemCount`; totals (`totalDueText`,
  `creditDueText`, signed balance) always cover the whole account, not the
  page. There is no silent 200-row cap.
- Supplier/customer statement printing in the UI pages through the API
  (100/page) and prints **all** matching rows under the same 10,000-row
  bound, refusing beyond it with an Arabic message rather than printing a
  partial statement. The printed sheet states the row count and that
  totals cover the full account.
- `GET .../accounts` accepts `search` (name contains) so account pickers
  can reach accounts beyond the first API page (100) by typing.
