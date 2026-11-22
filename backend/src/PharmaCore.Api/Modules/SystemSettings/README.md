# System Settings module

System Settings owns the pharmacy installation profile and the browser-safe receipt and barcode-label display configuration.

## HTTP contract

- `GET/PUT /api/system-settings/profile` — profile identity and contact fields.
- `GET/PUT /api/system-settings/receipt-print` — receipt name, phone, header, footer, and copy count.
- `GET/PUT /api/system-settings/barcode-label` — label name and phone display values.
- `GET /api/system-settings/summary` — bounded external/UI summary.

Reads require `settings.profile.view`; writes require the owning edit permission. Writes use the existing server-side session authorization, trusted-origin middleware, PostgreSQL provider-backed `xmin` concurrency, and `IAuditService`.

The module deliberately does not expose or interpret legacy `s_print_type`, `bar_type`, `bar_size`, `p_bar_name`, `p_bar_tel`, `no_decimal`, `no_exp`, `mini_money`, `auto_unsaved`, or `syndicate_id`. Their classifications and future reconciliation decisions remain in the System Settings legacy evidence documents.

Browser printing means preview plus `window.print()` dialog request. The module does not enumerate printers, claim physical delivery, persist a fake printer assignment, or access ZPL/EPL devices. Scanner testing remains a frontend keyboard-wedge/Enter workflow.

Future Sales code consumes `IReceiptTemplateReader` and snapshots the returned `ReceiptTemplateSnapshot` on a posted sale. It must not query these entities directly or use the HTTP endpoint for in-process calls.
