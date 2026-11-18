# Customers — Walk-In, Sales, and Financial Integration

## Walk-in attribution contract

The source evidence is strong but does not prove the old application's UI behavior: 24,616 exact sale headers and all 1,183 exact return headers use raw `customer_id=0`; 40 sale headers match the 25-row Customer master. The modern contract should therefore model attribution explicitly:

| Attribution | Meaning | Customer identity | Historical source evidence |
|---|---|---|---|
| `WalkIn` | Ordinary sale/return with no registered customer selected | None required | Preserve raw `0` for migrated rows. |
| `RegisteredCustomer` | Sale intentionally linked to an approved target customer | Required and resolved | Preserve source `customer_id` and target mapping. |
| `HistoricalUnknown` | Legacy row has a sentinel/blank meaning that cannot be safely classified | None created | Preserve raw value and reason. |
| `UnresolvedLegacyReference` | Nonzero source reference cannot map deterministically | None created | Stage source tuple, reject/defer reason, and reconcile. |

Sales may require a registered customer only for an approved credit, contract, delivery, customer-history, or other policy flow. A walk-in sale must not create or mutate a fake Customer record.

## Customers → Sales public contract

Customers exposes only a narrow read contract, for example:

- resolve an approved customer by target ID/source mapping;
- return privacy-safe display data and lifecycle/selection eligibility;
- return an explicit `WalkIn`/`RegisteredCustomer`/`Unknown` policy result;
- return approved credit/contract eligibility only when Customers owns the policy and CashFinancial has supplied authoritative financial state.

Sales owns the sale header, line snapshots, customer attribution snapshot, source customer reference, posting/idempotency key, and return authorization. It must not read Customers private EF entities or write Customer balances.

## CashFinancial boundary

The profile found `customer_current_money`, `customer_max_money`, and `Gedo_customers` money fields with mixed zero, negative, and fractional distributions; `Gedo_customers.gf_id` text-matches all 78 `Gedo_Financial` candidates; and `gf_from_id`/`gf_to_id` overlap Customer IDs without a verified type codebook. None of that proves debt, credit, payment, refund, opening balance, or ledger direction.

CashFinancial owns the authoritative read contract for:

- reconciled customer balance as of a stated time;
- approved credit availability and policy result;
- payment/refund status and pending/uncertain effects;
- ledger source references and reconciliation state.

Customers may display these results through a typed read contract but must not cache an independently editable balance. `Unknown`, `Unreconciled`, and dependency-unavailable are explicit responses, not zeros.

## Reports boundary

Reports consumes reconciled customer identity and posted Sales/CashFinancial facts. Every report defines:

- customer identity basis and treatment of walk-in/sentinel rows;
- source/business date basis, especially where legacy sale dates are missing;
- whether financial values are posted, historical snapshots, or unresolved;
- duplicate/merge treatment and freshness;
- permission and privacy scope.

Reports must not turn `customer_current_money`, `Gedo_customers.total`, or a sale total into a balance formula.

## Identity/Employees boundary

Identity/Employees authorizes staff actions and supplies actor attribution. Customer IDs are not accounts, credentials, roles, or employees. Legacy `insert_uid`/`update_uid` values are preserved as source audit evidence and never mapped to a default user without deterministic evidence.

## LegacyImport boundary

LegacyImport stages `Customer`, `Customer_Class`, `Customer_Area`, `customer_contracts`, `Gedo_customers`, sale/return customer references, and financial candidate links. It owns source mapping, rejects, duplicate-review queues, and reconciliation evidence; it does not decide whether a money field is debt or whether a sentinel is a real person.
