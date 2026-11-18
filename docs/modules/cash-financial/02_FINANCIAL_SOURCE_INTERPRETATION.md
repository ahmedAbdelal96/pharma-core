# CashFinancial — Financial Source Interpretation and Codebook Evidence

## Interpretation policy

The source supports a financial-record-shaped table, not a proven general ledger. Every statement below separates observed data from interpretation:

- **VERIFIED:** directly observed schema, exact aggregate, or compatible aggregate join.
- **INFERRED:** a useful design hypothesis that still needs operational confirmation.
- **UNKNOWN:** not established by schema, aggregates, or available source behavior.
- **PROPOSED:** future PharmaCore behavior, not a legacy claim.

No raw type value is named `cash`, `customer`, `vendor`, `debit`, `credit`, `sale`, `purchase`, `refund`, or `expense` in the evidence. The numeric buckets remain opaque source codes.

## `Gedo_Financial` evidence

| Field | Verified observation | Safe target decision |
|---|---|---|
| `gf_id` | 25,866/25,866 non-null and distinct | Preserve as source identifier; do not make it the target posting ID |
| `gf_code` | SQL NULL in all 25,866 rows; non-NULL 0, nonblank 0, blank 0, distinct nonblank 0, duplicate excess 0 | Preserve the nullable source field; do not use it as a report key |
| `gf_gedo_type` | 3 raw buckets: 4, 7, 29 | Preserve raw integer; codebook UNKNOWN |
| `gf_value` | 25,866 non-null, positive, non-zero; range 1.00–645,095.00; aggregate 4,521,135.09 | Preserve exact raw decimal; direction UNKNOWN |
| `gf_from_type` | 5 raw buckets: 1, 2, 5, 10, 15 | Preserve raw integer; endpoint role UNKNOWN |
| `gf_from_id` | All rows non-null; numeric overlap with Customer/Vendor is only a candidate | Preserve endpoint ID/type pair; never infer party from numeric overlap |
| `gf_to_type` | 6 raw buckets: 1, 2, 5, 10, 15, 17 | Preserve raw integer; endpoint role UNKNOWN |
| `gf_to_id` | All rows non-null; numeric overlap with Customer/Vendor is only a candidate | Preserve endpoint ID/type pair; never infer party from numeric overlap |
| `gf_form_type` | 5 raw buckets: 6, 11, 12, 16, 18 | Preserve raw integer; form/payment meaning UNKNOWN |
| actor/computer fields | `gf_actual_cashier`, `gf_computer`, and `insert_uid` are populated for all rows; update actor/date are absent | Preserve actor snapshots; never invent a target actor |
| chronology | `insert_date` present for all rows, 2025-01-15 through 2026-11-14 | Preserve source instant; do not call it business/posting date without approval |

## Type combinations

The complete observed combinations are aggregate evidence only:

| `gf_gedo_type` | `gf_from_type` | `gf_to_type` | `gf_form_type` | Rows | Candidate document evidence |
|---:|---:|---:|---:|---:|---|
| 7 | 10 | 1 | 11 | 24,616 | Exactly the matched Sales-header reference population |
| 4 | 1 | 10 | 12 | 1,183 | Exactly the matched Sales-return-header population |
| 4 | 1 | 10 | 18 | 24 | Customer-history candidates include 24 |
| 4 | 1 | 5 | 18 | 15 | Vendor-history candidates include 15 |
| 7 | 10 | 1 | 16 | 14 | Customer-history candidates include 14 |
| 4 | 1 | 15 | 18 | 3 | Vendor-history candidates include 3 |
| 4 | 2 | 15 | 18 | 3 | Unclassified cross-endpoint bucket |
| 7 | 15 | 2 | 16 | 3 | No approved document ownership established |
| 7 | 5 | 1 | 16 | 2 | Vendor-history candidates include 2 |
| 29 | 1 | 2 | 18 | 1 | Unclassified single-row bucket |
| 4 | 1 | 17 | 18 | 1 | Unclassified endpoint bucket |
| 4 | 1 | 5 | 6 | 1 | The sole matched Purchase-header reference |

The table contains 12 combinations whose counts sum exactly to 25,866. No combination contains a NULL type value, and the individual distributions remain 3 `gf_gedo_type` buckets, 5 `gf_from_type` buckets, 6 `gf_to_type` buckets, and 5 `gf_form_type` buckets. The dominant Sales link is strong coverage evidence, not proof that `gf_gedo_type=7` means a sale or that `gf_value` is cash received. The matching Purchase row uses a different combination, while the three purchase-return rows reuse the dominant Sales combination. That reuse makes type-aware, source-aware reconciliation mandatory.

## Document-reference reconciliation

| Source reference | Source rows | Zero/null | Matched `Gedo_Financial` | Unmatched non-zero | Reference cardinality |
|---|---:|---:|---:|---:|---|
| `Sales_header.gf_id` | 24,656 | 40 | 24,616 | 0 | 24,616 IDs, no duplicate document reference |
| `Back_sales_header.gf_id` | 1,183 | 0 | 1,183 | 0 | 1,183 IDs, no duplicate document reference |
| `Purchase_header.gf_id` | 811 | 810 | 1 | 0 | 1 ID |
| `Back_purchase_header.gf_id` | 3 | 0 | 3 | 0 | 3 IDs |
| `Sales_details.back_gf_id` | 39,747 | 38,371 zero/null | 1,376 | 0 | Line-level references require composite line context |

Across matched reference families, 25,855 distinct financial IDs were found. 25,601 appeared in one family only and 254 appeared in more than one family. The Sales/Sales-return overlap is zero, but all 3 purchase-return IDs overlap the Sales family. A financial ID therefore cannot be assigned to one document family by numeric identity alone.

## Amount/date diagnostics

- For 24,616 matched Sales headers, `gf_value` equals `total_bill` within 0.01 for 19,729, `total_after_disc` for 20,596, `total_bill_net` for 23,472, and `bill_cash` for 23,472. These are competing coincidences, not a posting formula. `bill_date` is null for all Sales headers, so chronology cannot be proven against that field; source insert dates are present.
- The sole matched Purchase header has `gf_value=total_bill` within 0.01, but one row cannot establish purchase posting semantics.
- All 1,183 matched Sales-return headers have `gf_value=total_bill_net` within 0.01. All 3 matched Purchase-return headers fail the `gf_value=total` candidate comparison. This is evidence against a universal document-total formula, not proof of a refund direction.
- `Gedo_Financial` values are all positive while Customer/Vendor snapshots contain positive, negative, fractional, and zero totals. Positive source value must not be interpreted as received money.

## Customer and supplier history

All 78 `Gedo_customers` rows match a Customer ID and a text-to-`gf_id` financial candidate. The candidate formula counts against matched rows are: `gf_value=total` 14, `gf_value=ABS(total)` 20, `gf_value=gc_for_him` 24, `gf_value=ABS(gc_for_him)` 24, `gf_value=gc_for_me` 0, and `gf_value=ABS(gc_for_me)` 14. No formula is approved because rows can represent different source events and the type code is unresolved.

All 833 `Gedo_Vendors` rows match Vendor; only 222 match a text-to-`gf_id` financial candidate. On those 222 rows, `gf_value=total` matches 1, `ABS(total)` 1, `gv_for_him` 0, `ABS(gv_for_him)` 15, `gv_for_me` 3, and `ABS(gv_for_me)` 3. This is insufficient to reconstruct payables.

## Conclusion

The safe design is a classified legacy-evidence staging layer plus explicitly approved operational financial effects. No direct `Gedo_Financial` import into a live ledger, no direction inferred from `for_him/for_me`, and no payment generated from a matching `gf_id` alone.
