# CashFinancial — Account, Cash, Customer, and Supplier Relationships

## Account tree

`Account_Tree` contains 114 exact rows. `account_id` is distinct for all rows, `account_code` is non-blank and distinct, and all 114 `account_start_money` values are zero. There are 113 non-zero `account_major` values; all 113 match another `account_id`, with no self-parent candidate. This verifies a candidate hierarchy, not a valid chart of accounts, account class system, balance direction, or double-entry ledger.

**Migration decision:** preserve `account_id`, `account_code`, names, `account_major`, start-money snapshot, and audit fields as raw source evidence. Do not generate target posting accounts or opening balances until account classification and ownership are approved.

## Cash depots and bank candidates

`Cash_depots` contains 5 rows. All 5 have non-zero `bank_id` candidates, but **0/5 match** the 2-row `Co_bank` master. Current money is non-negative: 2 positive rows and 3 zero rows, range 0–54,768.13, aggregate 55,768.13. The fields and names suggest an operational cash/bank-location candidate, but the evidence does not prove that each row is a physical cashier drawer.

`Co_bank` contains 2 rows with distinct IDs and non-blank distinct codes. No source-enforced relationship exists between the bank candidate and depot candidate.

**Migration decision:** preserve depot/bank identifiers and raw class/account/bank references; classify each location only after owner review. Do not expose these as cash drawers or bank accounts automatically.

## Customer financial snapshots

`Customer` contains 25 rows. `customer_current_money` has 16 positive, 3 negative, and 6 zero values, range -208 to 6,473.10, aggregate 12,497.15. `customer_start_money` is zero for all 25; `customer_max_money` is non-zero for all 25. `customer_rate_pay` has one observed bucket, and `customer_pay_type` has one non-null bucket, but neither code is decoded.

`Gedo_customers` contains 78 rows: `gc_for_him` has 64 positive, 14 zero, and no negative values; `gc_for_me` has 14 negative and 64 zero values; `total` has 61 positive, 13 negative, and 4 zero values. These mixed signs are not enough to approve which party owes money or whether the fields are snapshots, event deltas, or display calculations.

**Ownership decision:** Customers owns identity, customer classification, and approved credit eligibility display. CashFinancial owns any authoritative balance/effect. A target customer record must not carry an independently editable financial balance.

## Supplier financial snapshots

`Vendor` contains 161 rows. `vendor_current_money` and start/max money fields are preserved as source snapshots; no target payable is approved from their names. `Gedo_Vendors` contains 833 rows and all `vendor_id` candidates match Vendor. Its `gv_for_him` has 20 negative and 813 zero values; `gv_for_me` has 813 positive and 20 zero values; `total` has 828 positive, 3 negative, and 2 zero values. Only 222 `gf_id` text references match `Gedo_Financial`.

**Ownership decision:** Vendors/Purchases owns supplier identity and commercial documents. CashFinancial owns approved payable/payment effects. An invoice row does not automatically create a payable, and an unmatched `gf_id` does not automatically mean a missing payment.

## Empty structures and absence evidence

The current restore has zero rows in `Cash_disk_close`, `Branches_Cash_disk_close`, `Checks`, `Tuning_accounts`, `Gedo_employee`, `Gedo_installment`, `installment`, `installment_state`, and `Employee_cash_advance`. `Tuning_accounts_reason` has 6 rows but no adjustment events. The inventory does not establish exact tables named `Shift`, `Safe`, `Payments`, or `Safes_transactions`.

This absence limits legacy reconstruction; it does not prohibit a modern cash-session design. Any modern session workflow is `PROPOSED`, not a migrated legacy feature.
