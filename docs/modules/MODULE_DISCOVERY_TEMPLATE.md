# PharmaCore Module Discovery Template

> Copy this template only when a module has a real discovery scope. Keep `DRAFT`, `REVIEWED`, `APPROVED`, and `SUPERSEDED` separate from evidence labels.

| Field | Value |
|---|---|
| Purpose | [What business capability this study clarifies] |
| Status | DRAFT / REVIEWED / APPROVED / SUPERSEDED |
| Owning domain | [One accountable module owner] |
| Evidence/source references | [Relative links to legacy inventory, relationships, data quality, code, and approved requirements] |
| Last reviewed | YYYY-MM-DD |
| Related documents | [Relative links] |
| Open decisions | [Decision IDs from `docs/decisions/DECISION_REGISTER.md`] |

## 1. Business context and scope

- Purpose and users:
- In scope:
- Out of scope:
- Anti-goals:

## 2. Legacy evidence

| Source table/field | Evidence | Classification | Decision |
|---|---|---|---|
| `dbo.Example` | [link/query/profile] | VERIFIED / INFERRED / UNKNOWN | Preserve / transform / reject / defer |

## 3. Entities and ownership

| Concept | Owning module | Source identifier | Lifecycle | Consumers |
|---|---|---|---|---|

## 4. Actors and end-to-end workflows

For each workflow record trigger, actor, owner, entities, state transitions, stock/cash/history effects, failure/recovery, and open questions.

## 5. Business rules and invariants

State which rules are verified, proposed, or open. Never copy a column default into a product rule without behavior evidence.

## 6. Security and permissions

Record actors, authorization boundary, audit actor/action/reason/retention, sensitive data, and production bootstrap dependencies.

## 7. API/frontend implications

Define only approved contracts. Controllers stay thin; backend owns authoritative calculations; frontend uses module services and shared UI; include loading, empty, validation, unauthorized, forbidden, conflict, and failure states plus Arabic RTL/mixed-direction requirements.

## 8. Legacy mapping and reconciliation

Record source keys, duplicates, parent-child coverage, rejected records, deterministic/idempotent rules, totals/balances, and accepted thresholds. Separate schema compatibility, migration design, import implementation, and cutover readiness.

## 9. Risks and edge cases

| Risk | Evidence | Severity | Mitigation | Gate |
|---|---|---|---|---|

## 10. Testing and acceptance

Include unit, API, real PostgreSQL, authorization, migration/reconciliation, and relevant frontend/E2E evidence. State NOT RUN explicitly.

## 11. Open decisions

Link each high-impact question to a decision ID; do not manufacture approval.

## 12. Implementation readiness

State the bounded scope, prerequisites, blockers, and exact evidence needed before implementation. Use `READY FOR OWNER REVIEW`, not `APPROVED`, without explicit owner approval.
