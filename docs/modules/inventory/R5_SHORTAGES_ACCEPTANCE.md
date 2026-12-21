# R5 Shortages & Replenishment — Acceptance Record

**State:** Complete — R5 ready for R6 production readiness.

## Delivered behavior

- Inventory owns per-product/store minimum and optional target quantities, pending manual/POS shortages, reasoned manual resolution, and immutable purchase-draft links. Quantities are exact rational values and approved packaging is the only conversion source.
- Unknown stock remains explicitly unknown. Only established, active-store, non-expired, sellable balances contribute to automatic shortage suggestions. No automatic suggestions exist without a configured minimum.
- POS records a requested shortage through a dedicated route and source attribution without posting a sale, stock movement, or financial movement.
- Purchase preparation uses the existing draft and receiving flows. Draft links retain source identity and exact converted quantity; draft creation itself posts no stock or money. Remaining requirements change only as verified sellable stock is received.
- Expiry review uses business-date server filters for expired, 30/60/90-day, and unresolved expiry evidence. Slow-moving stock reads operational posted sale activity only and separates no verified sales history from prior sales with no recent activity; store filtering is applied to the Sales-owned read contract.
- Legacy `Shortcoming` rows stay as searchable historical evidence. They are not activated as current buying requirements and do not modify PharmaCore-owned minimums, shortages, draft links, inventory or finance.
- The R4 operating result shows known partial COGS as partial/incomplete, never as confirmed total cost.

## Source snapshot reconciliation

The isolated LocalDB harness reads `stock_backup_2026_11_14_160000.bak` without modifying it. Backup-set position 1 contains 6,431 `Shortcoming` rows; position 2 contains 6,433. The later set matches the 2026-11-18 aggregate profile. Both sets are compared independently and repeated refreshes are idempotent.

## Database safety

- `pharmacore_dev` was backed up to a restricted local archive before migration. Archive: 128,341,347 bytes, SHA-256 `A767128B11D80E57A9167DD77744AFDA0639465839338F70CC1E0A11C3533455`.
- The archive restored successfully into the new isolated database `pharmacore_restore_r5`; the additive migration was rehearsed there, then applied to `pharmacore_dev`.
- Read-only development reconciliation: 33,551 catalog products; 9,691 stock identities and balances; 9,692 legacy stock snapshots; 25,839 legacy sales headers and 41,135 lines; 814 legacy purchase headers and 13,616 lines; 26,904 legacy financial evidence records. New minimum, shortage and draft-link tables each contain zero rows. No operational stock movements, sales, purchases, or account movements were added.
- Original SQL Server backup remains unchanged (125,996,544 bytes; SHA-256 `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358`).

## Verification results

- `dotnet build backend/PharmaCore.slnx --no-restore` — passed, 0 warnings and 0 errors.
- Focused PostgreSQL integration tests on guarded `pharmacore_test_r5` passed: exact rational minimum/shortage quantities and duplicate prevention, POS source attribution and permission denial, expiry date filters, purchase draft conversion/idempotency with no draft stock or account effects, partial then complete receiving, slow-moving no-history classification, and two-snapshot preservation of minimum settings/manual shortage/purchase links.
- The full real-backup refresh acceptance passed in 7m14s. It stages 6,431 source rows in backup-set position 1 and 6,433 in position 2, verifies replay identity and restart persistence, and retains the original backup fingerprint.
- `npm run typecheck`, `npm run lint`, and `npm test -- --run` passed (20 files, 111 tests). `npm run build` passed; initial JavaScript chunk is 469.70 kB (145.59 kB gzip), with no Vite size warning.
- Authenticated Chromium against the production-built frontend and real API/PostgreSQL on `pharmacore_test_r5` passed 1 end-to-end workflow: shortage search, purchase-draft prefill, POS shortage quantity/source, expiry page, and slow-moving report filters.
- Migration was rehearsed against restored real data and applied forward to `pharmacore_dev`. Final database check was read-only; no reset, reseed, synthetic development records, historical transaction postings or financial effects were performed.
