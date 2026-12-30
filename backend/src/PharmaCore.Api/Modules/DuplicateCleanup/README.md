# Duplicate cleanup

Owner-reviewed duplicate candidates for products, customers, and suppliers.
There is no automatic merge. A merge requires `duplicates.merge`, a fresh
preview fingerprint, an explicit reason, and explicit choices for conflicts.

The loser is never deleted: it is retired/inactivated and a
`duplicate_merges` alias record preserves the survivor link, before-state,
choices, and repoint counts. Historical snapshots and audit rows are not
rewritten.

Safety boundaries:

- Legacy-sourced customers/suppliers are blocked until every legacy refresh
  importer resolves merge aliases; otherwise a refresh could reactivate or
  repoint the loser.
- Products merge only when approved packaging is equivalent (or the loser has
  no stock/history requiring it), no open purchase/held-sale/count work exists,
  and no legacy opening-stock identity would be moved.
- Supplier invoice-number collisions and in-flight purchase/return documents
  block the merge. Overlapping supplier-product associations stay on the loser
  unless the owner explicitly chooses loser terms for the survivor association.
- Customer/supplier opening balances are never silently combined. Pending
  opening work that would become ambiguous blocks the merge.

Candidate generation scans at most the 5000 most recent records per type, so very old duplicates may need a narrower future search. Barcode identifiers repoint to the survivor; loser name/code search alias surfacing in every directory screen is not yet implemented, so use the merge record/audit as the alias evidence until that UI is added.
