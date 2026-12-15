# Legacy Import — Risks, Decisions, and Readiness

**Status:** `DRAFT PRODUCT CATALOG PROMOTION AVAILABLE — OPERATIONAL CUTOVER BLOCKED`
**Evidence baseline:** 2026-12-15, isolated read-only LocalDB restore and aggregate product profiling

## 1. Current readiness verdict

The discovery architecture remains the authority for full migration. The bounded staging implementation now supports an explicitly initiated, idempotent promotion of verified product rows into Draft catalog records. Source unit and price meanings remain review-only; the promotion does not activate products, create stock, or replay sales or finance. Production cutover and unresolved domain mappings remain blocked until their decisions, receiving-domain contracts, and a complete sanitized rehearsal satisfy the required gates.

## 2. Critical risks

| Risk | Evidence/impact | Required decision or control |
|---|---|---|
| Source identity and password semantics | Five employee identities and 2,065 login-history rows exist; legacy password hashes are not safe to reuse | Approve controlled account enrollment/reset and historical actor attribution |
| Employee lifecycle ambiguity | Raw active/deleted flags are all zero and semantics are not verified | Approve mapping for Active/Suspended/Retired/Deactivated and account lockout separation |
| Inventory snapshot vs movement replay | Product_Amount and movement families coexist; replay can double-count stock | Approve one baseline strategy and prove quantity reconciliation |
| Historical financial meaning | Gedo_Financial is a mixed historical ledger with no approved codebook | Approve historical-fact treatment, opening-balance policy, and exception ownership |
| Missing/ambiguous sales identifiers | Sales header bill/date fields are incomplete in the legacy evidence | Approve synthetic display/reference policy without inventing source identity |
| Returns and cross-domain joins | Returns and financial/product joins require domain decisions | Approve historical attribution and no-operational-replay rule |
| Late changes at cutover | A clock-only watermark is not reliable for all source tables | Approve freeze/watermark and late-arrival handling |
| Operational recovery | Partial promotion can create inconsistent domain visibility | Require rehearsal of retry, recovery, and forward-fix paths |
| Product sellability | Legacy packaging factors and prices are not approved operating facts | Keep products Draft until packaging evidence and effective prices are reviewed and approved |
| Identifier collisions | A legacy snapshot contains duplicate normalized barcode evidence | Preserve every source identifier with provenance and mark collisions ambiguous for explicit review |

## 3. Owner decisions required

1. Approve the complete 113-table inventory and its 57 archive/preserve, 32 transform, and 24 defer dispositions, or identify exact rows to change.
2. Approve the target source-identity and idempotency contract.
3. Approve employee/account lifecycle and controlled account enrollment/reset.
4. Approve product, vendor, stock, purchase, sales, customer, and finance mapping contracts with the receiving-domain owners.
5. Approve historical financial facts versus opening balances and prohibit automatic legacy posting until the codebook is verified.
6. Approve rehearsal acceptance thresholds, exception tolerance, evidence retention, and separation of duties.
7. Approve freeze/watermark, late-arrival, application-switch, hypercare, and rollback/forward-recovery policies.
8. Approve whether the migration console is part of the first operational release and its final Arabic workflow labels.

## 4. Completion gates for implementation

- Owner decisions above are recorded in `docs/decisions/DECISION_REGISTER.md`.
- All source and target field decisions are classified `VERIFIED`, `INFERRED`, or `UNKNOWN`.
- The exact isolated source snapshot is reproducible and the 113-table checker passes.
- The bounded LegacyImport backend, PostgreSQL migration, and frontend contracts are separately reviewed against this package.
- Sanitized end-to-end rehearsal passes with evidence for source backup-set selection, browser upload, chronology, reconciliation, security, restart, rejects, cutover, and recovery.
- Production execution remains blocked until a final cutover authorization is bound to the final snapshot and manifest digest.
- The local product-catalog promotion is repeatable and preserves unresolved values as candidates; it is not a production cutover approval.

## 5. Related evidence

- [`01_SOURCE_INVENTORY_AND_DISPOSITION.md`](./01_SOURCE_INVENTORY_AND_DISPOSITION.md)
- [`05_DATA_QUALITY_EXCEPTIONS_AND_RECONCILIATION.md`](./05_DATA_QUALITY_EXCEPTIONS_AND_RECONCILIATION.md)
- [`09_REHEARSAL_CUTOVER_ROLLBACK_AND_RECOVERY.md`](./09_REHEARSAL_CUTOVER_ROLLBACK_AND_RECOVERY.md)
- [`docs/database/LEGACY_TABLE_COVERAGE_MATRIX.md`](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)
- [`docs/database/migration-and-reconciliation-strategy.md`](../../database/migration-and-reconciliation-strategy.md)
- [`docs/decisions/DECISION_REGISTER.md`](../../decisions/DECISION_REGISTER.md)

