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
- **Manual typing is never stolen.** A scan is a rapid burst (average
  inter-key ≤ 45 ms by default, ≥ 4 chars) ending in **Enter or Tab**. Slow
  typing passes through untouched. The first two burst characters may briefly
  enter the focused field; on a confirmed scan the field's original
  value/selection is restored exactly. A fast burst with no terminator is
  replayed into the focused field after a short flush delay — nothing typed
  is lost.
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
- **Scanner configuration:** the physical scanner must send an Enter or Tab
  suffix after the code (keyboard-wedge mode). A scanner with no suffix is
  treated as fast typing and replayed, not scanned. Verify on the real
  scanner in field acceptance (Settings → scanner test works from anywhere
  on that screen).

## Wired contexts

POS sale, purchase invoice (scans before supplier selection or during an
unfinished expiry entry are queued in order and applied when possible),
stocktake count, products list, sales returns, inventory stock/movements/
shortages/adjustments/transfers, purchase-order grouping, and dialog scope in
quick-add item, bulk public prices, label queue, PO receiving/edit, POS
alternatives, held sales, opening-balance stock-position selector, and
create-stock-position. Confirmation dialogs intentionally swallow scans via
page-scope suppression.
