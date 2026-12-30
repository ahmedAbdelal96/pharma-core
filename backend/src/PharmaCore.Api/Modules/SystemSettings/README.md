# System Settings module

System Settings owns the pharmacy installation profile and the browser-safe receipt and barcode-label display configuration.

## HTTP contract

- `GET/PUT /api/system-settings/profile` — profile identity and contact fields.
- `GET/PUT /api/system-settings/receipt-print` — receipt name, phone, header, footer, and copy count.
- `GET/PUT /api/system-settings/barcode-label` — label name/phone plus the owner «تسطيرة» layout: label width/height mm (XP-235B bounds, editable roll size, default 58×25), font scale, barcode height, explicit medicine-name language (`Arabic`/`English`/`Both`, falling back to the recorded other name), and per-field visibility/zone (Top/Middle/Bottom)/alignment/order for pharmacy name, phone, barcode lines, barcode text, supplier code, item code, Arabic/English medicine name, unit, public price, expiry, and batch. Defaults mirror the owner label; a null layout in an update preserves the stored layout for older clients.
- `GET /api/system-settings/summary` — bounded external/UI summary.

Reads require `settings.profile.view`; writes require the owning edit permission. Writes use the existing server-side session authorization, trusted-origin middleware, PostgreSQL provider-backed `xmin` concurrency, and `IAuditService`.

The module deliberately does not expose or interpret legacy `s_print_type`, `bar_type`, `bar_size`, `p_bar_name`, `p_bar_tel`, `no_decimal`, `no_exp`, `mini_money`, `auto_unsaved`, or `syndicate_id`. Their classifications and future reconciliation decisions remain in the System Settings legacy evidence documents.

Browser printing means the preview and the exact printable markup are rendered into a dedicated hidden iframe, then that iframe requests the browser print dialog. The print document contains only the approved receipt or label content, with explicit RTL/LTR handling; it does not expose the settings shell, sidebar, or form controls. The module does not enumerate printers, claim physical delivery, persist a fake printer assignment, or access ZPL/EPL devices. Scanner testing remains a frontend keyboard-wedge/Enter workflow.

The settings preview/test print render the same layout markup as queue labels with an explicitly scoped CODE128 demo value (`PHARMA-TEST-001`) from the maintained JsBarcode encoder. Item code/ID and supplier code are reference text, never the barcode value. This is not a decoding of legacy `co_inf.bar_type`, and it is not evidence of physical printer or scanner compatibility; roll size and XP-235B output need field testing.

Future Sales code consumes `IReceiptTemplateReader` and snapshots the returned `ReceiptTemplateSnapshot` on a posted sale. It must not query these entities directly or use the HTTP endpoint for in-process calls.
