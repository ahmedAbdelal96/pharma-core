# 01 — Source Inventory and Migration Disposition

**Status:** VERIFIED INVENTORY / PROPOSED DISPOSITIONS — OWNER APPROVAL REQUIRED
**Authority:** [`LEGACY_TABLE_COVERAGE_MATRIX.md`](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md) and [`legacy-schema-inventory.md`](../../database/legacy-schema-inventory.md)

## Inventory contract

The coverage matrix is the row-level inventory for all **113** legacy SQL Server user tables. It is checked by `scripts/check-legacy-table-coverage.ps1`; the latest check reports 113 inventory tables and 113 matrix rows with exactly-once classification. This document intentionally does not duplicate all 113 rows. The matrix remains the authoritative source-table list, row/metadata count, candidate owner, identifier evidence, data class, disposition, confidence, complexity, criticality, open questions, and evidence link.

Current disposition totals are **57 `ARCHIVE/PRESERVE`**, **32 `TRANSFORM`**, and **24 `DEFER`**. No row is silently excluded and no disposition means that the table is approved for live operational posting. `TRANSFORM` means a domain-owned mapping may be proposed after validation; it does not authorize a stock, sale, purchase, payment, or balance effect.

## Required row-level decisions

For every matrix row, the import run must carry these decisions without adding a second source-of-truth inventory:

| Requirement | Matrix/source of truth | Import interpretation |
|---|---|---|
| Exact source name | `Source table` | Case-preserve the SQL Server name; the tuple is case-sensitive for evidence even if SQL Server comparison is not |
| Count | `Rows` plus exact profile when available | Mark `EXACT` or `METADATA_ONLY`; stale metadata is a reconciliation finding, never a target count |
| Business owner | `Candidate owner` | Domain owner validates meaning; LegacyImport owns mechanics and evidence |
| Technical responsibility | This package | Stage, map, validate, reconcile, reject/defer, and record provenance; never invent domain effects |
| Target mapping | `Migration disposition` plus domain contract | A target UUID is new; source ID remains in the mapping record |
| Dependency order | [02](./02_DEPENDENCY_AND_IMPORT_ORDERING.md) | A table cannot promote before its required parent mapping and domain gate |
| Data sensitivity | `Data class` plus [06](./06_SECURITY_PRIVACY_AND_HISTORICAL_ATTRIBUTION.md) | Restrict access and retention according to the most sensitive field, not the table label |
| Reconciliation | [05](./05_DATA_QUALITY_EXCEPTIONS_AND_RECONCILIATION.md) plus domain study | Count, key, reference, semantic, and effect gates are separate |
| Blocking decisions | `Open questions` and [10](./10_RISKS_DECISIONS_AND_READINESS.md) | Unknown remains `UNKNOWN`; no default or guessed relationship is allowed |

## Source population anchors

Exact aggregate evidence exists for the major populated domains: `Employee=5`, `Jobs=8`, `EMP_CONTROL=5`, `user_login=2,065`, `Product_Amount=9,692`, `Vendor=161`, `Companys=1,221`, `Product_Vendor=6,092`, `Purchase_header=811`, `Purchase_details=13,555`, `Back_purchase_header=3`, `Back_purchase_details=61`, `Sales_header=24,656`, `Sales_details=39,747`, `Back_sales_header=1,183`, `Back_Sales_details=1,388`, `Customer=25`, `Gedo_customers=78`, and `Gedo_Financial=25,866`. Some matrix counts are metadata-only and explicitly remain so until an exact aggregate profile is executed.

Zero-row tables remain inventory records. A zero row proves only that no rows were observed in this restore; it does not authorize deleting the structure or claiming the workflow never existed.

## Disposition vocabulary

- `TRANSFORM`: stage and validate, then map to an owner-approved target or preserve unresolved rows.
- `ARCHIVE/PRESERVE`: retain source evidence and provenance; no live effect is implied.
- `DEFER`: preserve schema/count/classification and block semantic mapping until a decision or profile exists.
- No unapproved `EXCLUDE` disposition is currently present.
