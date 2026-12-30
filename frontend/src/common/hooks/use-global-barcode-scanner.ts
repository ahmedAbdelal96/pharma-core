import { useEffect, useRef } from 'react'
import {
  BarcodeBurstDetector,
  type BarcodeBurstOptions,
} from '@/common/utils/barcode-scanner-capture'

export interface GlobalBarcodeScannerOptions extends BarcodeBurstOptions {
  /** Called once per confirmed scan, in scan order. May be async; scans queue. */
  readonly onScan: (barcode: string) => void | boolean | Promise<void | boolean>
  readonly enabled?: boolean
  /**
   * `page` (default): ignore scans while any modal dialog is open, so a scan
   * never adds an item behind a confirmation/alternatives/held-invoice dialog.
   * `dialog`: this capture belongs to the open dialog itself (e.g. quick-add
   * item) and only handles scans whose target is inside that dialog.
   */
  readonly scope?: 'page' | 'dialog'
  /** Receives handler errors; the queue keeps processing later scans. */
  readonly onError?: (error: unknown, barcode: string) => void
}

interface FieldSnapshot {
  readonly element: HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement
  readonly value: string
  readonly selectionStart: number | null
  readonly selectionEnd: number | null
  readonly clearOnScan: boolean
}

// Only the most recently mounted enabled capture handles scans. This prevents
// duplicate handling when a page and a nested search component both mount one.
const captureStack: symbol[] = []

const IGNORED_INPUT_TYPES = new Set([
  'password', 'file', 'checkbox', 'radio', 'range', 'color',
  'button', 'submit', 'reset', 'image', 'hidden',
])

function snapshotField(target: EventTarget | null): FieldSnapshot | null {
  if (target instanceof HTMLSelectElement) {
    return { element: target, value: target.value, selectionStart: null, selectionEnd: null, clearOnScan: false }
  }
  if (target instanceof HTMLTextAreaElement) {
    return {
      element: target,
      value: target.value,
      selectionStart: target.selectionStart,
      selectionEnd: target.selectionEnd,
      clearOnScan: target.dataset.barcodeScanClear === 'true',
    }
  }
  if (target instanceof HTMLInputElement && !IGNORED_INPUT_TYPES.has(target.type)) {
    let selectionStart: number | null = null
    let selectionEnd: number | null = null
    try {
      selectionStart = target.selectionStart
      selectionEnd = target.selectionEnd
    } catch {
      // Some input types (date/number in some browsers) expose no selection.
    }
    return {
      element: target,
      value: target.value,
      selectionStart,
      selectionEnd,
      clearOnScan: target.dataset.barcodeScanClear === 'true',
    }
  }
  return null
}

function setFieldValue(snapshot: FieldSnapshot, value: string): void {
  const { element } = snapshot
  if (element instanceof HTMLSelectElement) {
    element.value = value
    element.dispatchEvent(new Event('change', { bubbles: true }))
    return
  }
  const prototype = element instanceof HTMLTextAreaElement
    ? HTMLTextAreaElement.prototype
    : HTMLInputElement.prototype
  const setter = Object.getOwnPropertyDescriptor(prototype, 'value')?.set
  if (setter) setter.call(element, value)
  else element.value = value
  element.dispatchEvent(new Event('input', { bubbles: true }))
}

function restoreField(snapshot: FieldSnapshot | null): void {
  if (!snapshot) return
  setFieldValue(snapshot, snapshot.clearOnScan ? '' : snapshot.value)
  if (snapshot.selectionStart !== null && !(snapshot.element instanceof HTMLSelectElement)) {
    try {
      const position = snapshot.clearOnScan ? 0 : snapshot.selectionStart
      snapshot.element.setSelectionRange(position, snapshot.clearOnScan ? 0 : snapshot.selectionEnd ?? position)
    } catch {
      // Selection is best-effort for input types that do not support it.
    }
  }
}

function replayCaptured(snapshot: FieldSnapshot | null, captured: string): void {
  if (!snapshot || !captured) return
  const { element } = snapshot
  if (element instanceof HTMLSelectElement) {
    restoreField(snapshot)
    return
  }
  let start = element.value.length
  try {
    start = element.selectionStart ?? start
  } catch {
    // Keep appending at the end.
  }
  const next = element.value.slice(0, start) + captured + element.value.slice(start)
  setFieldValue(snapshot, next)
  try {
    element.setSelectionRange(start + captured.length, start + captured.length)
  } catch {
    // Selection is best-effort.
  }
}

function openDialog(): Element | null {
  return document.querySelector('[role="dialog"][aria-modal="true"], [role="alertdialog"][aria-modal="true"]')
}

/**
 * Hidden reusable barcode-scanner capture for any product-reading screen.
 *
 * The employee never has to click the combobox first: while the screen is
 * open, a keyboard-wedge scan is captured from body, buttons, selects, or
 * editable fields (quantity/price/discount/customer/...), the focused field
 * is restored untouched, and `onScan` receives the barcode exactly once.
 * No Enter/Tab suffix configuration is required on the reader: a rapid burst
 * followed by a short idle silence completes by itself, while Enter/Tab (when
 * the reader does send one) completes immediately and is never double-counted.
 * Slow manual typing is never treated as a scan.
 *
 * Usage — a screen only passes its own handler:
 * ```tsx
 * useGlobalBarcodeScanner({ onScan: (barcode) => addScannedItem(barcode) })
 * // or the component form:
 * <GlobalBarcodeScannerCapture onScan={addScannedItem} />
 * ```
 * Mark a visible scanner/search input with `data-barcode-scan-clear="true"`
 * so a confirmed scan clears it instead of restoring the partial query.
 */
export function useGlobalBarcodeScanner(options: GlobalBarcodeScannerOptions): void {
  const optionsRef = useRef(options)
  optionsRef.current = options
  const enabled = options.enabled ?? true

  useEffect(() => {
    if (!enabled) return
    const id = Symbol('barcode-scanner-capture')
    captureStack.push(id)
    const detector = new BarcodeBurstDetector(optionsRef.current)
    let snapshot: FieldSnapshot | null = null
    let burstTarget: EventTarget | null = null
    let flushTimer: number | undefined
    let queue: Promise<void> = Promise.resolve()
    let disposed = false

    const clearTimer = () => {
      if (flushTimer !== undefined) window.clearTimeout(flushTimer)
      flushTimer = undefined
    }

    const scheduleFlush = () => {
      clearTimer()
      if (detector.idleCandidate || detector.hasHeldSegment) {
        // No-suffix completion: short silence after a qualified burst is the
        // end of the scan. Enter/Tab arriving first completes immediately
        // and clears this timer; arriving just after is suppressed once.
        flushTimer = window.setTimeout(() => {
          flushTimer = undefined
          const result = detector.completeIdle()
          if (result.type === 'scan') {
            restoreField(snapshot)
            snapshot = null
            burstTarget = null
            enqueue(result.value)
          } else if (result.type === 'suppress') {
        // Suffix of a scan that already completed on idle silence.
        event.preventDefault()
        event.stopPropagation()
      } else if (result.type === 'release') {
            replayCaptured(snapshot, result.captured)
            snapshot = null
            burstTarget = null
          } else {
            snapshot = null
            burstTarget = null
          }
        }, detector.idleTimeoutMs)
        return
      }
      flushTimer = window.setTimeout(() => {
        const captured = detector.flush()
        if (captured) replayCaptured(snapshot, captured)
        snapshot = null
        burstTarget = null
      }, 180)
    }

    const enqueue = (barcode: string) => {
      queue = queue.then(async () => {
        if (disposed) return
        try {
          await optionsRef.current.onScan(barcode)
        } catch (error) {
          optionsRef.current.onError?.(error, barcode)
        }
      })
    }

    const handleKeyDown = (event: KeyboardEvent) => {
      if (captureStack[captureStack.length - 1] !== id) return
      const scope = optionsRef.current.scope ?? 'page'
      const dialog = openDialog()
      if (scope === 'page' && dialog) return
      if (scope === 'dialog' && (!dialog || !(event.target instanceof Node) || !dialog.contains(event.target))) return
      if (event.target instanceof HTMLInputElement && IGNORED_INPUT_TYPES.has(event.target.type)) return
      if (event.target instanceof HTMLElement && event.target.isContentEditable) return

      const wasPending = detector.pending
      if (!wasPending) {
        snapshot = snapshotField(event.target)
        burstTarget = event.target
      } else if (burstTarget !== event.target) {
        for (const value of detector.takeCompletedScans()) enqueue(value)
        const captured = detector.flush()
        if (captured) replayCaptured(snapshot, captured)
        snapshot = snapshotField(event.target)
        burstTarget = event.target
      }

      const result = detector.feed(event)
      if (result.type === 'capture') {
        event.preventDefault()
        event.stopPropagation()
        // A held previous box may have just been finalized by this segment
        // proving itself; deliver it now, keep capturing the current box.
        const completed = detector.takeCompletedScans()
        if (completed.length) {
          restoreField(snapshot)
          for (const value of completed) enqueue(value)
        }
        scheduleFlush()
      } else if (result.type === 'scan-and-capture') {
        event.preventDefault()
        event.stopPropagation()
        restoreField(snapshot)
        for (const value of result.values) enqueue(value)
        scheduleFlush()
      } else if (result.type === 'scan') {
        event.preventDefault()
        event.stopPropagation()
        clearTimer()
        restoreField(snapshot)
        snapshot = null
        burstTarget = null
        for (const value of result.values ?? [result.value]) enqueue(value)
      } else if (result.type === 'suppress') {
        // Suffix of a scan that already completed on idle silence.
        event.preventDefault()
        event.stopPropagation()
      } else if (result.type === 'release') {
        replayCaptured(snapshot, result.captured)
        snapshot = null
        burstTarget = null
        clearTimer()
        // The current key itself is manual input: let it through. If it is a
        // printable character it starts a possible new burst, so re-snapshot.
        if (event.key.length === 1) {
          snapshot = snapshotField(event.target)
          burstTarget = event.target
          detector.feed(event)
          scheduleFlush()
        }
      } else if (detector.pending) {
        scheduleFlush()
      } else {
        clearTimer()
        snapshot = null
        burstTarget = null
      }
    }

    window.addEventListener('keydown', handleKeyDown, true)
    return () => {
      disposed = true
      clearTimer()
      window.removeEventListener('keydown', handleKeyDown, true)
      const index = captureStack.indexOf(id)
      if (index >= 0) captureStack.splice(index, 1)
    }
  }, [enabled])
}
