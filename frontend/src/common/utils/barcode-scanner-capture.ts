/**
 * Shared keyboard-wedge barcode scanner detection.
 *
 * A scanner behaves like a very fast keyboard. It may send Enter/Tab after
 * the code, but PharmaCore must also work with no suffix at all: a rapid,
 * sufficiently long burst followed by a short idle silence completes the
 * scan by itself. Manual typing is much slower. The first two characters are
 * allowed through (they are indistinguishable from manual typing); from the
 * third rapid character the hook captures the rest and restores the focused
 * field if a scan is confirmed, or replays the captured characters if the
 * burst turns out to be manual typing.
 */

export interface ScannerKeyEvent {
  readonly key: string
  readonly code?: string
  readonly timeStamp: number
  readonly shiftKey?: boolean
  readonly ctrlKey?: boolean
  readonly altKey?: boolean
  readonly metaKey?: boolean
  readonly isComposing?: boolean
  readonly repeat?: boolean
}

export type ScannerFeedResult =
  | { readonly type: 'pass' }
  | { readonly type: 'capture' }
  | { readonly type: 'scan'; readonly value: string; readonly values?: readonly string[] }
  /** Previous scan(s) finalized; current key already starts the next burst. */
  | { readonly type: 'scan-and-capture'; readonly values: readonly string[] }
  | { readonly type: 'release'; readonly captured: string }
  /** A terminator that belongs to an already idle-completed scan. */
  | { readonly type: 'suppress' }

export interface BarcodeBurstOptions {
  readonly minLength?: number
  readonly maxLength?: number
  /** Slowest allowed gap between two scanner characters. */
  readonly maxIntervalMs?: number
  /** Slowest allowed average gap across the whole burst. */
  readonly maxAverageIntervalMs?: number
  /** Slowest allowed gap between the last character and Enter/Tab. */
  readonly maxTerminatorDelayMs?: number
  /** Silence after a qualified burst that completes a no-suffix scan. */
  readonly idleTimeoutMs?: number
  /** Minimum length for idle completion (stricter than terminator scans). */
  readonly minIdleLength?: number
  /** Slowest allowed average gap for idle completion. */
  readonly maxIdleAverageIntervalMs?: number
  /** Slowest allowed single gap inside an idle-completed burst. */
  readonly maxIdleIntervalMs?: number
  /**
   * Gap after a qualified burst that starts a possible next segment: either
   * the next box scanned back-to-back, or a human continuing to type. The
   * previous burst is held until the next segment proves itself a scan
   * (then both finalize, in order) or fails to (then all is released).
   */
  readonly segmentGapMs?: number
  /** Enter/Tab arriving within this window after the last char of an
   * idle-completed scan is that scan's suffix and is swallowed once. */
  readonly terminatorGraceMs?: number
}

const DEFAULTS: Required<BarcodeBurstOptions> = {
  minLength: 4,
  maxLength: 80,
  maxIntervalMs: 70,
  maxAverageIntervalMs: 45,
  maxTerminatorDelayMs: 120,
  idleTimeoutMs: 80,
  minIdleLength: 6,
  maxIdleAverageIntervalMs: 35,
  maxIdleIntervalMs: 60,
  segmentGapMs: 50,
  terminatorGraceMs: 220,
}

const ARABIC_INDIC_DIGITS: Record<string, string> = {
  '٠': '0', '١': '1', '٢': '2', '٣': '3', '٤': '4',
  '٥': '5', '٦': '6', '٧': '7', '٨': '8', '٩': '9',
  '۰': '0', '۱': '1', '۲': '2', '۳': '3', '۴': '4',
  '۵': '5', '۶': '6', '۷': '7', '۸': '8', '۹': '9',
}

const CODE_SYMBOLS: Record<string, readonly [string, string]> = {
  Minus: ['-', '_'],
  Equal: ['=', '+'],
  BracketLeft: ['[', '{'],
  BracketRight: [']', '}'],
  Backslash: ['\\', '|'],
  Semicolon: [';', ':'],
  Quote: ["'", '"'],
  Comma: [',', '<'],
  Period: ['.', '>'],
  Slash: ['/', '?'],
  Backquote: ['`', '~'],
}

const SHIFT_DIGITS = ')!@#$%^&*('

/**
 * Normalizes one key to the ASCII character a barcode contains, regardless of
 * whether the workstation keyboard layout is Arabic or English. Physical key
 * codes win over the layout-dependent `key` value.
 */
export function normalizeScannerChar(event: ScannerKeyEvent): string | null {
  if (event.ctrlKey || event.altKey || event.metaKey || event.isComposing) return null
  const code = event.code ?? ''
  const digit = /^Digit([0-9])$/.exec(code) ?? /^Numpad([0-9])$/.exec(code)
  if (digit) {
    const value = Number(digit[1])
    return event.shiftKey && code.startsWith('Digit') ? SHIFT_DIGITS[value] : digit[1]
  }
  const letter = /^Key([A-Z])$/.exec(code)
  if (letter) return event.shiftKey ? letter[1] : letter[1].toLowerCase()
  const symbol = CODE_SYMBOLS[code]
  if (symbol) return event.shiftKey ? symbol[1] : symbol[0]
  if (event.key.length === 1) {
    return ARABIC_INDIC_DIGITS[event.key] ?? event.key
  }
  return null
}

export function isScannerTerminator(event: ScannerKeyEvent): boolean {
  return (event.key === 'Enter' || event.key === 'Tab')
    && !event.ctrlKey && !event.altKey && !event.metaKey && !event.isComposing
}

export class BarcodeBurstDetector {
  private readonly options: Required<BarcodeBurstOptions>
  private chars: string[] = []
  private times: number[] = []
  private capturedFrom = Number.POSITIVE_INFINITY
  private suppressTerminatorUntil = Number.NEGATIVE_INFINITY
  private held: { chars: string[]; times: number[]; capturedFrom: number } | null = null
  private completed: string[] = []

  constructor(options: BarcodeBurstOptions = {}) {
    this.options = { ...DEFAULTS, ...options }
  }

  get pending(): boolean {
    return this.chars.length > 0 || this.held !== null
  }

  get hasCaptured(): boolean {
    return this.capturedFrom < this.chars.length || this.held !== null
  }

  /** True while a previous burst waits on the next segment proving itself. */
  get hasHeldSegment(): boolean {
    return this.held !== null
  }

  /** Scans finalized while a later segment is still being captured. */
  takeCompletedScans(): string[] {
    const values = this.completed
    this.completed = []
    return values
  }

  /** Idle silence (ms) after which the current burst completes by itself. */
  get idleTimeoutMs(): number {
    return this.options.idleTimeoutMs
  }

  /**
   * True when the current burst is scanner-like enough to complete on idle
   * silence alone: long enough, fast on average, and with no slow gap.
   * Stricter than the terminator path so fast manual typing that merely
   * pauses is far less likely to be stolen.
   */
  get idleCandidate(): boolean {
    if (this.chars.length < Math.max(this.options.minLength, this.options.minIdleLength)) return false
    if (this.averageInterval() > this.options.maxIdleAverageIntervalMs) return false
    for (let i = 1; i < this.times.length; i++) {
      if (this.times[i] - this.times[i - 1] > this.options.maxIdleIntervalMs) return false
    }
    return true
  }

  reset(): void {
    this.chars = []
    this.times = []
    this.capturedFrom = Number.POSITIVE_INFINITY
    this.held = null
  }

  private capturedText(): string {
    const heldText = this.held ? this.held.chars.slice(this.held.capturedFrom).join('') : ''
    const currentText = this.capturedFrom < this.chars.length
      ? this.chars.slice(this.capturedFrom).join('')
      : ''
    return heldText + currentText
  }

  /** Ends a burst that never received a terminator, returning captured text to replay. */
  flush(): string {
    const captured = this.capturedText()
    this.reset()
    return captured
  }

  /**
   * Called by the hook after `idleTimeoutMs` of silence. A qualified burst
   * completes as a scan with no Enter/Tab suffix; anything else is released
   * for replay into the focused field. Exactly-once: a terminator arriving
   * shortly afterwards is suppressed via `feedTerminator`.
   */
  completeIdle(): ScannerFeedResult {
    if (this.held && this.idleCandidate) {
      // Back-to-back boxes: held previous scan + current scan, in order.
      const values = [this.held.chars.join(''), this.chars.join('')]
      const lastTime = this.times[this.times.length - 1]
      this.reset()
      this.suppressTerminatorUntil = lastTime + this.options.terminatorGraceMs
      return { type: 'scan', value: values[values.length - 1], values }
    }
    if (!this.held && this.idleCandidate) {
      const value = this.chars.join('')
      const lastTime = this.times[this.times.length - 1]
      this.reset()
      this.suppressTerminatorUntil = lastTime + this.options.terminatorGraceMs
      return { type: 'scan', value }
    }
    // Held burst whose next segment never proved itself a scan was manual
    // continuation: release everything, steal nothing.
    if (this.hasCaptured) return { type: 'release', captured: this.flush() }
    this.reset()
    return { type: 'pass' }
  }

  feed(event: ScannerKeyEvent): ScannerFeedResult {
    if (isScannerTerminator(event)) return this.feedTerminator(event.timeStamp)

    const char = normalizeScannerChar(event)
    if (char === null || event.repeat) {
      // Navigation/editing keys end any suspected burst; replay what was held.
      if (this.hasCaptured && event.key !== 'Shift') {
        return { type: 'release', captured: this.flush() }
      }
      if (event.key !== 'Shift') this.reset()
      return { type: 'pass' }
    }

    const lastTime = this.times[this.times.length - 1]
    const gap = lastTime === undefined ? 0 : event.timeStamp - lastTime
    if (lastTime !== undefined && gap > this.options.segmentGapMs) {
      if (this.held && this.idleCandidate) {
        // Third box already: finalize held + current, start the next segment.
        const values = [this.held.chars.join(''), this.chars.join('')]
        this.held = null
        this.start(char, event.timeStamp, true)
        return { type: 'scan-and-capture', values }
      }
      if (this.held) {
        // Next segment failed to prove itself: manual continuation.
        return { type: 'release', captured: this.flush() }
      }
      if (this.idleCandidate && gap >= this.options.idleTimeoutMs) {
        // Idle silence already elapsed before the timer ran: finalize now.
        const values = [this.chars.join('')]
        this.start(char, event.timeStamp, true)
        return { type: 'scan-and-capture', values }
      }
      if (this.idleCandidate) {
        // Possible next box (or manual continuation): hold the qualified
        // burst and capture the next segment until it proves itself.
        this.held = { chars: this.chars, times: this.times, capturedFrom: this.capturedFrom }
        this.start(char, event.timeStamp, true)
        return { type: 'capture' }
      }
      if (gap > this.options.maxIntervalMs) {
        const captured = this.flush()
        this.start(char, event.timeStamp)
        return captured ? { type: 'release', captured } : { type: 'pass' }
      }
    }

    if (this.chars.length === 0) {
      this.start(char, event.timeStamp)
      return { type: 'pass' }
    }

    if (this.chars.length >= this.options.maxLength) {
      const captured = this.flush()
      this.start(char, event.timeStamp)
      return captured ? { type: 'release', captured } : { type: 'pass' }
    }

    this.chars.push(char)
    this.times.push(event.timeStamp)

    if (this.held && this.idleCandidate) {
      // Next segment proved itself a scan: finalize the held previous box
      // immediately (hook drains it), keep capturing the current one.
      this.completed.push(this.held.chars.join(''))
      this.held = null
      return { type: 'capture' }
    }
    if (this.held) return { type: 'capture' }
    if (this.chars.length >= 3 && this.averageInterval() <= this.options.maxAverageIntervalMs) {
      if (this.capturedFrom === Number.POSITIVE_INFINITY) {
        this.capturedFrom = this.chars.length - 1
      }
      return { type: 'capture' }
    }
    return { type: 'pass' }
  }

  private start(char: string, timeStamp: number, captured = false): void {
    this.suppressTerminatorUntil = Number.NEGATIVE_INFINITY
    this.chars = [char]
    this.times = [timeStamp]
    this.capturedFrom = captured ? 0 : Number.POSITIVE_INFINITY
  }

  private averageInterval(): number {
    if (this.times.length < 2) return 0
    return (this.times[this.times.length - 1] - this.times[0]) / (this.times.length - 1)
  }

  private feedTerminator(timeStamp: number): ScannerFeedResult {
    if (this.chars.length === 0 && timeStamp <= this.suppressTerminatorUntil) {
      this.suppressTerminatorUntil = Number.NEGATIVE_INFINITY
      return { type: 'suppress' }
    }
    const lastTime = this.times[this.times.length - 1]
    const isScan = this.chars.length >= this.options.minLength
      && lastTime !== undefined
      && timeStamp - lastTime <= this.options.maxTerminatorDelayMs
      && this.averageInterval() <= this.options.maxAverageIntervalMs
    if (isScan) {
      if (this.held) {
        const values = [this.held.chars.join(''), this.chars.join('')]
        this.reset()
        return { type: 'scan', value: values[values.length - 1], values }
      }
      const value = this.chars.join('')
      this.reset()
      return { type: 'scan', value }
    }
    if (this.hasCaptured) return { type: 'release', captured: this.flush() }
    this.reset()
    return { type: 'pass' }
  }
}
