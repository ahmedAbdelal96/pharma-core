# Reports and analytics backend

See `docs/modules/reports-analytics/03_METRIC_DICTIONARY.md` for the live formulas and unavailable metrics. Reports uses read-only, no-tracking projections over current owner-module PostgreSQL facts in the single modular monolith; this reporting read boundary does not own or mutate those facts.

- Bound date ranges, result counts, and exports. Apply stable ordering and project only required fields.
- Keep report DTOs separated by permission: operational facts, financial balances, employee attribution, migration evidence, and export.
- Use exact `decimal` database arithmetic and invariant decimal text. Never convert units across product packaging levels unless the approved packaging contract is part of the dimension.
- Define date source and UTC boundaries; historical source insertion time is not business date.
- Returns remain a separate document population unless an approved net formula specifies linkage, date, and rounding.
- Export is audited, safe against spreadsheet formula injection, and rejects oversize ranges rather than truncating.
- Run real PostgreSQL integration coverage on `pharmacore_test_*`; read-only operational verification must not post fixture rows.
