# System Settings — Printing and Device Architecture

**Status:** Design specification — not for implementation without owner review and technology verification.  
**Critical context:** PharmaCore is a web application (React + ASP.NET Core), NOT a Windows desktop app.

---

## 1. The Core Problem

The legacy pharmacy system was a **Windows desktop application** with direct access to Windows GDI printing APIs. It could:
- Enumerate all installed Windows printers programmatically.
- Select a printer silently by name.
- Send raw ESC/POS commands to thermal printers.
- Send raw ZPL/EPL commands to label printers.
- Print without showing a dialog box to the user.

A **React web application running in a browser cannot do any of these things** directly. This is not a framework limitation — it is a fundamental browser security boundary that protects against malicious websites controlling physical devices.

This section analyzes each feasible approach and recommends the right architecture for PharmaCore's pharmacy context.

---

## 2. Receipt and Invoice Printing

### 2.1 Approach Comparison

#### Option A: Browser `window.print()` with Print-Ready HTML/CSS

**How it works:**
- The backend renders a receipt HTML template.
- The frontend displays it in a hidden `<iframe>` or dedicated print container.
- `window.print()` opens the browser's standard print dialog.
- The user selects the printer and clicks Print.

**Advantages:**
- Zero additional infrastructure.
- Works on any workstation without installation.
- Supports any Windows printer that has a driver installed.
- Full CSS control over layout (narrow thermal width, A4, etc.).
- Arabic RTL text renders correctly.

**Disadvantages:**
- Cannot silently select a printer — the user must interact with the print dialog each time.
- Paper size must be matched in the print dialog by the user.
- Print dialog appearance varies between Chrome, Edge, and Firefox.

**Verdict: Recommended for receipts in Phase 1.** The dialog is a one-time per-print interaction — acceptable for pharmacy workflows. A "طباعة" button that triggers the print flow is consistent with how pharmacists already operate.

#### Option B: PDF Generation (Backend → Frontend Download → Print)

**How it works:**
- ASP.NET Core generates a PDF receipt (using QuestPDF, Telerik Reporting, or similar).
- Frontend downloads the PDF.
- User opens PDF and prints from their PDF viewer.

**Advantages:**
- Exact layout control.
- Archivable document.
- Works offline once downloaded.

**Disadvantages:**
- Requires a .NET PDF library (additional dependency, potential licensing cost).
- Two-step workflow (download, then print) — slower than direct print.
- Still shows the OS print dialog.
- Overkill for simple receipts.

**Verdict: Consider only for formal A4 invoices (future Purchases module). Not recommended for cashier receipts.**

#### Option C: Windows Print Companion Agent

**How it works:**
- A small Windows service or Electron/NWJS app runs on the workstation.
- PharmaCore frontend sends print jobs to the local agent via `localhost:XXXXX` HTTP.
- The agent uses Windows APIs to send directly to the selected printer silently.

**Advantages:**
- True silent printing (no dialog).
- Full printer selection control.
- Can send raw ESC/POS to thermal printers.
- Real printer status query possible.

**Disadvantages:**
- Requires installation on EVERY workstation.
- Must be maintained, updated, and secured separately.
- Browser-to-localhost communication requires the agent's localhost certificate to be trusted, or the browser's security must be relaxed.
- Mixed HTTPS → HTTP communication requires careful configuration.
- Increases operational complexity significantly.
- Support burden when the agent crashes or updates fail.

**Verdict: Justified ONLY if silent printing is a confirmed operational requirement** (e.g., the pharmacist never touches the keyboard, barcode label printing must be fully automatic). Do not implement without documented evidence of this requirement.

### 2.2 Recommended Receipt Printing Architecture

**Phase 1: Browser `window.print()` with HTML/CSS receipt templates.**

Receipt Template contract:
- Stored as a Razor/HTML template on the backend at `Modules/SystemSettings/Templates/Receipt.cshtml` (or equivalent).
- Template receives a `ReceiptTemplateModel` DTO: pharmacy name, header, footer, copy count, line items (from future Sales module).
- Template is rendered server-side and returned as HTML.
- Frontend renders in a hidden `<iframe>` with class `print-only`; `media="print"` CSS hides all other page elements.

Print CSS:
```css
@media print {
  .no-print { display: none !important; }
  .print-only { display: block !important; }
  @page { size: 80mm auto; margin: 0; }   /* thermal */
  /* or @page { size: A4; margin: 1cm; }  /* A4 invoice */
}
```

The `s_print_type` field (pending decode) will select between these `@page` sizes.

**Multiple copies:** The browser's print dialog has a "copies" field. For automatic multi-copy without dialog interaction, the backend can render N copies of the receipt concatenated in the HTML template, separated by `page-break-after: always`. This is reliable across all printers.

---

## 3. Barcode Label Printing

### 3.1 Barcode Label Printers vs Receipt Printers

Barcode label printers (Zebra, Argox, TSC, Datamax) differ fundamentally from receipt printers:
- They use their own command languages: **ZPL** (Zebra), **EPL** (older Zebra), **TSPL** (TSC), **DPL** (Datamax).
- They have fixed label dimensions configured on the printer hardware.
- Sending HTML/CSS to them does NOT work — they interpret only their native command language.
- Label dimensions, gap settings, and media type are hardware-configured, not software-configured.

**This is the strongest case for a print companion agent**, because:
- A browser cannot send ZPL/EPL commands to a printer.
- Even `window.print()` to a label printer produces garbled output unless the Windows driver presents the printer as a generic document printer.

### 3.2 Label Printing Approach Comparison

#### Option A: Browser Print via Windows Generic/Document Printer Driver

If the label printer has a Windows document driver (not a raw command driver), `window.print()` CAN work:
- The browser sends PDF/HTML to the Windows driver.
- The driver translates to the printer's command language.
- Many Zebra, TSC, and Argox printers support this via "ZDesigner" or "TSPL" document drivers.

**Verdict: Feasible if the pharmacy uses a printer with a document driver. Must be tested on the actual device before committing.**

#### Option B: QR Code / Web-Based Labels as an Interim

For pharmacies where label printing is not critical or the hardware is unknown:
- Use `window.print()` with carefully sized label CSS.
- May require the user to set the paper size in the printer dialog.
- Not suitable for high-volume automatic label printing.

**Verdict: Acceptable interim for pharmacies without dedicated label printers.**

#### Option C: Windows Print Companion Agent with ZPL/EPL Generation

The backend generates ZPL (or EPL/TSPL) command strings from the label configuration.
The frontend sends this command string to the local companion agent.
The agent sends the raw command to the label printer port.

**Verdict: Required for professional pharmacy label printing with dedicated label printers. Implement in Phase 2 when the actual printer model is known.**

### 3.3 Recommended Barcode Label Architecture

**Phase 1:**
- Render barcode labels as print-ready HTML using a JS barcode library (JsBarcode or bwip-js) on the frontend.
- Use `window.print()` with label-sized `@page` CSS.
- Provide label size selection from a small set of well-known dimensions (e.g., 50×30mm, 70×40mm, 100×50mm, A4-sheet of labels).
- Display a live label preview in the barcode settings tab.
- Document that this may not work correctly with raw-command-only label printers.

**Phase 2 (requires companion agent decision):**
- Implement a local agent that accepts a label print command from `localhost`.
- Backend generates ZPL/TSPL commands for the configured label format.
- Frontend sends via agent.

The `bar_type` and `bar_size` fields from `co_inf` must be decoded before label format options can be properly named. See `01_LEGACY_DISCOVERY.md` for classification.

### 3.4 Barcode Symbology

The legacy `bar_type` field's values are UNKNOWN. PharmaCore's default will be:
- **Code 128** — widely readable, supports alphanumeric, common in Egyptian pharmacy software for internal product codes.
- **EAN-13 / EAN-8** — if the product already has a registered barcode.
- **Code 39** — simpler, older scanners.

The pharmacy owner must confirm which symbologies their scanners and printers support before `bar_type` values are mapped.

---

## 4. Printer Failure Safety

### 4.1 Principle

A failed print must NEVER:
- Silently create another business transaction.
- Roll back a transaction that has already been committed.
- Leave the user unable to get a copy of a completed sale.

### 4.2 Architecture Contract for Future Sales Module

The following contract must be respected by every future module that triggers printing:

```
1. Business transaction commits FIRST (database write, stock update, etc.).
2. Print is triggered AFTER the transaction succeeds.
3. If print fails, the transaction is NOT reversed.
4. The transaction record stores its "print attempted at" and "print succeeded" state.
5. A "REPRINT" action is available on the transaction record.
6. Reprint uses the template state at transaction time (from stored template snapshot or version ID).
7. Reprint does NOT create a new transaction.
```

**PharmaCore receipt template versioning strategy:**
- Store a snapshot of the receipt template data (header, footer, name, phone, etc.) alongside each transaction in the Sales module's print metadata.
- This avoids reprinting with a stale template if the pharmacy changes its header after the sale.
- System Settings owns the template; Sales owns the snapshot. No circular dependency.

### 4.3 User Guidance on Print Failure

When `window.print()` is cancelled by the user:
- Display: "لم تتم الطباعة. يمكنك إعادة الطباعة من سجل الفواتير."
- Do NOT reverse the transaction.
- Do NOT show an error (cancellation is intentional).

When the print dialog shows but print fails (printer offline):
- The browser has limited feedback on print job outcome.
- Display a warning: "إذا لم تتم الطباعة، يمكن إعادتها من سجل الفواتير."

---

## 5. Barcode Scanner Integration

### 5.1 Scanner Types

| Type | Description | Web Support |
|---|---|---|
| **Keyboard Wedge (USB HID)** | Most common pharmacy scanner. Plugs in via USB, presents as a keyboard. Sends barcode characters followed by Enter or Tab. | ✓ **Fully supported** — input arrives as keyboard events |
| **Serial/COM port scanners** | Older scanners using RS-232. Require a COM port adapter. | ✗ **Not directly supported** — requires Web Serial API (Chromium only, behind flag) or companion agent |
| **Bluetooth HID scanners** | Present as wireless keyboard wedge. | ✓ **Supported** — same as USB HID |
| **Network scanners** | Send data via TCP/IP. | ✗ **Not supported** directly — requires backend socket listener or companion agent |

**Conclusion:** Keyboard wedge USB HID scanners are the dominant pharmacy scanner type and are fully supported by web browsers with no additional infrastructure.

### 5.2 Input Detection Pattern

A keyboard wedge scanner fires `keydown` events rapidly, completing an entire barcode (10–20 characters) in under 50ms, then fires an Enter key.

**Detection algorithm:**
1. Set a `lastKeyTime` timestamp on each `keydown`.
2. If the elapsed time since the last keystroke is < 50ms, accumulate the character.
3. When Enter/Tab is received after a rapid sequence, emit the accumulated value as a "scan complete" event.
4. If keystrokes arrive slowly (> 100ms apart), treat as manual keyboard input.

This algorithm is already embedded in `<BarcodeScanInput>` in `@/common/components/pharmacy/barcode-scan-input.tsx`.

### 5.3 Known Failure Modes and Mitigations

| Failure | Cause | Mitigation |
|---|---|---|
| Arabic keyboard layout active | Scanner sends characters that map to Arabic when keyboard layout is Arabic | Display a warning: "تأكد من تفعيل اللغة الإنجليزية على لوحة المفاتيح" |
| Truncated scan | Scanner not configured to send terminator (Enter/Tab) | Scanner test screen shows character count; warn if unexpectedly short |
| Duplicate scan | Scanner fires twice for one barcode | Debounce: ignore a second scan of the same value within 500ms |
| Focus lost | Active input field loses focus before scan completes | The scanner input field maintains its own `autoFocus` and shows a visual focus ring |
| Malformed barcode | Damaged label or wrong symbology | Display the raw value with a warning; never silently discard |

### 5.4 Scanner Configuration (No Backend Required)

Scanner configuration (suffix key, interface type) is a **hardware setting** on the scanner itself, not a database setting. PharmaCore's scanner test screen helps the pharmacist verify that the scanner is correctly configured. PharmaCore does not need to store scanner settings.

The exception: if a future Inventory module needs to scan serial numbers or batch numbers from a fixed format, a "scan format validation rule" may be needed. That belongs in Inventory, not Settings.

---

## 6. Architecture Decision Summary

| Decision | Recommendation | Confidence | Blocking question |
|---|---|---|---|
| Receipt printing method | `window.print()` + server-rendered HTML templates | High | None |
| Receipt paper size support | CSS `@page` with size selection; `s_print_type` decode needed for narrow thermal | Medium | `s_print_type` values |
| Barcode label printing Phase 1 | `window.print()` + JS barcode rendering in HTML | Medium | Test on actual printer required |
| Barcode label printing Phase 2 | Local companion agent for ZPL/TSPL if needed | Conditional | Hardware confirmation required |
| Barcode symbology | Code128 as default; owner confirms `bar_type` mapping | Medium | `bar_type` values |
| Scanner integration | Keyboard wedge USB HID — no extra infrastructure | High | None |
| Print companion agent | Not in Phase 1; justified only if silent printing confirmed | Low | Operational requirement needed |
| Printer selection (receipt) | Browser print dialog (workstation-local); no PostgreSQL storage | High | None |
| Print failure safety | Transaction commits before print; reprint from records | High | None |
