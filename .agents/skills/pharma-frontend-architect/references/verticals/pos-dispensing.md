# POS and dispensing reference

This is domain context only. Do not implement POS, cashier, prescription, payment, return, or controlled-medicine workflows without approved requirements and a verified backend contract.

When such a workflow is approved, confirm:

- the primary user and speed/keyboard/barcode needs;
- product, batch, unit, expiry, price, discount, and payment semantics;
- expiry and controlled-medicine safety rules;
- immutable posting and approved return/reversal paths;
- permissions, audit, concurrency, and real API states.

The frontend must display backend-authoritative totals and inventory decisions, handle retry/forbidden/conflict states, and test the real flow. Fixed F-key mappings, FEFO selection, payment methods, and expiry thresholds are product decisions, not defaults from this reference.

