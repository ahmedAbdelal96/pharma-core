# Reporting and analytics reference

Reporting and analytics is a future approved direction for PharmaCore. Exact metrics, formulas, filters, freshness, permissions, exports, and reconciliation rules require product approval and verified legacy semantics; reports must reconcile against migrated legacy history rather than inventing a disconnected dataset.

## Questions to confirm

- Which report answers which operational decision?
- What is the authoritative source and date/time basis?
- What filters, dimensions, totals, and grain are required?
- Which calculations belong in the backend and how are they reconciled?
- What freshness and pagination limits are acceptable?
- Who may see the report and which records are hidden?
- Are export and printing required, and what limits apply?

## Implementation guidance

The backend should expose an explicit DTO/query contract, server-side filters and pagination, safe authorization, and authoritative calculations. The frontend should render filters, KPI/table/chart views, loading/empty/error states, and cached queries without recalculating business totals. Do not invent profit formulas, expiry thresholds, reconciliation logic, or export formats from this reference.

