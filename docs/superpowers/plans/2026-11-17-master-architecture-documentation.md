# PharmaCore Master Architecture Documentation Plan

> **For agentic workers:** This is a documentation/governance study. Do not implement application features, APIs, migrations, or frontend pages while executing it.

**Goal:** Establish a linked, evidence-backed product architecture and documentation system for PharmaCore, covering all 113 legacy tables and the major pharmacy business domains without inventing legacy behavior.

**Architecture:** Keep the existing architecture contract and database evidence authoritative. Add a documentation portal, product/domain maps, cross-module workflow and invariant records, a complete legacy table coverage matrix with a reproducible checker, concise module discovery briefs, and a decision register. Use narrow in-process contracts and PostgreSQL as the future runtime source of truth; preserve legacy identifiers/history through explicit migration decisions.

**Tech Stack:** Markdown, Mermaid where useful, PowerShell completeness checks, existing ASP.NET Core 10 modular-monolith and React/TypeScript architecture references.

**Spec:** User-provided master product architecture and documentation governance assignment in the current conversation.

## Global Constraints

- Current branch is `dev`; use the existing SSH remote and do not create branches, PRs, or Actions.
- Do not implement APIs, tables, migrations, entities, pages, authentication workflows, import executables, or device companions.
- Use the isolated legacy restore evidence only; never connect to the live SQL Server database or publish raw records.
- Classify claims as `VERIFIED`, `INFERRED`, `UNKNOWN`, or `PROPOSED`; keep evidence confidence separate from approval status.
- Preserve existing architecture contracts and System Settings documentation; do not create competing specifications.
- Stage only files belonging to this documentation assignment and verify the remote SHA before reporting delivery.

## Review Focus

- Every legacy table appears exactly once in the coverage matrix — checked by `scripts/check-legacy-table-coverage.ps1`.
- Product, batch, unit, and barcode semantics are not invented from column names — checked in domain map, invariants, and decision register.
- Stock, financial, and historical documents have one owner and a reconciliation path — checked in cross-module workflows and migration strategy links.
- Backend module interactions use in-process public contracts, not internal HTTP or duplicated totals — checked in ownership/boundary docs.
- Documentation has no orphaned portal entries or contradictory readiness/approval claims — checked by link/status scans and manual diff review.

---

### Task 1: Establish documentation portal and governance

**Files:**
- Create: `docs/README.md`, `docs/product/README.md`, `docs/modules/README.md`, `docs/decisions/README.md`
- Create: `docs/modules/MODULE_DISCOVERY_TEMPLATE.md`
- Create: `docs/decisions/DECISION_REGISTER.md`

- [ ] Define directory ownership, authority rules, status metadata, link policy, and supersession rules.
- [ ] Link all existing authoritative architecture/database/System Settings/development documents without duplicating their contents.
- [ ] Add the reusable module discovery template with evidence, ownership, migration, UX, security, tests, and readiness sections.

### Task 2: Build complete legacy table coverage

**Files:**
- Create: `docs/database/LEGACY_TABLE_COVERAGE_MATRIX.md`
- Create: `scripts/check-legacy-table-coverage.ps1`

- [ ] Parse the 113 table names from `docs/database/legacy-schema-inventory.md`.
- [ ] Classify every table once with row count, concept, candidate owner, relationships, identifiers, disposition, confidence, complexity, criticality, questions, and evidence links.
- [ ] Make the checker fail on missing, duplicate, or unexpected table names and pass only at exactly 113.

### Task 3: Publish product and domain architecture

**Files:**
- Create: `docs/product/PRODUCT_CAPABILITIES_AND_SCOPE.md`
- Create: `docs/product/PHARMACY_USER_WORKFLOWS.md`
- Create: `docs/product/DISCOVERY_AND_DELIVERY_ROADMAP.md`
- Create: `docs/architecture/DOMAIN_MAP_AND_MODULE_BOUNDARIES.md`
- Create: `docs/architecture/CROSS_MODULE_WORKFLOWS.md`
- Create: `docs/architecture/BUSINESS_INVARIANTS_AND_DATA_OWNERSHIP.md`
- Create concise briefs under `docs/modules/<domain>/` for evidenced domains.

- [ ] Separate discovery, implementation, and data-migration sequences.
- [ ] Document actors, workflows, ownership, dependencies, failure/recovery, migration implications, and confidence.
- [ ] Use Mermaid only for the dependency/flow relationships where it improves reviewability.

### Task 4: Integrate legacy migration and decisions

**Files:**
- Modify only when required: existing database strategy/mapping/quality documents.
- Modify: `docs/decisions/DECISION_REGISTER.md`

- [ ] Link source identifiers, historical preservation, deterministic import, reject handling, and reconciliation gates to existing strategy documents.
- [ ] Record only genuinely unresolved product/architecture decisions; do not manufacture approvals.

### Task 5: Verify, review, commit, and push

- [ ] Run the coverage checker, architecture checks, documentation link/status scans, and `git diff --check`.
- [ ] Review the final diff and confirm no backups, credentials, or source records are included.
- [ ] Commit on `dev`, push via SSH to `origin/dev`, and verify local/remote SHA equality and a clean worktree.
