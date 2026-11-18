# Cash and Financial Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-18
**Owner:** Cash/Financial
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own cash movements, payment/tender records, shifts, accounts, receivables/payables, and financial reconciliation only after accounting semantics are verified. It is not a place to infer totals from unrelated legacy tables.

## Legacy evidence

- Exact verified source evidence for this restore is `Gedo_Financial=25,866` (the inventory metadata count `25,877` is stale by 11), `Account_Tree=114`, `Cash_depots=5`, `Checks=0`, and `Cash_disk_close=0`. The inventory contains no exact tables named `Account_types`, `Shift`, `Shift_details`, `Safe`, `Safes_transactions`, or `Payments`; do not carry those names/counts into product design without a separately verified schema version.
- Customer-linked structures are `Gedo_customers=78`, `Gedo_installment=0`, `installment=0`, `installment_state=0`, and `Tuning_accounts=0`. Their names and columns are evidence only; no debt, installment, payment, or ledger meaning is approved.
- Financial source names and relationships do not by themselves establish journal meaning or double-entry semantics.
- Purchase/sale headers contain commercial totals but their accounting effect requires explicit mapping and reconciliation.
- Suppliers/Purchases profiling found `Gedo_Vendors.gf_id` matches only 232/833 rows and `Purchase_header.gf_id` matches only 1/811 rows. `gf_gedo_type`, `gf_from_type`, and `gf_to_type` are low-cardinality raw values without a verified codebook; they remain UNKNOWN, not payable/payment semantics.
- Sales/POS profiling found all 24,656 `Sales_header.gf_id` values present, with 24,616 matching `Gedo_Financial`; the source `gf_*_type` buckets remain undecoded. Network money is zero across the observed sales population, `money_change` has an extreme outlier, and several cash/total values are zero or negative. These are reconciliation findings, not payment/tender semantics.

## Actors and workflows

Cashiers open/close الوردية, record tender and refunds, and reconcile the drawer. Authorized finance users review balances and adjustments. Posting must be source-document driven and reversible with a reason.

## Ownership and consumers

Cash/Financial owns cash events and approved financial records. Sales/Purchases emit business-document effects; Customers/Suppliers may expose balances only through an approved read contract; Reports consumes reconciled facts. No module may silently overwrite a posted financial event or infer one from a money column, `gf_id`, or supplier-history row.

## Migration and reconciliation

Preserve source identifiers, dates, amounts, currencies, references, account codes, and raw status/type values. Load only after classifying whether each row is a cash event, balance, journal, or report snapshot. Reconcile by document, shift, account, and period; surface unexplained residuals.

## Risks and open decisions

Resolve accounting scope, chart-of-accounts authority, payment/tender taxonomy, shift closure, currency/rounding, returns/refunds, and whether legacy financial rows are authoritative or derived.

**Readiness:** NOT READY — accounting semantics and source-version scope are explicitly unverified.

## Sales/POS boundary correction — 2026-11-18

Sales owns the commercial document and immutable money snapshots; CashFinancial owns tender, drawer, refund, and ledger meaning. No sale total, `bill_cash`, `money_change`, `network_money`, or `gf_id` may be converted into a posted payment until the payment taxonomy, rounding, split/credit behavior, shift scope, and reconciliation formula are approved.
