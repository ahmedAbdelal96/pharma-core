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

Show physical and sellable quantities separately using Inventory's returned eligibility and reason. Never recreate POS expiry, batch, store, or provenance rules in React. For valuation, display only backend-authorized exact cost snapshots and preserve Unknown, VerifiedZero, Partial, and Unavailable as distinct states. Do not aggregate quantity across incompatible packaging units or turn missing cost into zero.

