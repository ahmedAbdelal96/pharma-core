# PharmaCore Final Architecture Review and Implementation Baseline

**Status:** `ARCHITECTURE BASELINE — READY FOR OWNER REVIEW`
**Review date:** 2026-11-18
**Review scope:** product, architecture, backend/PostgreSQL, frontend/UX, security, legacy compatibility, QA, and release readiness
**Authority:** This review consolidates the existing approved architecture and module studies. It does not replace the platform architecture contract or manufacture product approval.

## Executive verdict

PharmaCore has a coherent long-term modular-monolith direction and enough verified legacy evidence to start a bounded first implementation slice. It is not yet ready for pharmacy operations, production identity, or legacy cutover. The repository currently implements the technical Platform foundation and PostgreSQL schema foundation only; the Identity, Employees, System Settings, and business-module documents are designs/scaffolds, not completed product functionality.

The review resolves three architecture defects:

1. Final cutover authorization is now a short-lived, run-bound approval artifact issued by the verified initial OWNER and consumed by a distinct execution operator. It does not grant a permanent permission, use an anonymous endpoint, or allow a role-editing bypass.
2. Legacy source identity is separated into stable source lineage/record identity, snapshot observations, mapping versions, target identity, import attempts, and business-effect idempotency. A new backup or mapping version cannot create a duplicate target by itself.
3. Rehearsal loading, domain verification, production approval, activation, completion, pre-activation rollback, and post-write forward recovery are separate lifecycle concepts. `Promoted` is removed as an ambiguous shortcut.

The remaining owner decisions are real pharmacy, finance, security, and cutover decisions. The recommended first slice is `Identity secure bootstrap + minimum Employees account-linking workflow`; it is `IMPLEMENTATION SLICE READY` only after the prerequisites in the MVP plan are explicitly accepted. The whole product is not implementation-ready.

## Evidence and implementation reality

| Area | Verified repository reality | Readiness |
|---|---|---|
| Backend | One ASP.NET Core 10 project, DbContext, migrations, Platform controller/service, and module DI stubs | Foundation only |
| Authentication | `UseAuthentication()`/`UseAuthorization()` are wired, but no scheme, handler, login service, session service, user-management API, or permission enforcement exists | Not implemented |
| Identity schema | User/role/permission/employee foundation tables exist; target credential/session/override/audit design is documented but not implemented | Not ready for protected operations |
| Frontend | React/Vite shell, shared components, Platform routes, and no pharmacy business module routes | Foundation only |
| Legacy evidence | 113-table inventory, isolated aggregate profilers, identity/employee/product/stock/purchase/sales/customer/finance/report studies | Evidence ready; semantics remain open |
| Migration | LegacyImport discovery package and candidate contracts exist; no staging schema, importer, rehearsal, or cutover execution exists | Implementation blocked |
| Permission catalog | 80 actual canonical rows: 58 three-segment and 22 compact; validator derives and checks them | Catalog reviewed, runtime enforcement absent |

No document status such as `COMPLETE` is treated as proof that code exists. The implementation gate is the actual code, migration, integration-test, and user-acceptance evidence.

## Confirmed contradictions and resolutions

### 1. Cutover authorization bootstrap

**Problem:** `legacy.cutover.authorize` is excluded from built-in OWNER grants, while normal delegation forbids granting a capability the actor does not already hold. A permanent direct grant would be too broad; an anonymous bootstrap would be unsafe.

**Resolved proposed contract:**

- The first trust anchor is the one-time out-of-band bootstrap-created OWNER account. Bootstrap runs before the HTTP listener, only against an uninitialized PharmaCore PostgreSQL installation, under the existing advisory-lock/serializable guards. It cannot reset or recreate a populated identity store.
- An authenticated OWNER who holds the approved `legacy.mappings.approve` capability creates a `CutoverApprovalArtifact` for one exact run. This is a narrowly scoped approval operation, not a grant of `legacy.cutover.authorize` and not role editing.
- The artifact binds to `run_id`, source lineage, source snapshot, final watermark, mapping version, manifest digest, target environment, allowed operation, owner account, execution deadline, and required evidence digest. It is single-use, append-only, revocable before use, and automatically invalid after expiry or any bound-value change.
- A distinct authenticated operator with `legacy.import.initiate` executes the cutover only when the artifact is valid and the run is `ApprovedForProduction`. The artifact temporarily satisfies the exact `legacy.cutover.authorize` operation for that run; it never appears as a durable user permission.
- The owner and execution operator must be different accounts for the first release. A rejected or expired artifact cannot be edited or replayed; a new artifact must reference the new manifest/evidence digest.
- The service rechecks authorization, artifact validity, run state, source watermark, target environment, and manifest digest inside the same transaction/activation lock. Role changes or account suspension revoke future use; a used artifact remains immutable audit evidence.
- Audit records contain actor, approver, run, snapshot, watermark, manifest digest, target, expiry, revocation/use event, reason, and correlation ID. No token, password, or raw legacy record is logged.

This resolves the circularity without an unrestricted administrator bypass. It remains a proposed security/product contract until the owner approves the separation-of-duties and approval expiry policy. See [`OWNER_DECISION_PACK.md`](../product/OWNER_DECISION_PACK.md) and [`MIGRATION_CUTOVER_READINESS_MATRIX.md`](../database/MIGRATION_CUTOVER_READINESS_MATRIX.md).

### 2. Stable legacy identity across backups

The source model is now explicitly layered:

| Identity layer | Stable key / purpose | Duplicate rule |
|---|---|---|
| Source lineage | `source_lineage_id` assigned to one verified legacy database family | Different/unproven lineage is a collision requiring review |
| Logical source record | `(source_lineage_id, source_table, canonical_source_key)` | Unique; source snapshot is not part of logical identity |
| Snapshot observation | `(source_record_id, source_snapshot_id)` plus row fingerprint/version | Same fingerprint is a repeated observation; changed content creates a new observation |
| Mapping version | `(source_record_id, mapping_version)` | New mapping revises evidence, never creates a second entity automatically |
| Target identity | `(target_domain, source_record_id)` mapping to one target ID | One current mapping; collisions are blocked and reviewed |
| Import attempt | `(run_id, batch_id, source_record_id, mapping_version)` | Retry creates a new attempt, not another target or effect |
| Business effect | `(owner_domain, source_record_id, effect_type, effect_version)` | Database uniqueness/idempotency prevents repeated stock, cash, or posting effects |

Successive snapshots with unchanged keys and content produce observation evidence only. Changed rows retain both observations and require the owning domain to decide whether they are a source correction, a new historical version, or a key-reuse collision. Historical posted documents are immutable; master-data corrections require an approved mapping decision and audit. A new mapping version is never a license to duplicate a target entity.

### 3. Rehearsal, promotion, and cutover lifecycle

The authoritative run lifecycle is:

`Draft → Validated → Staged → Mapped → RehearsalLoaded → DomainVerified → Reconciled → ApprovedForProduction → ProductionActivated → CutoverCompleted`

Failure and recovery states are explicit: `FailedRecoverable`, `RolledBackPreActivation`, and `ForwardRecoveryRequired`. `RehearsalLoaded` and `DomainVerified` always refer to an isolated rehearsal target. `ApprovedForProduction` approves a specific evidence package; it does not switch traffic. `ProductionActivated` means the application read/write boundary has moved after health checks. `CutoverCompleted` follows hypercare and final sign-off. Before operational writes, the safe recovery is restore/rollback to the previous boundary; after operational writes, recovery is an audited domain-owned forward fix, not destructive reset.

Every domain batch has its own evidence state and must not be considered complete because another domain succeeded. Partial failure pauses activation, preserves the attempt, and permits only an idempotent retry or approved remediation.

## Cross-module findings

- The single PostgreSQL DbContext and modular monolith are appropriate for the current scale; microservices, queues, separate reporting databases, and generic repositories are not justified.
- Inventory must own stock movements and balance projections. Products owns product identity and approved units; Purchases and Sales request effects through public contracts and never write stock tables directly.
- CashFinancial owns payments, refunds, balances, and reconciled financial effects. Raw `Gedo_Financial`, totals, or `gf_id` joins are not postings.
- Reports is a read/query boundary and must surface `BLOCKED`/`UNKNOWN` metrics instead of guessed zeros.
- Employees owns employment data and lifecycle; Identity owns accounts, credentials, sessions, roles, permissions, and security audit. Jobs do not grant roles.
- Customers owns customer identity and eligibility; CashFinancial owns balances/credit effects. Walk-in sentinel `customer_id=0` is not a person.
- LegacyImport owns evidence and promotion orchestration, not target business truth. Receiving modules validate and promote their facts.
- Frontend foundation is reusable enough for future slices, but no business module has a real backend contract or route. The first slice must create a complete backend-to-PostgreSQL-to-frontend flow, not a scaffold-only module.

## Architecture risks that remain

1. Owner has not approved account policy, store scope, cutover artifact separation, unit/expiry semantics, or financial codebook.
2. The existing foundation has `UserAccount.IsActive`, while the approved design requires status plus lockout; a forward migration and compatibility test are still required.
3. Permission catalog validation is strong at documentation level, but runtime permission constants/resolution and protected business endpoints do not exist.
4. Exact legacy aggregates exist, but no sanitized end-to-end staging, promotion, reconciliation, or recovery rehearsal has run.
5. Product identity collisions, unit conversions, batch/expiry semantics, payment/tender, posted document totals, and customer/supplier balance rules remain unresolved.
6. No dedicated project product-design skill is installed; the review used the frontend UX and Arabic pharmacy references and records owner-facing UX decisions explicitly rather than inventing a separate design system.

## Baseline acceptance gates

Before a business module is declared ready, it must have: an approved workflow and owner, source mapping, one write owner, public contracts, authorization, PostgreSQL migration, unit tests, real PostgreSQL integration tests, frontend states/accessibility, audit/idempotency/concurrency behavior, and a user-acceptance journey. Before cutover, it additionally needs a sanitized rehearsal, reconciliation sign-off, valid artifact, freeze/watermark decision, and recovery proof.

Related authoritative documents:

- [`CROSS_MODULE_CONTRACT_MATRIX.md`](./CROSS_MODULE_CONTRACT_MATRIX.md)
- [`../product/OWNER_DECISION_PACK.md`](../product/OWNER_DECISION_PACK.md)
- [`../product/MVP_AND_IMPLEMENTATION_PLAN.md`](../product/MVP_AND_IMPLEMENTATION_PLAN.md)
- [`../database/MIGRATION_CUTOVER_READINESS_MATRIX.md`](../database/MIGRATION_CUTOVER_READINESS_MATRIX.md)
