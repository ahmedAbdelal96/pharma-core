# Historical Cutover and Reconciliation

Reports keeps three populations separate:

| Population | Meaning | Use |
|---|---|---|
| Legacy evidence | Preserved SQL Server source rows and import observations | Read-only source history, review, and coverage counts |
| PharmaCore facts | Modern approved documents, postings, balances, and stock | Operational dashboard and current statements |
| Reconciled continuity | Explicit stable source-to-target linkage and review status | Migration reconciliation only |

The dashboard does not union legacy sales with modern sales. Legacy `insert_date` is source chronology, not the sale business date. Imported legacy invoices do not create modern stock or financial effects.

Modern reports use owning-module post dates in UTC. The opening-stock snapshot is current inventory state, not historical daily inventory. No report reconstructs old inventory by replaying sales or purchase history.

Legacy reconciliation continues to preserve the source tuple, target links where present, classification, row reconciliation, exceptions, snapshot lineage, and import run. Unknown dates, unit conversions, customer sentinel, or financial directions remain unpromoted.

Cutover policy: after PharmaCore becomes operational source of truth, the LegacyImport PostCutover policy blocks all legacy mutations. Reports may read preserved evidence and completed refresh statuses; they never update source data.
