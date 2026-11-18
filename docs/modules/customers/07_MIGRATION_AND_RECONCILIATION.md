# Customers — Migration and Reconciliation

## Source scope and exact gates

| Source population | Exact count | Required migration treatment |
|---|---:|---|
| `Customer` | 25 | Stage, map, and preserve every source ID; no silent drop. |
| `Customer_Class` | 2 | Preserve source rows and labels; target use remains policy-gated. |
| `Customer_Area` | 1 | Preserve source row and all 25 candidate references. |
| `customer_contracts` | 0 | Preserve schema classification and zero-row evidence; do not fabricate contracts. |
| `Gedo_customers` | 78 | Stage financial/history candidates with source mapping; do not post balances. |
| Exact `Gedo_Financial` | 25,866 | CashFinancial classification only; metadata 25,877 is stale by 11. |
| Exact `Sales_header` | 24,656 | Preserve all headers and customer attribution classification. |
| Exact `Sales_details` | 39,747 | Reconcile through Sales; customer attribution covers 73 registered-linked and 39,674 walk-in/sentinel lines. |
| Exact `Back_sales_header` | 1,183 | Preserve all returns; all observed customer references are raw sentinel `0`. |

## Deterministic mapping procedure

1. Record source backup identity, database, analysis run, and read-only verification.
2. Stage source rows with `(source_system, source_table, source_id)` and a schema/version marker.
3. Validate exact counts using `COUNT_BIG(*)`, not stale `sys.partitions` values.
4. Map `Customer` IDs to generated target IDs through a unique source-mapping tuple.
5. Preserve raw null, blank, zero-like, flag, class, area, contract, insurance, audit, and money fields in migration evidence; do not turn them into product defaults.
6. Map class and area references only after validating their source IDs; preserve unresolved/rejected mappings explicitly.
7. Classify `customer_contracts=0` as a zero-row source structure; do not create a target contract or insurance record.
8. Map `Gedo_customers.customer_id` to Customer (78/78 candidate coverage) and `gf_id` to financial source evidence (78/78 text matches), without posting any money.
9. Classify Sales/return references: raw `customer_id=0` → `WalkIn`/historical sentinel; matched nonzero IDs → `RegisteredCustomer`; any future unmatched nonzero ID → `UnresolvedLegacyReference`.
10. Preserve customer attribution snapshots and source IDs on historical Sales/return records; never rewrite a source sentinel into a newly invented Customer.
11. Keep financial source rows in CashFinancial staging until type, direction, balance, and reconciliation rules are approved.
12. Produce a reconciliation report with source count, mapped count, rejected/deferred count, duplicate-review count, and unexplained residual; require residual zero or an explicitly approved exception.

## Duplicate and collision handling

The current source has zero duplicate groups for nonblank customer codes, mobiles, and telephones, but this is not proof of universal identity. Preserve all 25 records, run target duplicate candidate review, and never merge automatically. A rejected or deferred duplicate remains queryable by source mapping and does not disappear from historical attribution.

## Idempotency and reruns

An import run is identified separately from source identity. Re-running the same source snapshot updates staging/reconciliation state deterministically, does not create a second target Customer for the same source tuple, and does not repost a financial or Sales effect. Changes to a source row are compared as evidence and require an approved update policy.

## Financial and cutover gates

- No customer balance is imported as authoritative from `customer_current_money`, `customer_start_money`, `customer_max_money`, `Gedo_customers.total`, `gf_value`, or type fields without CashFinancial classification and reconciliation.
- No credit eligibility is granted because a field is nonzero; `Unknown` remains a safe result.
- Sales history is accepted only when headers/details, source customer attribution, missing date/invoice metadata, and return links reconcile with the Sales study.
- Reports do not become a migration validator by recomputing balances; reconciliation uses owning-module facts.
- Cutover requires a final dated source snapshot, repeatable dry run, approved financial opening policy, explicit walk-in policy, and documented late-change handling.
