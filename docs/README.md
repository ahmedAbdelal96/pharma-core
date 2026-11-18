# PharmaCore Documentation Portal

| Field | Value |
|---|---|
| Purpose | Navigation and governance entry point for the PharmaCore engineering knowledge base |
| Status | REVIEWED — product-wide architecture remains subject to owner approval |
| Owning domain | Documentation Governance |
| Last reviewed | 2026-11-18 |
| Source of truth | Linked documents below; this portal does not duplicate their content |

PharmaCore is a replacement and modernization of an existing pharmacy system. Legacy SQL Server evidence is a product requirement, while PostgreSQL is the future runtime source of truth. This portal separates verified evidence, proposed product design, approved architecture, and execution evidence.

## Documentation map

| Area | Responsibility | Entry point |
|---|---|---|
| Product | Capabilities, scope, pharmacy workflows, owner decisions, and delivery sequence | [`product/README.md`](product/README.md), [`product/OWNER_DECISION_PACK.md`](product/OWNER_DECISION_PACK.md), [`product/MVP_AND_IMPLEMENTATION_PLAN.md`](product/MVP_AND_IMPLEMENTATION_PLAN.md) |
| Architecture | Engineering contract, module boundaries, ownership, invariants, cross-module workflows, and final readiness baseline | [`architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`](architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md), [`architecture/FINAL_ARCHITECTURE_REVIEW.md`](architecture/FINAL_ARCHITECTURE_REVIEW.md), [`architecture/CROSS_MODULE_CONTRACT_MATRIX.md`](architecture/CROSS_MODULE_CONTRACT_MATRIX.md) |
| Database | Legacy schema/relationship/data-quality evidence, PostgreSQL foundation, mapping, migration, reconciliation, and cutover readiness | [`database/legacy-schema-inventory.md`](database/legacy-schema-inventory.md), [`database/MIGRATION_CUTOVER_READINESS_MATRIX.md`](database/MIGRATION_CUTOVER_READINESS_MATRIX.md) |
| Modules | Module catalog, discovery briefs, and detailed studies when evidence supports them | [`modules/README.md`](modules/README.md) |
| Decisions | Product and architecture decisions with approval state and traceability | [`decisions/README.md`](decisions/README.md) |
| Development | Environment setup and verification evidence | [`development/SETUP.md`](development/SETUP.md) |
| Superpowers | Historical plans/specifications and task execution records; not an authority override | [`superpowers/plans/2026-11-17-master-architecture-documentation.md`](superpowers/plans/2026-11-17-master-architecture-documentation.md) |

## Authority and status

- `APPROVED` means the named approval authority explicitly accepted the decision.
- `REVIEWED` means engineering has checked the document; it is not product approval.
- `DRAFT` means incomplete or exploratory.
- `SUPERSEDED` means retained for history but replaced by a linked current document.
- Evidence confidence is independent: use `VERIFIED`, `INFERRED`, `UNKNOWN`, and `PROPOSED` for claims.

The architecture contract and canonical module blueprint govern repository structure. Raw legacy table/column structure belongs to [`database/legacy-schema-inventory.md`](database/legacy-schema-inventory.md); observed candidate joins belong to [`database/legacy-relationships.md`](database/legacy-relationships.md); safe aggregates belong to [`database/legacy-data-quality.md`](database/legacy-data-quality.md); complete table classification belongs to [`database/LEGACY_TABLE_COVERAGE_MATRIX.md`](database/LEGACY_TABLE_COVERAGE_MATRIX.md); migration procedures belong to [`database/migration-and-reconciliation-strategy.md`](database/migration-and-reconciliation-strategy.md); implementation execution evidence belongs to [`database/migration-and-test-execution-record.md`](database/migration-and-test-execution-record.md).

## Documentation rules

1. Read the relevant authoritative document before changing a module or domain.
2. Add new material under the owning directory and link it from that directory's README and this portal when it is a primary document.
3. Use the metadata convention in [`modules/MODULE_DISCOVERY_TEMPLATE.md`](modules/MODULE_DISCOVERY_TEMPLATE.md) for maintained specifications.
4. Link to evidence instead of copying table inventories, mappings, or decisions into summaries.
5. Record uncertainty precisely; never upgrade an inference to a verified legacy fact.
6. Supersede by linking and recording the reason; do not silently delete historical engineering decisions.
7. Before commit, run the relevant completeness, link, architecture, and diff checks and report commands not run.
