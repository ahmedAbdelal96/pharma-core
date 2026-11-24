# Customers module

Customers owns the modern customer identity and explicit credit eligibility/limit used by Sales and CashFinancial. Credit is never inferred from a walk-in/sentinel value and never defaults to unlimited. Customer list/detail responses use bounded pagination and model-only PostgreSQL `xmin` concurrency tokens.
