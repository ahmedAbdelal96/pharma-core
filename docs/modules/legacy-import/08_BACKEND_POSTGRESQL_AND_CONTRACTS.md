# Legacy Import — Backend, PostgreSQL, and Contract Design

**Status:** Candidate design only — no code, entities, migrations, or APIs are authorized by this document

## 1. Module boundary

LegacyImport owns provenance, run orchestration, source snapshots, staging records, mapping versions, rejects, reconciliation evidence, approvals, and migration audit events. It does not own product, inventory, purchase, sales, customer, employee, or financial business truth. Receiving modules own validation and promotion of their own entities and invariants.

The runtime remains the single ASP.NET Core application. Controllers, if approved later, are thin; orchestration and policy belong to LegacyImport services; PostgreSQL configuration and migrations remain under `Infrastructure/Database`; receiving-domain entities remain in their owning modules.

## 2. Candidate PostgreSQL aggregates

These are design candidates, not an implementation request:

| Candidate | Responsibility | Required invariants |
|---|---|---|
| `legacy_import_runs` | Run identity, state, mode, environment, operator, mapping version, manifest digest | Immutable run evidence; monotonic state transitions; no production activation without approval artifact |
| `legacy_import_source_snapshots` | Source lineage, database identity, snapshot ID, captured-at, watermark, table inventory digest | Logical lineage is stable across backups; snapshot is immutable read-only provenance |
| `legacy_import_batches` | Domain/table attempt progress | Idempotent attempt identity; no hidden partial success |
| `legacy_import_staging_records` | Typed or JSONB staged payload plus source identity | Unique source identity and mapping version; masked operational views; no target FK pretending promotion succeeded |
| `legacy_import_mappings` | Explicit source-to-target mapping decisions and version | Every transformed field has a decision; unknown/blocked fields cannot promote |
| `legacy_import_rejects` | Reason-coded rejected records or aggregate exceptions | Reject is immutable; disposition requires actor, reason, and new mapping/source version |
| `legacy_import_reconciliations` | Check definition, expected/actual aggregate, tolerance, status, evidence reference | Green requires reproducible evidence; financial checks cannot use unexplained tolerance |
| `legacy_import_approvals` | Owner approval artifact and separation-of-duties scope | Single-use artifact binds to run digest, watermark, environment, operation, owner, execution operator, and expiry |
| `legacy_import_audit_events` | Security and operational audit trail | Append-only, actor-attributed, no secrets/raw credentials |

Physical names, indexes, partitioning, JSONB boundaries, retention, and concurrency tokens require an approved implementation design after this discovery package.

## 3. Contract rules

- Every observation carries the source identity layers from `03_SOURCE_KEYS_MAPPING_AND_STAGING.md`; target UUIDs are not source identity.
- Promotion is domain-owned and must call the receiving domain's validation boundary. LegacyImport cannot insert directly into target tables to bypass business rules.
- A mapping version is immutable after a run starts. A changed mapping creates a new version and a new attempt/rehearsal, not a duplicate target entity.
- A target record must retain a deterministic source reference where the domain requires historical reconciliation. Duplicate source identities are a blocking error.
- `Accepted`, `Transformed`, `Rejected`, `Deferred`, and `NotApplicable` are explicit outcomes; null/default/zero is never an implicit outcome.
- Historical transactions are posted as historical facts only after the receiving domain approves their accounting and stock semantics. The import does not replay old sales or purchases as new operational events.
- Credentials and legacy password hashes are not staged for authentication. Identity migration uses controlled account enrollment or reset.

## 4. Candidate service operations

The following names describe future service seams, not approved endpoints: prepare run, verify source snapshot, validate manifest, stage batch, map batch, promote domain batch, reconcile batch, review rejects, approve rehearsal, approve cutover, execute cutover, recover failed run, and close run. Each operation must be idempotent, authorization-checked, audited, and safe to retry.

## 5. Testing boundary

Future implementation requires PostgreSQL integration tests with isolated sanitized fixtures, deterministic replay tests, duplicate/idempotency tests, reject/retry tests, concurrency tests, approval-expiry tests, reconciliation tests, and recovery tests. EF Core InMemory is not an acceptable substitute.

