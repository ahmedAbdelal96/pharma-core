# PharmaCore Module Catalog

| Field | Value |
|---|---|
| Purpose | Entry point for module discovery, detailed studies, and implementation readiness |
| Status | REVIEWED |
| Owning domain | Product and Architecture |
| Last reviewed | 2026-11-18 |

## Candidate module entries

| Module | Entry point | Evidence status | Implementation status |
|---|---|---|---|
| Platform | Existing architecture contract and PostgreSQL foundation | APPROVED technical foundation | Implemented foundation |
| System Settings | [`system-settings/01_LEGACY_DISCOVERY.md`](system-settings/01_LEGACY_DISCOVERY.md) | REVIEWED discovery package; owner/product gates remain explicit | Not implemented in this assignment |
| Identity and Access | [`identity-access/README.md`](identity-access/README.md) | REVIEWED candidate brief | Not implemented |
| Employees | [`employees/README.md`](employees/README.md) | REVIEWED candidate brief | Not implemented |
| Products and Catalog | [`products-catalog/README.md`](products-catalog/README.md) | REVIEWED candidate brief | Not implemented |
| Inventory | [`inventory/README.md`](inventory/README.md) | REVIEWED candidate brief | Not implemented |
| Suppliers and Purchases | [`suppliers-purchases/README.md`](suppliers-purchases/README.md) | READY FOR OWNER REVIEW; evidence-limited implementation blocked | Not implemented |
| Sales and POS | [`sales-pos/README.md`](sales-pos/README.md) | READY FOR OWNER REVIEW; evidence-backed implementation blocked | Not implemented |
| Customers | [`customers/README.md`](customers/README.md) | READY FOR OWNER REVIEW; evidence-backed implementation blocked | Not implemented |
| Cash and Financial Operations | [`cash-financial/README.md`](cash-financial/README.md) | READY FOR OWNER REVIEW; evidence-backed implementation blocked | Not implemented |
| Reports and Analytics | [`reports-analytics/README.md`](reports-analytics/README.md) | R0 implementation specification approved; R1–R7 remain | Initial dashboard and read-only API slice implemented |
| Legacy Import | [`legacy-import/README.md`](legacy-import/README.md) | REVIEWED capability brief | No import adapter implemented |

The catalog is not permission to create empty application modules. A module becomes implementation-ready only after its discovery brief, source mapping, ownership, contracts, security, UX, migration reconciliation, and acceptance gates are approved.

## Detailed-study template

Use [`MODULE_DISCOVERY_TEMPLATE.md`](MODULE_DISCOVERY_TEMPLATE.md) when a module has enough evidence for a deeper study. Keep one entry point and link specialized documents from it; do not generate a fixed bundle of empty files.
