# Historical Cutover and Reconciliation

## Three reporting populations

Reports must keep these populations visibly separate:

| Population | Meaning | Allowed use |
|---|---|---|
| Legacy evidence | Source rows and aggregate diagnostics before semantic promotion | Historical source/reconciliation views |
| PharmaCore facts | New approved domain documents, postings, balances, and inventory effects | Operational reports |
| Reconciled continuity | Explicit mapping between the two with status and evidence | Migration review and controlled continuity reports |

Do not silently union legacy and PharmaCore rows, and do not make a source aggregate look like a new posted fact.

## Date model

Every report declares one date basis and timezone:

- `legacy_source_inserted_at`: when the legacy row was written, where available;
- `legacy_business_date`: only when the source field and owner meaning are verified;
- `posted_at`: PharmaCore domain posting instant;
- `imported_at`: when a source row entered the migration pipeline;
- `cutover_at`: the approved boundary between source history and new operations.

Sales cannot currently use a verified historical business date because `bill_date` is missing on all exact headers. Purchases have both `bill_date` and `insert_date`, but neither may be silently treated as universal business truth.

## Reconciliation ledger requirements

The migration/reconciliation process must preserve a source tuple `(source_system, source_table, source_id)` and record:

- target identity, if created;
- mapping classification (`VERIFIED`, `INFERRED`, `UNKNOWN`, `REJECTED`, `DEFERRED`);
- row/count reconciliation and amount/quantity reconciliation where a formula is approved;
- source and target date basis;
- reason code for every reject, unresolved reference, duplicate, or missing value;
- run ID, source restore identity, cutover timestamp, and operator/approval evidence.

Reports reads reconciliation status; it does not hide exceptions to make a dashboard look complete.

## Acceptance gates before historical reports

- exact source populations reconcile with zero unexplained row loss;
- duplicate and ambiguous keys are retained and explicitly reviewed;
- no inferred unit, batch, customer, financial direction, or date is promoted as fact;
- returns are separate and idempotency is demonstrated;
- inventory uses one approved baseline path and does not double-count movement evidence;
- financial effects are classified by CashFinancial, not by report joins;
- late legacy changes and reruns have an explicit cutover policy;
- sample report totals are independently recomputed from the approved target facts.

## Initial cutover reporting

Before those gates pass, expose a migration review report with source counts, matched/unmatched counts, duplicate groups, rejected/deferred counts, and freshness/provenance. Do not expose “complete”, “balanced”, or “profit” badges based solely on successful import execution.
