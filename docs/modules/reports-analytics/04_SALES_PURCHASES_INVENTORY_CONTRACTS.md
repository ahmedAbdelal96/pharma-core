# Sales, Purchases, and Inventory Reporting Contracts

## Boundary rule

Reports reads public, typed contracts from owning modules. It does not read private entities, reconstruct posting state from legacy flags, or calculate a domain fact that the owning module has not approved.

## Sales

The Sales contract must expose a stable document identity, posting/status state, store, authorized actor, customer outcome (`registered` or explicit walk-in/sentinel), line count, return relationship, commercial snapshots, and the selected date basis. It must preserve legacy source identity and reconciliation status for imported history.

Current legacy blockers:

- exact sales headers have no `bill_date` and no `bill_number`; only `insert_date` is populated;
- 24,616 headers use raw customer sentinel `0`;
- quantities include 89 fractional lines and 2,479 null expiry values;
- return composite evidence has 12 duplicate pair groups; `details_id` alone cannot identify a line;
- total/payment arithmetic has anomalies, so `value`, `cash`, `change`, and `net revenue` are not interchangeable.

Reports may initially show source counts and reconciliation diagnostics. It may show sales value only after Sales and CashFinancial publish an approved contract with precision, status, return, and date rules.

## Purchases

The Purchases contract must expose purchase identity, supplier identity outcome, store, receiving/posting state, line quantity/unit, commercial snapshots, return relationship, and date basis. It must distinguish document existence, receipt, and payment.

The simple line-cost diagnostic reconciles 742/811 headers within 0.01 and fails for 69, with a maximum difference of 1,027. Therefore Reports must not label `amount * buy_price` as purchase total, COGS, payable, or cash paid. Fractional quantities and opaque `bouns`, `class`, `back`, and `counter_id` values remain raw evidence.

## Inventory

Inventory must publish the authoritative current balance and, later, approved movement/as-of contracts. Each quantity must declare product, store, unit, optional batch/expiry, precision, as-of timestamp, and freshness. A report must not combine `Product_Amount`, purchase history, and sales history into a fabricated balance.

The legacy `Product_Amount` table is a snapshot candidate with 9,692 rows, not a dated historical balance. Change/update sources are populated but incomplete as a replayable ledger; start-stock and store-transfer structures are empty. Shortcomings are not a complete low-stock list because 3,983/6,433 product candidates were unmatched in the current exact evidence.

## Returns

Sales and Purchases own return documents. Reports shows returns as a separate document family and must not silently subtract them from sales/purchases. Net views may be added only when the owning module publishes an idempotent return effect and the metric dictionary defines inclusion, date, and duplicate handling.

## Required contract metadata

Every cross-module report response must carry: `sourceOwner`, `metricIds`, `dateBasis`, `asOf`, `freshness`, `scope`, `reconciliationStatus`, `warnings`, and a stable pagination/sort contract. The API must return a structured unavailable/blocked state where a metric is not approved; it must not return a guessed zero.
