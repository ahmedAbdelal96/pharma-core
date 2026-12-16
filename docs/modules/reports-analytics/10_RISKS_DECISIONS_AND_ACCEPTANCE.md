# Risks, Decisions, and Verification

Basic read-only report aggregates are implemented based on the current owning-domain contracts. The discovery-era “implementation blocked pending owner review” language is obsolete. Product/cost accounting questions stay blocked individually in the metric dictionary.

Verified contract choices: modern sales dates use `PostedAtUtc`; a range is UTC inclusive from day through the day after `to`; previous period has the same inclusive day count; weeks start Monday; product popularity counts invoice lines; returns are separate; inventory expiry is a position count with a 90-day threshold; financial figures are posted CashFinancial ledgers only.

Acceptance verification covers PostgreSQL report endpoints, date bounds, CSV response, separate financial DTO authorization contract, supplier payment reversal and idempotency, frontend typecheck/build, and real browser rendering on an isolated test database. Real `pharmacore_dev` verification is read-only and reports query timings/counts without copying records.

Outstanding unavailable measures include COGS/margin/profit, legacy source balances, stock valuation, reorder thresholds, mixed-unit product quantity rankings, discounts, legacy sale business dates, and legacy category analytics.
