# Pharmacy domain safety reference

These are safety principles to apply when an approved pharmacy workflow is being designed. They are not permission to implement POS, inventory, purchasing, controlled-medicine, or multi-branch workflows.

## Safety invariants

- The backend owns authoritative stock, money, tax, discount, expiry, and permission decisions.
- Never use JavaScript floating-point arithmetic for authoritative financial or stock totals.
- Preserve batch identity whenever a workflow handles expiry, pricing, recall, return, or reconciliation.
- Expiry may be month/year or date-only data. Confirm the approved interpretation; do not silently treat a month/year as the first day of the month.
- Unit conversions such as box, strip, tablet, and ampoule require an explicit product definition and invariant. Do not invent conversion factors or permit arbitrary fractional units.
- Expired stock must be clearly identified and must not be dispensed when the approved business rule says so.
- Posted financial or stock documents should be corrected through an approved return, reversal, or adjustment path rather than destructive edits.
- Controlled-medicine handling, FEFO selection, near-expiry thresholds, branch behavior, and audit requirements require verified product and legal requirements.

## Frontend implications

Display batch, unit, expiry, and price context when the backend provides it. Show safe loading, empty, error, permission, and conflict states. Use backend-provided decimal values and statuses. Never hide an unsafe condition just to keep a form moving.

