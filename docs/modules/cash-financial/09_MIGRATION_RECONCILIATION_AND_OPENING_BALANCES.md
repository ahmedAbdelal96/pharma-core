# CashFinancial — Migration, Reconciliation, and Opening-Balance Policy

## Migration populations

The import plan must account for exact current-restore populations: 25,866 `Gedo_Financial` rows; 78 `Gedo_customers`; 833 `Gedo_Vendors`; 114 `Account_Tree`; 5 `Cash_depots`; 2 `Co_bank`; 24,656 Sales headers; 1,183 Sales-return headers; 811 Purchase headers; 3 Purchase-return headers; 39,747/1,388 detail rows; and the zero-row auxiliary structures listed in [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md).

## Staging and identity

Every source row receives a deterministic `(source_system, source_table, source_id)` mapping. Composite source identities are preserved where needed. The staged record retains raw type codes, raw amount/date values, source actor/device snapshots, import-run ID, classification (`VERIFIED`, `INFERRED`, `UNKNOWN`), mapping decision, rejection/defer reason, and reconciliation status. Raw source history is never rewritten to fit a target ledger.

The source database declares zero foreign keys. Candidate joins are stored as evidence with relationship confidence, not as unconditional target foreign keys. A financial ID may be referenced by multiple source families: 25,855 distinct matched financial IDs were observed and 254 occurred in more than one family.

## Classification gates

Do not promote a `Gedo_Financial` row to a posted effect until all are present:

1. source identity and exact source version;
2. raw type-code preservation and approved codebook classification;
3. source endpoint/type classification;
4. approved direction and financial category;
5. document/reference match with ambiguity result;
6. amount precision, date basis, and currency policy;
7. duplicate/reversal assessment;
8. owner-approved posting/reconciliation rule.

Rows that fail remain visible as staged/unclassified or rejected/deferred with a reason. A successful row import is not accounting reconciliation.

## Opening balances

Do not calculate an opening balance by summing ambiguous `Gedo_Financial` movements. Do not import both an unclassified movement history and a snapshot balance as live effects, because that can double-count money. Choose one owner-approved baseline per counterparty/account/location:

- **Verified opening snapshot:** import as a labeled opening balance with source/date/provenance and no fabricated movements.
- **Reconstructed history:** import only classified, non-duplicated effects with a tested roll-forward and an explicit cutover date.
- **Unresolved source:** preserve as historical evidence and keep the operational opening balance pending/manual-reviewed.

The current `Customer.customer_current_money`, `Vendor.vendor_current_money`, `Gedo_customers.total`, and `Gedo_Vendors.total` cannot be selected as authoritative opening balances from field names alone.

## Reconciliation gates

Each gate records counts, aggregate values, tolerance, date basis, and residual:

| Gate | Required result |
|---|---|
| Source count | Exact source counts equal staged counts; rejects/deferred rows are enumerated |
| Identity | Source tuples are unique and repeatable; no cross-table ID collision |
| Reference | Matched, unmatched, zero/sentinel, and ambiguous references reconcile by family |
| Amount | Raw precision preserved; approved formula/tolerance documented; no guessed direction |
| Chronology | Business date, source insert date, posting instant, and cutover watermark remain distinct |
| Document | Sales/Purchases/returns line/header relationships reconcile at the approved grain |
| Balance | One approved baseline path; no snapshot + movement double count |
| Idempotency | Re-running the same import creates no duplicate staged or posted effect |
| Privacy | No raw customer/supplier/contact/credential data enters repository evidence |
| Cutover | Late transaction, final backup, watermark, and rollback/review policy are approved |

## Current evidence result

The current profile passes structural/count execution, not financial reconciliation. Sales references are high coverage; Purchases are mostly unlinked; return references and type reuse are ambiguous; customer/supplier formulas do not establish direction. Therefore no opening balance or historical posting is approved.
