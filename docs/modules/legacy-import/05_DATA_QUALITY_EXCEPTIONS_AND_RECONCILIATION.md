# 05 — Data Quality, Exceptions, and Reconciliation

**Status:** PROPOSED QUALITY GATES — OWNER APPROVAL REQUIRED

## Reconciliation layers

| Layer | Evidence | Pass condition |
|---|---|---|
| Provenance | Backup/source fingerprint, LocalDB identity, read-only state, schema/profile version | Exact source snapshot is recorded and immutable |
| Population | Exact `COUNT_BIG(*)` where profiled; metadata-only flag otherwise | Source rows equal mapped + rejected + deferred + preserved-only + unresolved counts |
| Identity | Source tuple, duplicate groups, target mapping | One deterministic mapping per accepted source identity; duplicates have explicit outcome |
| Referential | Parent/child and candidate joins | Matched, unmatched, sentinel, and ambiguous references reconcile by source family |
| Field | Null/blank/zero/flag/date/precision distributions | Every transformed or preserved field has a decision; no unexplained default |
| Semantic | Business meaning, unit, lifecycle, type code, financial direction | Only VERIFIED/approved mappings promote to operational facts |
| Effect | Stock, sales, purchase, return, cash, balance, posting | No duplicate effect; one owner and one transaction boundary |
| Security/privacy | Password, PII, session, financial access | No forbidden value export; permissions/audit/retention gates pass |
| Operations | Rerun, interruption, resume, cutover, late changes | Same snapshot is idempotent and recovery preserves evidence |

## Current evidence anchors and blockers

- Identity: 5 Employees, 8 Jobs, 5 EMP_CONTROL, 2,065 login history rows; actor joins in profiled Sales/Purchase/Gedo families are 100% matched. Password values were not selected and cannot be migrated.
- Products/Inventory: 33,551 Products, 9,692 Product_Amount snapshot candidates, 55,465 change candidates, 689 update candidates, 2,996 registration/update candidates, 6,433 shortages; 3,983 shortage product candidates and 4,849 vendor candidates are unmatched in the current exact profile.
- Purchases: 811 headers, 13,555 lines, 3 purchase-return headers, 61 return lines; 69/811 headers are outside the current simple `0.01` arithmetic diagnostic. This is not an approved tolerance or formula.
- Sales: exact 24,656 headers and 39,747 details; every exact detail matched header/product in the current profile; bill number/date are missing on all exact headers; 24,616 headers use customer sentinel `0`.
- Returns: 1,388 sales return lines have 12 duplicate original composite-pair groups; no automatic reversal is allowed.
- Finance: exact 25,866 Gedo_Financial rows; 254 financial IDs are reused across source families; no codebook or posting direction is approved.

## Exception contract

Every exception stores source tuple, run ID, mapping version, issue code, severity, raw-value retention class, proposed resolution, owner, status, and evidence link. Suggested issue codes include `DuplicateSourceKey`, `UnknownParent`, `AmbiguousIdentifier`, `MissingBusinessDate`, `SentinelAttribution`, `UnknownUnit`, `UntrustedExpiry`, `UnresolvedActor`, `FinancialCodeUnknown`, `SnapshotMovementOverlap`, `UnsupportedEffect`, and `SensitiveRetentionBlocked`.

An exception can be resolved, rejected, deferred, or accepted as historical-only. It cannot disappear because a batch command completed. Aggregate reports must sum every source row into one and only one disposition bucket.
