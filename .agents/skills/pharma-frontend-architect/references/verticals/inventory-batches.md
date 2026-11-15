# Inventory, batches, and expiry reference

This is safety context only. Do not create inventory tables, expiry thresholds, reorder automation, or adjustment workflows without approved requirements.

When inventory is approved, confirm:

- whether stock is batch-tracked;
- month/year versus date-only expiry semantics;
- box/strip/unit conversion and rounding rules;
- expired, near-expiry, shortage, and slow-moving definitions;
- count, adjustment, approval, concurrency, and audit behavior;
- permissions and the authoritative source of quantities.

The UI should show batch and expiry context returned by the backend and never calculate authoritative stock or silently infer a threshold.

