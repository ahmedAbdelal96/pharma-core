# 12 — Permission Reference Reconciliation

**Document status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
**Evidence date:** 2026-11-18
**Authority:** The proposed catalog in [`03_AUTHORIZATION_AND_PERMISSION_CATALOG.md`](./03_AUTHORIZATION_AND_PERMISSION_CATALOG.md), subject to owner approval.

## Purpose

This document prevents design documents from silently creating capabilities outside the central catalog. The catalog currently contains exactly **132** permission codes, including the versioned Products packaging permissions, its four-segment history permission, and the Inventory store/opening foundation permissions. The role specification references 54 unique catalog codes across 90 table assignment rows. A reference that looks like a permission but is not one of those 132 codes is either mapped to an existing capability, classified as a non-permission identifier, or blocked pending an explicit product decision.

## Resolution table

| Source/reference | Resolution | Status |
|---|---|---|
| `identity.accounts.suspend` / `identity.accounts.deactivate` | Use `identity.users.disable` with the approved lifecycle transition as a parameter; do not create duplicate capabilities. | MAPPED |
| `settings.system.edit` | Use `settings.admin.manage` for system-wide administration. | MAPPED |
| `settings.*.read` | Use the catalog's `.view` capability for the corresponding resource. | MAPPED |
| `settings.*.write` | Use the catalog's `.edit` capability for the corresponding resource. | MAPPED |
| `cash.view` | Use `cash.summary.view`. | MAPPED |
| `cash.close` | Use `cash.shift.close`. | MAPPED |
| `reports.financial.export` | Use `reports.export.sensitive`. | MAPPED |
| `employees.records.view` | Use `employees.list.view` for list results and `employees.detail.view` for a profile. | MAPPED |
| `identity.users.manage` | Split by operation: `identity.users.view`, `identity.users.create`, `identity.users.disable`, or `identity.passwords.reset`. | MAPPED |
| `identity.roles.manage` | Split by operation: `identity.roles.view` and `identity.roles.assign`. | MAPPED |
| `inventory.products.edit` | Use `products.edit`, owned by Products Catalog. | MAPPED |
| `purchases.suppliers.view` | Use `purchases.view` until a separately approved supplier-specific capability is justified. | MAPPED |
| `sales.invoices.edit` | No equivalent is currently approved. Use `sales.create`/`sales.confirm` for new flows; posted-invoice editing remains an owner decision and must not be invented. | BLOCKED |
| `module.resource.action` | Documentation placeholder for the naming pattern, not a runtime permission. | EXCLUDED |
| `pharmacore.bootstrap.seed_admin` | Operational/bootstrap event identifier, not a catalog permission. | EXCLUDED |
| `legacy.*`, `ops.*` report metric IDs | Metric identifiers, not authorization capabilities. | EXCLUDED |
| `platform.acceptance.*`, `reports.owner-alerts.view`, `duplicates.review`, `duplicates.merge` | Canonical owner-priority permissions added 2026-12-30; acceptance attestation, owner alerts, and duplicate merge are owner-only by default | CATALOGED |
| `*.ts` and similar filenames | File references, not authorization capabilities. | EXCLUDED |

## Authorization resolution contract

The target model has grants in `role_permissions` and direct user overrides in `user_permission_overrides`. Role-level DENY is not supported. For a requested capability and scope, the resolver applies:

1. Direct DENY — denied.
2. Direct GRANT — granted unless a direct DENY exists.
3. Any role GRANT — granted.
4. No matching entry — denied by default.

Permission changes must be effective on the next authorization request through re-resolution or explicit cache invalidation. An existing session is not evidence of continued authorization: a suspended/deactivated account revokes its sessions and returns unauthorized on subsequent requests.

## Store scope

Store scope is part of the authorization contract from the beginning. A missing scope is not an implicit all-store grant. A global capability is separate and must be explicitly assigned and audited. The two legacy `Stores` rows are source evidence only; they do not silently assign a target user to every store. Owner approval is required for the first operational store-assignment policy.

## Maintenance rule

Any new permission must be added to the central catalog, assigned an owner, sensitivity, scope behavior, migration decision, and tests before it appears in a module document or API contract. Existing documents must reference the canonical code exactly; aliases belong only in this reconciliation table.
