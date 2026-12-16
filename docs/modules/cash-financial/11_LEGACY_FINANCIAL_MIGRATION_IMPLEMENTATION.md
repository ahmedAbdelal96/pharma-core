# CashFinancial legacy evidence implementation

## Scope and evidence boundary

The 2026-11-14 approved backup contains 113 user tables. `Account_Tree` contains 114 rows; that count is not a second table-count profile. The exact discovery profile in [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md) remains the source of truth for counts and source identity.

CashFinancial imports the following seven tables into immutable, versioned `legacy_financial_evidence`: `Gedo_Financial` (25,866), `Gedo_customers` (78), `Gedo_Vendors` (833), `Account_Tree` (114), `Cash_depots` (5), `Co_bank` (2), and `Tuning_accounts_reason` (6). The expected total is **26,904 rows**. Each source row is keyed by source lineage, table, stable source ID, and fingerprint. A repeat of the same snapshot is idempotent; a changed row creates a new current version and retains the prior version and any review note.

The evidence API provides server pagination, search, date and party filters, a safe field allowlist, source relationship detail, and an auditable “defer with reason” review action. Historical values are never converted into `AccountMovement`, `CustomerReceivable`, supplier balances, refunds, or opening balances.

## Mapping decisions

| Source | Classification | Target decision |
|---|---|---|
| `Gedo_Financial` | `gf_id` uniqueness and source references VERIFIED; transaction type, direction, tender, and posting date UNKNOWN | Preserve exact raw row and source timestamps; link candidate sales/purchase/return documents and sales-line `back_gf_id`; do not post |
| `Gedo_customers` / `Gedo_Vendors` | party identity joins VERIFIED; amount semantics and snapshot-versus-movement meaning UNKNOWN | Link stable imported party IDs and candidate `Gedo_Financial` IDs; no opening balance |
| `Account_Tree` | stable ID and parent candidates VERIFIED; account classification and normal balance UNKNOWN | Preserve names, codes, parent and source fields for review; do not map to a live drawer/account |
| `Cash_depots` / `Co_bank` | source definitions VERIFIED; role of depot class/current money UNKNOWN; all five bank IDs unmatched | Preserve each definition and candidate link; no imported balance and no invented bank relationship |
| `Tuning_accounts_reason` | labels and source IDs VERIFIED; accounting direction UNKNOWN | Preserve reason labels only |

Document references use source IDs. A finance ID reused by more than one source family is retained once as evidence with all relationship occurrences; joins are not posting instructions. Amount comparison output counts exact and within-one-cent matches by document family; an arithmetic match alone does not establish meaning. `insert_date` is shown as source insertion time, not represented as a proven accounting date.

## Operational boundary

Existing CashFinancial services remain responsible for modern sales tenders, refunds, customer collections, and live customer receivables. Imported transactions are read-only historical evidence. Supplier payables, supplier payment posting, historical account mappings, and approved opening-balance establishment remain unavailable until their domain contracts and source accounting direction are verified. The current source profile cannot support any numeric opening balance. Source depot IDs are not proof of which modern drawer should be primary; use the primary store selected through the store mapping and require an authorized operator to create the zero-balance modern drawer.

Automated tests must use an isolated `pharmacore_test_*` PostgreSQL database. The source reader must continue to restore into isolated LocalDB read-only mode and must not write to the source backup.

## Executed development migration (2026-12-16)

The selected snapshot was refreshed through LocalDB and imported into the verified local `pharmacore_dev` database under mapping version `legacy-financial-v2`. The staged baseline contains 77,646 rows across the existing product, inventory, customer, supplier, company, supplier-association, and financial observations. The seven financial tables reconcile to 26,904 archived current rows with all seven source table counts listed above. Repeating the import created **0** new financial versions and reused all **26,904** unchanged rows.

The importer recorded **29,114** relationship occurrences: **28,389 matched**, **612 unmatched**, and **113 candidate-only** account-parent references. There were **1,178** financial source IDs reused across distinct relationship families. Current comparisons report: sale header total 19,729/24,616 within one cent; header-after-discount 20,596/24,616; sale net 23,472/24,616; sale cash 23,472/24,616; sales return net 1,183/1,183; the available purchase total comparison 1/1; purchase-return totals 0/3. These arithmetic comparisons are evidence only and do not authorize accounting direction or posting.

In `pharmacore_dev`, **11** real legacy customers with registered-customer sales evidence and non-deleted source status are active with credit eligibility disabled; **6** suppliers whose source lifecycle flags are explicitly active are active; **6,092** product-supplier associations are enabled. The verified primary store (legacy store ID 1) has one active default cash drawer at zero balance. There are no account movements or customer receivables created by this migration. All **26,904** financial evidence rows remain pending review because transaction directions and party-balance semantics are not established. No historical payables, refunds, deposits, or opening balances were posted. Manual deferrals are stored with actor, timestamp, audit evidence, and reason; they do not approve posting.

The source snapshot's current `Cash_depots` value is preserved as evidence only. It is not used as a target balance. The operational drawer was created by the local development maintenance command using the verified primary store mapping; its balance remains zero until a separately authorized modern operation. The legacy archive view is searchable and paged, and the detail view exposes safe source fields and relationships. Operators with `cash.reconcile` can defer a record with a reason; ambiguous accounting meanings remain isolated for review.

The repeat run completed in about 31 seconds on the local workstation with no duplicate archive rows. Historical imports did not create account movements, customer receivables, supplier payables, or new operational stock movements. Existing stock and historical sales/purchases remained untouched by the financial import. Modern customer collections and sale refunds are covered by existing isolated PostgreSQL acceptance tests. The current CashFinancial module has no supplier-payables/payment posting workflow; supplier account evidence therefore remains read-only and is not presented as operational payable balance.
