# CashFinancial — Financial Operations Study

| Field | Value |
|---|---|
| Status | Historical financial evidence archive implemented; operational financial reconciliation remains evidence-gated |
| Evidence date | 2026-11-18 |
| Owner | CashFinancial |
| Evidence source | `PharmaCoreLegacyAnalysis_20261117`, isolated LocalDB, `READ_ONLY=True` |
| Profiler | [`scripts/profile-legacy-cash-financial.sql`](../../../scripts/profile-legacy-cash-financial.sql) |
| Authority | Legacy inventory, exact aggregate profile, approved architecture contract, owner decisions |

## Purpose

This package documents the legacy financial evidence and CashFinancial implementation. A versioned historical evidence archive, relationship reconciliation API, and Arabic search/detail screen are implemented. Modern sales tender, refunds, customer collections, and customer receivables remain owned by the CashFinancial domain. Legacy amounts are not posted because the source does not establish financial direction, settlement semantics, or a trustworthy opening-balance basis. Legacy values are classified as `VERIFIED`, `INFERRED`, `UNKNOWN`, or `PROPOSED`; a source-row match is never treated as an accounting codebook.

## Study map

1. [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md) — restore provenance, exact counts, schema scope, and safe profiling boundary.
2. [`02_FINANCIAL_SOURCE_INTERPRETATION.md`](02_FINANCIAL_SOURCE_INTERPRETATION.md) — `Gedo_Financial` fields, type combinations, chronology, and candidate document links.
3. [`03_ACCOUNT_CASH_CUSTOMER_SUPPLIER_RELATIONSHIPS.md`](03_ACCOUNT_CASH_CUSTOMER_SUPPLIER_RELATIONSHIPS.md) — account tree, cash depots, banks, customer/supplier history, and zero-row structures.
4. [`04_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md`](04_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) — minimum pharmacy financial workflows and scope alternatives.
5. [`05_PAYMENTS_REFUNDS_SHIFTS_POSTING.md`](05_PAYMENTS_REFUNDS_SHIFTS_POSTING.md) — tender, refund, cashier-session, and posting consistency design.
6. [`06_DOMAIN_MODEL_SOURCE_OF_TRUTH_INVARIANTS.md`](06_DOMAIN_MODEL_SOURCE_OF_TRUTH_INVARIANTS.md) — target ownership, lifecycle, and financial invariants without implementation.
7. [`07_UX_ARCHITECTURE.md`](07_UX_ARCHITECTURE.md) — Arabic RTL navigation, states, permissions, and reconciliation-safe UX.
8. [`08_BACKEND_POSTGRESQL_CONTRACTS.md`](08_BACKEND_POSTGRESQL_CONTRACTS.md) — future module boundaries, PostgreSQL principles, and cross-module contracts.
9. [`09_MIGRATION_RECONCILIATION_AND_OPENING_BALANCES.md`](09_MIGRATION_RECONCILIATION_AND_OPENING_BALANCES.md) — deterministic staging, opening-balance policy, and reconciliation gates.
10. [`10_RISKS_DECISIONS_AND_ACCEPTANCE.md`](10_RISKS_DECISIONS_AND_ACCEPTANCE.md) — unresolved owner decisions, review checklist, and readiness verdict.
11. [`11_LEGACY_FINANCIAL_MIGRATION_IMPLEMENTATION.md`](11_LEGACY_FINANCIAL_MIGRATION_IMPLEMENTATION.md) — implemented evidence archive, deterministic links, and no-posting boundary.

## Verified baseline

- `Gedo_Financial` has **25,866 exact rows**; the older metadata inventory says 25,877 and is stale by 11.
- `Gedo_Financial.gf_id` is non-null and unique for all 25,866 rows. `gf_value` is non-null, positive, and non-zero for all rows; this does not prove receipt, payment, debit, credit, or journal meaning.
- `Gedo_Financial.gf_code` is SQL NULL for all 25,866 rows; it is not a usable report/business key. The earlier non-null claim was corrected by an explicit Phase-zero rerun.
- Raw type combinations are concentrated but undecoded: the dominant combination is `gf_gedo_type=7`, `gf_from_type=10`, `gf_to_type=1`, `gf_form_type=11` with 24,616 rows; the Sales header references align to that combination, but the labels remain unknown.
- Sales references: 24,616/24,656 `Sales_header.gf_id` values match; 40 headers have zero references. Purchase references: 1/811 `Purchase_header.gf_id` matches. All 1,183 sales-return and 3 purchase-return header references match, but 3 purchase-return financial IDs overlap Sales references.
- Candidate reference families are not disjoint: 25,855 distinct matched financial IDs were referenced by the profiled source families, 254 by more than one family, and all 3 purchase-return IDs overlapped Sales references. This requires source-aware reconciliation and forbids automatic posting from joins.
- Customer history links: 78/78 `Gedo_customers` rows match both Customer and financial text references. Supplier history links: 833/833 match Vendor, but only 222/833 match a financial text reference.
- `Account_Tree` has 114 rows and every non-zero `account_major` candidate matches an account ID; hierarchy usage and accounting classification remain unverified. `Cash_depots` has 5 rows, all with a bank reference that did not match the 2-row `Co_bank` table.
- `Cash_disk_close`, `Checks`, `Tuning_accounts`, `Gedo_employee`, `Gedo_installment`, `installment`, `installment_state`, and `Employee_cash_advance` are empty in this restore; `Tuning_accounts_reason` has 6 reason rows. No exact `Shift`, `Safe`, `Payments`, or `Safes_transactions` table is established.

## Ownership rule

CashFinancial is the future authority for approved payment effects, customer/supplier receivable or payable effects, cash movements, reconciliation state, and reversals. Sales and Purchases own commercial documents and immutable source snapshots. Customers and Suppliers expose identity and eligibility/read contracts; they do not maintain independently editable live balances. Reports consumes reconciled facts and must show provenance and status.

## Safety boundary

No legacy row is promoted to a payment, receivable, payable, cash movement, journal entry, opening balance, or shift close until its source identity, type classification, direction, document relationship, amount/date policy, and reconciliation result are approved. The original backup was not modified, and no raw financial record, account number, cheque number, contact value, credential, or connection string belongs in this repository.

Implementation remains blocked pending the owner decisions listed in [`10_RISKS_DECISIONS_AND_ACCEPTANCE.md`](10_RISKS_DECISIONS_AND_ACCEPTANCE.md).

Modern operational implementation status is tracked separately in [`R2_IMPLEMENTATION_STATUS.md`](R2_IMPLEMENTATION_STATUS.md). The legacy decision log remains authoritative for classifying legacy rows; unresolved historical accounting meaning does not block the separately verified CashFinancial operating workflows.

### R3 employee salary expenses

Employee monthly salary payments use the existing `SALARIES` expense category and normal immutable `FinancialDocument`/`AccountMovement` contracts. The employee salary module snapshots each monthly obligation and asks CashFinancial to post each actual payment within the same PostgreSQL transaction. Salary payment history is not an additional financial ledger. A normal permissioned expense reversal changes the financial document state; the salary view then reopens the unreversed amount while retaining the original payment evidence. Approved salary obligations are not cash expenses until actually paid.
