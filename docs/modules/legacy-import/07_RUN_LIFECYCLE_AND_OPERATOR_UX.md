# Legacy Import — Run Lifecycle and Operator UX

**Status:** Discovery contract — implementation blocked
**Owner:** LegacyImport module with Platform, Identity, and each receiving domain
**Scope:** A controlled migration run, not a background synchronization service

## 1. Operator model

LegacyImport is an operationally sensitive capability. The operator must be explicitly authorized and the action must be attributable to a named PharmaCore user, an approved migration window, and an immutable run manifest. `legacy.import.initiate` permits preparation or execution of an approved run; `legacy.cutover.authorize` is a separate owner-gated capability and is never granted by a built-in role. Read-only review, reject review, reconciliation review, and cutover authorization are separate responsibilities where the owner approves separation of duties.

The UI is an RTL operational console using Egyptian pharmacy terminology. It must show the source database identity, snapshot ID, captured-at time, source watermark, mapping version, target environment, operator, approval state, and whether the run is rehearsal, validation-only, or cutover. It must never display passwords, credential hashes, raw sensitive customer data, or unrestricted legacy rows.

## 2. Run states

| State | Meaning | Allowed next states |
|---|---|---|
| `Draft` | Manifest is being prepared; no source data promoted | `Validated`, `Cancelled` |
| `Validated` | Preflight checks passed and required approvals exist | `Staged`, `Cancelled` |
| `Staged` | Aggregate source snapshot and staged records are captured | `Mapped`, `Failed`, `Cancelled` |
| `Mapped` | Deterministic mappings and rejects are materialized | `Reconciled`, `Failed`, `Cancelled` |
| `Reconciled` | Required domain and aggregate checks pass within approved tolerances | `ApprovedForRehearsal`, `ApprovedForCutover`, `Failed` |
| `ApprovedForRehearsal` | Owner approved a non-production rehearsal | `Promoted`, `Failed`, `Cancelled` |
| `ApprovedForCutover` | Owner approved the production cutover window | `Promoted`, `Failed`, `RolledBack` |
| `Promoted` | Approved target records are visible to receiving modules | `Closed`, `RolledBack` |
| `RolledBack` | Target exposure was withdrawn or a forward-recovery run was initiated | `Closed`, `Promoted` |
| `Failed` | A blocking technical, data, or reconciliation condition stopped the run | `Draft`, `Cancelled` |
| `Cancelled` | Run will never execute; evidence remains immutable | terminal |
| `Closed` | Run evidence, approvals, rejects, and reconciliation are retained | terminal |

No UI action may skip a state, retry a partially promoted domain without idempotency evidence, or turn a reject into a silent default. Retry creates a new attempt under the same run and records the reason, source watermark, mapping version, and affected domain.

## 3. Screens and states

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

