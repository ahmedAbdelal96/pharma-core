# CashFinancial module

CashFinancial owns store-scoped cash drawers, manual digital tender attestations, customer receivables, collections, and sale refunds. Account movements are append-only application effects with idempotency keys. Digital references are recorded as `OPERATOR_ATTESTED`; no provider verification is claimed. Credit refunds use a durable receivable-adjustment ledger so retries cannot reduce the same receivable twice.
