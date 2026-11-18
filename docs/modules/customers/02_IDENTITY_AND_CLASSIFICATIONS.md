# Customers — Identity, Classifications, and Lifecycle

## Identity ownership

Customers owns the target customer identity and privacy-safe profile. It does not own sale documents, financial postings, employee accounts, or legacy staging. The target identity is proposed as a new PostgreSQL key with an explicit source-mapping record; `Customer.customer_id` remains a preserved legacy identifier, not an automatically reused target key.

## Source-to-target evidence policy

| Legacy evidence | Confidence | Proposed handling |
|---|---|---|
| `Customer.customer_id` | VERIFIED key shape; 25 distinct rows | Preserve as source identity mapping; do not use `0` as a real Customer ID. |
| `customer_code` | VERIFIED nonblank/unique in this restore | Preserve as a source code candidate; target uniqueness scope requires owner approval and source-system scope. |
| Arabic name | VERIFIED populated for 25/25 | Preserve exactly as source text with privacy controls; no normalization that changes identity. |
| English name | VERIFIED absent for 25/25 | Preserve null/blank; do not translate or synthesize. |
| Mobile/telephone/address | VERIFIED sparse and nonduplicated in observed nonblank candidates | Preserve null/blank states; search/display policy requires privacy approval. |
| `active`/`deleted` | VERIFIED raw flag distributions; meaning UNKNOWN | Preserve raw flags and map to an explicit review state until application behavior is verified. |
| `insert_*`/`update_*` | VERIFIED audit fields with missing updates | Preserve actor/date when present; unresolved actor/date stays unresolved. |
| `customer_insurance_code` | VERIFIED blank for all 25 | Preserve field evidence only; no insurance workflow is implied. |

## Canonical identity and duplicate review

The proposed target identity contains:

- a generated target identifier;
- source-system/table/key mapping with uniqueness over the source tuple;
- privacy-reviewed name/contact fields;
- explicit lifecycle state and reason;
- review metadata and optimistic-concurrency token;
- optional, approved classification references;
- no independently editable balance.

Duplicate candidates are reviewed, never silently merged. Search may surface possible matches using approved normalized signals, but a name, phone, mobile, address, or customer code alone cannot merge records. A merge decision must record the surviving target identity, losing source identities, actor, reason, evidence, effective time, and redirect behavior. Historical sales keep their original source customer mapping and immutable snapshot even after an approved identity merge.

## Lifecycle

The proposed lifecycle is non-destructive: `Active`, `Retired`, `DuplicateReviewed`, `MigrationUnresolved`, or `SourceOnly` are product concepts, not legacy meanings. A user may retire a customer only through an authorized workflow that preserves history. The raw `active` and `deleted` flags remain available for migration review; they are not converted to a destructive delete or a default active state without approval.

## Classes and areas

- `Customer_Class` has 2 rows and all 25 Customer references match it. Preserve source class IDs and labels; do not infer customer segment, discount, credit, or legal status from the table name.
- `Customer_Area` has 1 row and all 25 Customer references match it. Preserve the area reference; do not call it a branch, delivery zone, or sales territory without operational evidence.
- `sale_class_id`, `sales_man`, and `customer_major` are raw source fields requiring separate review. They do not become target ownership or authorization relationships by name.

## Contracts and insurance-like fields

`customer_contracts` is an exact zero-row structure. All 25 `Customer.contract_id` values are zero-like, and no nonzero Sales/return contract reference matched a contract row. This supports a structural/deferred classification, not a complete insurance or contract-billing capability.

`customer_insurance_code` is blank for all 25 source customers. The target must not expose an insurance workflow, calculate insurer responsibility, or import an insurance identity from this field. Any future insurance/contract capability requires separate requirements, privacy rules, authorization, and CashFinancial reconciliation.

## Privacy and security rules

- Customer search is server-side, paginated, permission-gated, and purpose-limited.
- Logs and telemetry contain IDs, counts, and correlation IDs only; no names, contact details, addresses, account values, or search terms unless a separately approved redaction policy permits them.
- Customer details are not returned to unauthorized staff merely because a sale references the source ID.
- Identity/Employees authorizes staff actions; Customers never authenticates a person or imports legacy password material.
- Export and bulk lookup are separate approved capabilities, not incidental list-endpoint behavior.
