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

**Phase 1: Browser `window.print()` with HTML/CSS receipt templates.** The current frontend keeps this request isolated in a reusable hidden iframe. The preview and print path share the same escaped markup builder, and the iframe contains only the approved receipt or label document—not the settings shell, sidebar, or form controls.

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

The target application must select a named `@page` size from an approved product setting. The legacy `s_print_type` value is preserved as raw migration evidence until its meaning is verified; it must not silently select a paper size.

**Multiple copies:** The product must define whether the operator uses the browser dialog's copies control or a generated multi-page document. Do not claim that duplicating HTML pages is reliable across all browsers/printers, and do not silently multiply a business transaction. The print contract must be tested on the actual target hardware.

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

**Verdict: Conditional. It is required only if a documented hardware test proves that browser printing cannot meet the approved workflow. Do not infer this from the printer brand or from legacy field names.

### 3.3 Recommended Barcode Label Architecture

**Phase 1:**
- Render barcode labels as print-ready HTML using a maintained JS barcode library (JsBarcode) on the frontend. The current demo is explicitly CODE128 and does not interpret legacy `bar_type`.
- Use the shared isolated print iframe, which requests `window.print()` on the iframe document with label-sized `@page` CSS.
- Provide label size selection only from dimensions approved for the actual target printer; do not guess from legacy `bar_size`.
- Display a live label preview in the barcode settings tab.
- Document that this may not work correctly with raw-command-only label printers.

**Phase 2 (requires companion agent decision):**
- Implement a local agent that accepts a label print command from `localhost`.
- Backend generates ZPL/TSPL commands for the configured label format.
- Frontend sends via agent.

The `bar_type` and `bar_size` fields from `co_inf` must be preserved as raw values and decoded before label format options can be named. See `01_LEGACY_DISCOVERY.md` for the observed values and UNKNOWN semantics.

### 3.4 Barcode Symbology

The legacy `bar_type` field's semantics are UNKNOWN; the isolated row contains the raw value `'1'`. PharmaCore must not select Code 128, EAN, Code 39, or any other symbology as a legacy translation without product evidence. Future barcode rendering must accept the domain-approved symbology and preserve alphanumeric/special barcode payloads where the owning product contract permits them.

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

### 5.1 Scanner Types and the current browser contract

| Type | Description | Web Support |
|---|---|---|
| **Keyboard Wedge (USB HID)** | Presents as keyboard input. The current shared input accepts characters in a focused field and submits on Enter. | ✓ **Supported for the tested Enter-suffix flow** |
| **Serial/COM port scanners** | Older scanners using RS-232. Require a COM port adapter. | ✗ **Not directly supported** — requires Web Serial API (Chromium only, behind flag) or companion agent |
| **Bluetooth HID scanners** | Present as wireless keyboard wedge. | ✓ **Supported** — same as USB HID |
| **Network scanners** | Send data via TCP/IP. | ✗ **Not supported** directly — requires backend socket listener or companion agent |

**Conclusion:** The current browser contract supports manual typing and keyboard-wedge input only when the scanner sends characters to the focused field and terminates with Enter. This does not identify the device, validate a barcode, or support every scanner suffix.

### 5.2 Current input behavior and future test boundary

The existing `<BarcodeScanInput>` is a controlled text input with autofocus, an F2 focus shortcut, and an `Enter` handler that submits a non-blank trimmed value and clears the field. It has no timing-based scanner detection, no Tab-suffix handling, and no scanner/manual classification. The input intentionally accepts arbitrary text; numeric-only EAN/Code128 heuristics are not valid here.

Future changes may add an explicitly configured completion strategy, but must not rely on a universal 50ms/100ms threshold. Any scanner enhancement requires tests that compare slow manual typing, supported keyboard-wedge input, missing terminator, focus loss, and alphanumeric/special payloads on the actual supported hardware.

### 5.3 Known Failure Modes and Mitigations

| Failure | Cause | Mitigation |
|---|---|---|
| Arabic keyboard layout active | Scanner sends characters that map to Arabic when keyboard layout is Arabic | Display a warning: "تأكد من تفعيل اللغة الإنجليزية على لوحة المفاتيح" |
| Truncated scan | Scanner or operator submits an incomplete value | Show the raw submitted value and character count; do not claim completeness without a product-specific rule |
| Duplicate scan | Scanner fires twice for one barcode | Duplicate suppression belongs to the owning transaction workflow and requires an approved idempotency rule |
| Focus lost | Active input field loses focus before scan completes | The scanner input field maintains its own `autoFocus` and shows a visual focus ring |
| Unexpected characters | Keyboard layout or device configuration changes the payload | Display the raw value; never silently discard or rewrite it |

### 5.4 Scanner Configuration (No Backend Required)

Scanner configuration (suffix key, interface type) is a **hardware setting** on the scanner itself, not a database setting. PharmaCore's scanner test screen helps the pharmacist verify that the scanner is correctly configured. PharmaCore does not need to store scanner settings.

The exception: if a future Inventory module needs to scan serial numbers or batch numbers from a fixed format, a "scan format validation rule" may be needed. That belongs in Inventory, not Settings.

---

## 6. Architecture Decision Summary

| Decision | Recommendation | Confidence | Blocking question |
|---|---|---|---|
| Receipt printing method | `window.print()` + server-rendered HTML templates | High | None |
| Receipt paper size support | Approved product format + CSS `@page`; legacy `s_print_type` remains raw until mapped | Medium | Legacy mapping and hardware test |
| Barcode label printing Phase 1 | Preview/`window.print()` only when the target driver is verified | Conditional | Actual printer model and test |
| Barcode label printing Phase 2 | Local companion agent for raw commands only if the hardware test requires it | Conditional | Approved operational need and security design |
| Barcode symbology | No legacy default; use an approved target value | High | Product/barcode evidence |
| Scanner integration | Focused text input + Enter submission as currently implemented | High | Supported hardware test |
| Print companion agent | Not in Phase 1; justified only if silent printing confirmed | Low | Operational requirement needed |
| Printer selection (receipt) | Browser print dialog; no actionable printer assignment in browser-only mode | High | None |
| Print failure safety | Transaction commits before print; reprint from records | High | None |
