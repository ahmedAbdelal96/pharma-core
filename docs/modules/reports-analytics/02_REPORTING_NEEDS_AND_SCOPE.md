# Reporting Needs and Scope

## Product goal

Give pharmacy operators fast, trustworthy answers about sales, purchases, current stock, expiry, shortages, returns, employee activity, and reconciliation—while making uncertainty visible. A polished number with an unverified definition is a product defect.

## Initial user questions

| User question | Candidate owner | Readiness |
|---|---|---|
| What sales documents were recorded in a period? | Sales | Evidence-backed; date basis and posting status require approval |
| What was purchased and returned from suppliers? | Purchases | Evidence-backed; totals and date basis require approval |
| Which items are low or out of stock? | Inventory | Needs approved minimum-stock and unit semantics |
| Which items are expired or near expiry? | Inventory | Needs expiry precision, timezone, and safety policy |
| Which shortages/nواقص need action? | Inventory/Purchases | Legacy source is incomplete; matching policy is open |
| Which products are رواكد? | Inventory/Product | Needs demand window and stock definition; no legacy formula is proven |
| How did an employee/cashier perform? | Sales/Employees | Needs authorized actor scope and approved performance definition |
| What cash, receivable, payable, or profit exists? | CashFinancial | Blocked until financial codebook and posting facts are approved |
| What changed during migration? | LegacyImport/Reports | Must use reconciliation exceptions, not silent blending |

## Scope for the first approved slice

The first implementation slice, after owner approval, should be a narrow set of read-only operational reports built over authoritative domain contracts:

- source populations and reconciliation exceptions;
- posted sales/purchases counts and line counts, only where posting state is explicit;
- inventory current-state/expiry/shortage views after Inventory defines their source of truth;
- returns as a separate document family;
- freshness, provenance, date basis, and permission indicators on every report.

The initial dashboard must not claim net revenue, COGS, margin, profit, cash collected, customer debt, supplier payable, historical stock-as-of, or turnover from the current legacy evidence.

## Out of scope until separately approved

- accounting ledger, trial balance, profit and loss, cash drawer close, or payment settlement;
- historical stock reconstruction from purchases minus sales;
- automatic batch/unit conversion, FEFO, or expiry blocking;
- customer or supplier balance editing from report screens;
- a reporting warehouse, ETL scheduler, cache, materialized view, or separate reporting database;
- broad exports containing customer contacts, employee-sensitive data, or financial details without a permission contract.

## Report contract minimum

Every report definition must declare: metric IDs, source owner, grain, date basis and timezone, store scope, inclusion/exclusion rules, return treatment, status filter, units/currency/precision, freshness, permission, pagination/sort, export behavior, reconciliation evidence, and unresolved decisions. A report with any missing item is not implementation-ready.
