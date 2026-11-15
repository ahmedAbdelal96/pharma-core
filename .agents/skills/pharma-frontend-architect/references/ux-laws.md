# PharmaCore UX heuristics

Use these as task-specific heuristics, not universal layouts or fixed business workflows.

- Design for the user's primary task and context. A dense table, dialog, drawer, or dedicated page is chosen from the number of fields, editing risk, and need to preserve context.
- Prefer keyboard accessibility and barcode-friendly inputs when the approved workflow actually uses a scanner or rapid entry. Do not impose fixed function-key mappings on unrelated screens.
- Keep focus visible, labels explicit, contrast clear, and controls usable without a mouse.
- For data-driven views, handle the states relevant to the task: loading, success, empty, filtered-empty, error with retry, forbidden/unauthorized, and concurrency conflict when applicable.
- Use server-side search, filters, sorting, and pagination for large approved datasets. Debounce search when it reduces request churn.
- Use clear Egyptian pharmacy terminology only when the feature's requirements define the relevant workflow.
- Do not hide data-integrity or permission problems behind a decorative success state.

