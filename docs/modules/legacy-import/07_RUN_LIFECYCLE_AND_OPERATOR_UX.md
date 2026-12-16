# Legacy Import — Run Lifecycle and Operator UX

**Status:** Unified pre-cutover refresh implemented; operational imports remain disabled after cutover
**Owner:** LegacyImport module with Platform, Identity, and each receiving domain
**Scope:** A controlled migration run, not a background synchronization service

## 1. Operator model

LegacyImport is an operationally sensitive capability. The operator must be explicitly authorized and the action must be attributable to a named PharmaCore user, an approved migration window, and an immutable run manifest. `legacy.import.initiate` permits preparation or execution of an approved run. `legacy.cutover.authorize` is never a permanent built-in-role or direct grant in the first release; it is satisfied only by the run-bound approval artifact created by the verified OWNER and consumed by a distinct execution operator. Read-only review, reject review, reconciliation review, and cutover authorization are separate responsibilities.

The UI is an RTL operational console using Egyptian pharmacy terminology. It must show the source database identity, snapshot ID, captured-at time, source watermark, mapping version, target environment, operator, approval state, and whether the run is rehearsal, validation-only, or cutover. It must never display passwords, credential hashes, raw sensitive customer data, or unrestricted legacy rows.

## 2. Run states

| State | Meaning | Allowed next states |
|---|---|---|
| `Draft` | Manifest is being prepared; no source data promoted | `Validated`, `Cancelled` |
| `Validated` | Preflight checks passed and required approvals exist | `Staged`, `Cancelled` |
| `Staged` | Aggregate source snapshot and staged records are captured | `Mapped`, `Failed`, `Cancelled` |
| `Mapped` | Deterministic mappings and rejects are materialized | `RehearsalLoaded`, `Failed`, `Cancelled` |
| `RehearsalLoaded` | Staged records are loaded into an isolated rehearsal target | `DomainVerified`, `Failed`, `Cancelled` |
| `DomainVerified` | Receiving domains verified target facts and invariants in rehearsal | `Reconciled`, `Failed` |
| `Reconciled` | Required domain and aggregate checks pass within approved tolerances | `ApprovedForProduction`, `Failed` |
| `ApprovedForProduction` | Owner artifact approves one exact production evidence package | `ProductionActivated`, `Failed`, `Cancelled` |
| `ProductionActivated` | Application read/write boundary is switched after health checks | `CutoverCompleted`, `ForwardRecoveryRequired` |
| `CutoverCompleted` | Hypercare and final sign-off complete | terminal |
| `RolledBackPreActivation` | Pre-write activation was withdrawn and target remains non-operational | `Closed` |
| `ForwardRecoveryRequired` | Operational writes occurred and an audited forward fix is required | `ProductionActivated`, `Closed` |
| `Failed` | A blocking technical, data, or reconciliation condition stopped the run | `Draft`, `Cancelled` |
| `Cancelled` | Run will never execute; evidence remains immutable | terminal |
| `Closed` | Run evidence, approvals, rejects, reconciliation, and recovery evidence are retained | terminal |

No UI action may skip a state, treat `DomainVerified` as production approval, retry a partially promoted domain without idempotency evidence, or turn a reject into a silent default. Retry creates a new attempt under the same run and records the reason, source watermark, mapping version, and affected domain. Before operational writes, recovery is `RolledBackPreActivation`; after operational writes, it is `ForwardRecoveryRequired`, not destructive rollback.

## 3. Screens and states

### Implemented first slice

`/legacy-import` is the first operator screen. It is read-only by default and requires `legacy.staging.view`; upload and refresh additionally require `legacy.import.initiate`. The operator either selects a `.bak` file from the configured local backup directory or uses the bounded browser file picker, then clicks `فحص وتحديث البيانات`. The screen receives a run summary for `جديد`, `متغير`, `بدون تغيير`, `يحتاج مراجعة`, and `غير موجود في آخر نسخة`. The paged review table is server-backed and shows source table/key, domain, fingerprint change, and review reason.

The primary operator workflow is `اختيار النسخة → تحديث كل البيانات → عرض النتائج`. A durable unified execution stores source/product/inventory/business stage status, counts, result snapshots, attempt count, and a safe failure code in PostgreSQL. One PostgreSQL advisory lock serializes unified executions. Completed stages are skipped on retry; source chronology and lineage are rechecked before promotion. Same-snapshot executions reuse their existing staged run and domain idempotency keys. A failed stage can be resumed from the screen after reload. Upload remains streamed into a generated safe filename, never overwrites an existing file, rejects non-`.bak` names and files above the configured size limit, removes incomplete files, and reports disk-space failures. The operator never supplies a filesystem path or SQL credential.

`LegacyImport:Mode` is an explicit cutover boundary. `PreCutover` enables the unified workflow and advanced maintenance endpoints; the default is fail-safe `PostCutover`, which blocks all legacy mutation paths. Set pre-cutover mode only in local/deployment configuration before cutover. Once PharmaCore is the operational source of truth, leave `PostCutover` enabled. Receiving-domain services remain responsible for protecting modern stock movements and financial balances; the coordinator does not post historical financial evidence.

The screen explicitly says that the result is `دليل مرحلي فقط`: no product, price, stock, invoice, payment, or balance is created. Missing/ambiguous product names, invalid quantities, and duplicate barcodes remain review evidence. A repeated backup fingerprint returns the original run instead of creating another staging snapshot.

The unified path calls the domain-owned product, opening-stock, and business import services in dependency order. The result shows product/reference/price and packaging readiness, imported/protected stock positions, customers/suppliers and their associations, historical documents, and preserved financial evidence. Existing rules retain unresolved source values as exceptions, protect manual corrections and modern movements, and do not post historical purchases/sales/returns or ambiguous financial records as operational effects. The individual service controls remain under advanced maintenance for bounded repair/review, not as the normal owner workflow.

### Local unified refresh evidence — 2026-12-16

The configured local `pharmacore_dev` target ran `stock_backup_2026_11_14_160000.bak` through the unified coordinator and then replayed the same backup. The initial run completed in 82.8 seconds; replay completed in 10.2 seconds and reused the same completed source run. PostgreSQL contains one completed unified execution for that fingerprint. Source/target evidence: 33,551 products (26,153 operationally ready; 7,398 unresolved); 9,692 stock rows (9,691 positions refreshed, one exception); two stores with one primary; 25 customers; 161 suppliers; 6,092 supplier/product links; 811 purchase invoices and 3 returns with 13,616 lines (purchase units remain unresolved); 24,656 sales and 1,183 returns with 41,135 lines; and 26,904 financial evidence rows (all held for review). No account movements or stock movements were created; the existing 9,691 stock balances/opening baselines remain one per imported position. Historical documents and existing target records were reconciled as unchanged on replay. This is a local execution record, not production cutover evidence.

1. **Run list:** filters by state, source snapshot, operator, date, and environment; includes a clear empty state and a permission-denied state.
2. **Run creation:** validates source identity and snapshot metadata before allowing a manifest to be saved; the operator must acknowledge that the source is an isolated read-only restore.
3. **Preflight:** shows pass/fail checks for source provenance, table inventory, mapping version, target schema, required secrets, target capacity, and approval separation.
4. **Run detail:** timeline of states, domain progress, row counts, accepted/transformed/rejected counts, and links to aggregate evidence.
5. **Reject review:** reason-coded, paginated, masked, export-controlled review. A reject can be corrected only by an approved mapping/version change or an explicit source-data correction; it cannot be edited into acceptance in place.
6. **Reconciliation:** source-to-staging, staging-to-target, domain invariants, financial totals, actor attribution, and unresolved exceptions. Every green check has a query/evidence reference.
7. **Cutover approval:** displays freeze window, late-change policy, backup/restore evidence, rollback decision, and required approvers. The final action is a deliberate confirmation with the exact run and watermark.
8. **Recovery:** explains whether the safe action is retry, quarantine, rollback, or forward-fix. It must not offer a destructive “clear and rerun” action.

Loading, empty, error, conflict, stale-snapshot, expired-approval, and insufficient-scope states are first-class designs. Long-running work reports progress by domain and phase, but progress is not evidence of correctness.

## 4. Audit requirements

Record immutable events for manifest creation, source verification, approval, start/stop/retry, mapping-version change, reject disposition, reconciliation sign-off, cutover authorization, rollback/forward recovery, and closure. Each event includes actor ID, timestamp, run ID, source snapshot ID, target environment, correlation ID, and reason. Raw source values are excluded from general audit logs.

## 5. Deferred product decisions

- Exact approval quorum and whether the second approver must be a different person.
- Whether operators may resume a run after process interruption or must start a new attempt.
- Retention duration and legal hold behavior for migration evidence.
- Final Arabic labels and notification channels for cutover windows.

