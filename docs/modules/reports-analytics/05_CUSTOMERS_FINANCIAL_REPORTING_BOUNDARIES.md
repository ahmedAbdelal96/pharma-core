# Customers and Financial Reporting Boundaries

## Customers

Customers owns identity, lifecycle, privacy, and approved eligibility. Reports may consume a minimized customer read contract for authorized reports; it may not infer debt, credit limit, discount, payment type, or customer status from similarly named legacy columns.

Evidence from the isolated restore:

- `Customer` has 25 rows and `Gedo_customers` has 78 rows.
- All 24,616 raw `customer_id=0` sales headers are walk-in/sentinel evidence; only 40 sales headers match a registered Customer. The 1,183 sales-return headers also use the raw sentinel population.
- Customer money fields contain mixed zero, negative, and fractional values. `Gedo_customers.total` and its `gf_id` references do not establish a balance formula or direction.

Customer-facing reports must use server-side authorization, minimize contact fields, avoid putting phone numbers in default exports, and show a registered customer only when the requesting permission and report contract allow it. A walk-in count is an operational attribution, not a customer count.

## Employees and cashier activity

Employee identity and authorization are owned by Employees/Identity. Reports may show actor IDs or names only within an approved scope. It must not expose passwords, legacy authentication fields, opaque permission flags, or sensitive employee data in logs/exports. A cashier-performance metric requires an approved definition of included documents, returns, voids, shifts, and date basis.

## CashFinancial

CashFinancial owns approved payments, refunds, cash movements, balances, reversals, and reconciliation statuses. Reports consumes those posted/reconciled facts and does not reinterpret `Gedo_Financial`.

Observed boundary:

- exact `Gedo_Financial` count is 25,866; all `gf_value` values are positive/non-zero;
- there are 12 raw type combinations with no verified codebook;
- Sales references match 24,616/24,656, Purchases 1/811, Sales returns 1,183/1,183, and Purchase returns 3/3;
- 254 of 25,855 distinct matched financial IDs occur across multiple source families; three purchase-return IDs overlap the Sales family;
- `Cash_disk_close` is empty and exact shift/safe/payment structures were not verified in the source profile.

No report may claim cash collected, customer receivable, supplier payable, profit, or account balance from raw joins. Those metrics are `BLOCKED` in the central dictionary until CashFinancial publishes a codebook-backed contract with direction, posting state, date, currency, precision, and reconciliation behavior.

## Reconciliation display

Financial and customer reports must distinguish:

1. source reference exists;
2. source reference matches a candidate row;
3. semantic classification is approved;
4. target effect is posted;
5. target effect reconciles.

The first two are evidence diagnostics. They are not equivalent to a payment, balance, or ledger entry.
