import {
  useGlobalBarcodeScanner,
  type GlobalBarcodeScannerOptions,
} from '@/common/hooks/use-global-barcode-scanner'

export type { GlobalBarcodeScannerOptions }

/**
 * Drop-in hidden scanner capture for any screen that reads a product by
 * barcode. The screen only supplies `onScan`; burst detection, field
 * restoration, modal priority, and scan queueing are shared.
 *
 * ```tsx
 * <GlobalBarcodeScannerCapture onScan={(barcode) => addScannedItem(barcode)} />
 * ```
 */
export function GlobalBarcodeScannerCapture(props: GlobalBarcodeScannerOptions) {
  useGlobalBarcodeScanner(props)
  return null
}
