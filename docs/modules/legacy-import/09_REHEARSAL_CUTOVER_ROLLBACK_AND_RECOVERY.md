# Legacy Import — Rehearsal, Cutover, Rollback, and Recovery

**Status:** Discovery contract — production execution not authorized

## 1. Rehearsal ladder

Every rehearsal uses a new isolated target database or namespace and a sanitized/read-only source snapshot. The ladder is:

1. **Mapping rehearsal:** verify source inventory, key coverage, field dispositions, and rejects without target promotion.
2. **Staging rehearsal:** capture the full approved snapshot and prove idempotent staging.
3. **Domain rehearsal:** promote into an isolated PostgreSQL target in dependency order and run domain invariants.
4. **Operational rehearsal:** exercise operator approvals, interruption, retry, reject disposition, monitoring, and evidence export.
5. **Cutover rehearsal:** simulate freeze, watermark capture, late-change detection, final reconciliation, application switch, and recovery.

No rehearsal is successful because row counts match alone. It must satisfy domain invariants, historical attribution, financial conservation, security controls, and repeatability.

## 2. Required acceptance evidence

The rehearsal package must include:

- source snapshot identity, database state, isolation evidence, and immutable manifest digest;
- all 113 source-table dispositions and the exact table counts used by the run;
- accepted/transformed/rejected/deferred counts per table and per domain;
- source-key uniqueness and target-source reconciliation;
- product/stock, purchase, sales/returns, customer, identity/employee, and financial checks;
- unresolved exception register with owner, severity, disposition, and expiry;
- timing, throughput, restart, and resource observations;
- screenshots or equivalent UI evidence for approvals, rejects, reconciliation, and recovery states;
- sign-off by product owner, architecture, security, and the responsible receiving-domain owners.

## 3. Cutover sequence

1. Freeze or otherwise define the accepted legacy write boundary and notify operators.
2. Capture the final source snapshot and watermark; do not rely on a clock-only cutoff.
3. Verify the snapshot is the approved source and that the run manifest digest has not changed.
4. Stage and map the final delta using the same mapping version as the approved rehearsal, unless a new approval is recorded.
5. Reconcile all critical domains and block on unresolved critical rejects, duplicate keys, financial imbalance, missing actor attribution, or unexplained late changes.
6. Obtain the single-use `legacy.cutover.authorize` approval artifact bound to the final evidence; OWNER approval and execution identity must be distinct in the first release.
7. Promote in dependency order, enable the application read/write boundary only after target health checks and artifact revalidation, and retain the legacy system as read-only evidence.
8. Monitor reconciliation and operational smoke checks for the agreed hypercare period.
9. Close the run only after product owner sign-off; preserve the source snapshot and evidence according to retention policy.

## 4. Late-arriving and changed records

The cutover contract must define whether a record created or changed after the final watermark is included in a delta run, held in a legacy read-only queue, or corrected manually under an audited procedure. A record whose source key is already promoted is reconciled by version/timestamp policy; it is never duplicated merely because it arrived in a later extract. Clock-only ordering is insufficient where source timestamps are missing or ambiguous.

## 5. Rollback and forward recovery

The implemented local unified coordinator persists progress between the source staging, product, opening-stock, and business-history stages. A retry uses the same execution/run IDs and does not repeat a completed stage. A new backup must pass source identity and chronology checks; receiving services enforce their own source-lineage idempotency and modern-movement protections. PostgreSQL advisory locking rejects a second concurrent unified refresh. This recovery mechanism is for pre-cutover imports only. `LegacyImport:Mode=PostCutover` blocks upload, staging, promotion, and all unified refresh mutations after cutover; operators must use normal PharmaCore workflows for current data.

Rollback is a controlled exposure decision, not a destructive database reset. Before production activation, the run may enter `RolledBackPreActivation` by restoring the isolated target and preserving the rehearsal evidence. After operational writes begin, the run enters `ForwardRecoveryRequired`; the preferred response is:

- stop new writes or enter a controlled maintenance state;
- preserve target and import evidence;
- identify whether the defect is mapping, target promotion, source data, or operational configuration;
- restore the last known-good application boundary or execute an approved forward-fix run;
- reconcile the affected domains and record the decision.

No procedure may delete target history, reuse a run ID, mutate an immutable reject, or silently re-run a partially promoted batch. If transaction reversal is required, it must be owned by the receiving domain and recorded as a historical correction, not an import shortcut.

## 6. Go/no-go gates

**No-go:** missing source provenance, unapproved mapping, unresolved critical rejects, duplicate source identities, failed financial conservation, missing identity attribution, untested recovery, expired approval, or inability to reproduce aggregate evidence.

**Go requires:** all critical checks green, documented accepted exceptions, owner and architecture approval, security review, tested recovery path, communicated freeze window, and a named incident/recovery owner.

