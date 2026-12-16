# Customer, Employee, and Financial Boundaries

## Customer and supplier balances

Financial summary uses only CashFinancial `CustomerReceivable` and `SupplierPayable` outstanding values. It does not infer them from Customer/Vendor source money fields or historical invoices. Detailed statements remain on the owning party screens. Reports does not export names/contact data in the standard sales CSV.

## Employee activity

`reports.employee.view` gates current PharmaCore actor-grouped posted sales and returns. The endpoint exposes current account display name and aggregate counts/value only. Unassigned actor records stay an explicit “without assigned user” row. It does not expose legacy passwords, raw permission flags, or employee private data. Historical attribution is available in the legacy sales archive and is not mixed into these measures.

## CashFinancial

CashFinancial owns confirmed payments, refunds, account movement, current receivables/payables, reversals, and reconciliations. Reports sums these current target facts. `Gedo_Financial` remains source evidence and is not reinterpreted because it has 12 raw type combinations without a verified codebook, overlapping references (254 financial IDs cross source families), 3 purchase-return IDs overlapping Sales IDs, and one purchase reference in 811 headers.

The finance summary separates active account ledger balance, outstanding customer receivables, net supplier payable balance (negative credits included), pending opening-balance requests, and nonzero reconciliation variances. A pending opening balance is not counted as a posted operational balance.
