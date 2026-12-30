# المستمع المخفي لقارئ الباركود — Reusable Hidden Scanner Capture

Ahmed's settled rule (owner requirements §26): while a product-reading screen is
open, scanning a barcode must act immediately **without clicking the combobox
or any field first**, wherever the cursor/focus currently is — exactly like the
old e-stock hidden capture. The listener is **one shared reusable component**;
screens never reimplement burst detection.

## The one shared implementation

- Burst detection (pure, unit-tested): `frontend/src/common/utils/barcode-scanner-capture.ts`
  (`BarcodeBurstDetector`, `normalizeScannerChar`, `isScannerTerminator`).
- Hook: `frontend/src/common/hooks/use-global-barcode-scanner.ts`
  (`useGlobalBarcodeScanner`).
- Component (preferred): `GlobalBarcodeScannerCapture` from `@/common/components`
  (`frontend/src/common/components/pharmacy/global-barcode-scanner-capture.tsx`).

## Usage — a screen only passes `onScan`

```tsx
import { GlobalBarcodeScannerCapture } from '@/common/components'

// Page context (sale, purchase, stocktake, product search, returns, …):
<GlobalBarcodeScannerCapture onScan={(barcode) => addScannedItem(barcode)} />

// Dialog context (quick-add, bulk prices, PO receiving, alternatives, held…):
{open && <GlobalBarcodeScannerCapture scope="dialog" onScan={handleScan} />}
```

Options: `enabled`, `scope: 'page' | 'dialog'`, `onError`, and burst
timing/length overrides (rarely needed). `onScan` may be async; repeated rapid
scans are queued and delivered **in scan order**, never deduplicated by value
and never lost.

## Behavior contract (do not weaken)

- **No focus needed.** Capture-phase listener works with focus on body, a
  button, a select, or any editable field (quantity, price, discount,
  customer/supplier combobox, expiry, notes).
- **No reader configuration required.** A scan completes either immediately
  on **Enter/Tab** (rapid burst, average inter-key ≤ 45 ms, ≥ 4 chars) **or**
  by itself after **80 ms of idle silence** following a qualified burst
  (≥ 6 chars, average inter-key ≤ 35 ms, no gap > 60 ms). Ahmed must never
  have to configure the reader device to press Enter. A terminator arriving
  just after idle completion (within 220 ms of the last character) is that
  scan's suffix and is swallowed exactly once — never a double add, and it
  does not trigger the focused button/form.
- **Manual typing is never stolen.** Slow typing passes through untouched.
  The first two burst characters may briefly enter the focused field; on a
  confirmed scan the field's original value/selection is restored exactly.
  A burst that does not qualify, or a qualified burst followed by a slower
  manual key, is released and replayed into the focused field — nothing
  typed is lost.
- **Back-to-back boxes, no perceptible wait.** Scanning item after item
  works with or without suffixes: a > 50 ms gap after a qualified burst
  starts a possible next segment and holds the previous burst; when the
  next segment proves itself a scan (≥ 6 rapid chars) the previous box
  finalizes immediately and the current one keeps capturing — barcodes
  never merge, repeated scans of the same item are never deduplicated
  (they mean quantity), and an async handler slower than the scans still
  receives them in scan order via the queue. If the next segment never
  proves itself, it was manual continuation and everything is released.
  Known ambiguity:
  a human typing ≥ 6 characters at scanner pace (avg ≤ 35 ms) and then
  pausing is indistinguishable from a no-suffix scan and will be treated as
  one; likewise a key arriving at scanner pace joins the barcode.
- **Visible search inputs** that should clear on a confirmed scan instead of
  restoring a partial query carry `data-barcode-scan-clear="true"`
  (`BarcodeScanInput` and the POS combobox already do).
- **Modal priority.** `scope="page"` ignores scans while any modal dialog is
  open — a scan never adds behind a modal. `scope="dialog"` only handles
  scans whose target is inside the open dialog. Only the most recently
  mounted enabled capture handles a scan, so nested contexts win and no scan
  is handled twice (including when the visible scanner combobox itself is
  focused — its Enter handler is not also fired).
- **Ignored targets:** password/file/checkbox/radio/range/color/button-type
  inputs and `contentEditable` — scanning there does nothing.
- **Keyboard layouts:** characters are normalized from physical `event.code`
  first, so an Arabic keyboard layout does not corrupt the barcode;
  Arabic-Indic digits map to ASCII digits. Ctrl/Alt/Meta shortcuts and IME
  composition are ignored.
- **Screen responsibility:** the capture delivers the raw barcode string only.
  The screen resolves it through the authoritative resolver
  (`productsApi.resolve`, supplier lookup, inventory stock search, POS scan),
  shows a clear Arabic error for unknown/ambiguous barcodes, and never adds
  the wrong item. Item code/ID is distinct from the barcode; the full-box
  (largest) unit is the default.
- **Scanner configuration:** none required beyond keyboard-wedge mode.
  Enter/Tab suffix, no suffix, or a late suffix all complete exactly once.
  Very short codes (< 6 chars) without a suffix are not idle-completed
  (manual-typing protection); they still work with Enter/Tab or manual
  entry. Verify on the real scanner in field acceptance (Settings →
  scanner test works from anywhere on that screen).

## Wired contexts

POS sale, purchase invoice (scans before supplier selection or during an
unfinished expiry entry are queued in order and applied when possible),
stocktake count, products list, sales returns, inventory stock/movements/
shortages/adjustments/transfers, purchase-order grouping, and dialog scope in
quick-add item, bulk public prices, label queue, PO receiving/edit, POS
alternatives, held sales, opening-balance stock-position selector, and
create-stock-position. Confirmation dialogs intentionally swallow scans via
page-scope suppression.
