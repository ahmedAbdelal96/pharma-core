/**
 * Shared keyboard-wedge barcode scanner detection.
 *
 * A scanner behaves like a very fast keyboard and usually sends Enter (or Tab)
 * after the code. Manual typing is much slower, so a burst is only treated as
 * a scan when several characters arrive rapidly and a terminator follows.
 * The first two characters are allowed through (they are indistinguishable
 * from manual typing); from the third rapid character the hook captures the
 * rest and restores the focused field if a scan is confirmed, or replays the
 * captured characters if the burst turns out to be manual typing.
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
  | { readonly type: 'scan'; readonly value: string }
  | { readonly type: 'release'; readonly captured: string }

export interface BarcodeBurstOptions {
  readonly minLength?: number
  readonly maxLength?: number
  /** Slowest allowed gap between two scanner characters. */
  readonly maxIntervalMs?: number
  /** Slowest allowed average gap across the whole burst. */
  readonly maxAverageIntervalMs?: number
  /** Slowest allowed gap between the last character and Enter/Tab. */
  readonly maxTerminatorDelayMs?: number
}

const DEFAULTS: Required<BarcodeBurstOptions> = {
  minLength: 4,
  maxLength: 80,
  maxIntervalMs: 70,
  maxAverageIntervalMs: 45,
  maxTerminatorDelayMs: 120,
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

  constructor(options: BarcodeBurstOptions = {}) {
    this.options = { ...DEFAULTS, ...options }
  }

  get pending(): boolean {
    return this.chars.length > 0
  }

  get hasCaptured(): boolean {
    return this.capturedFrom < this.chars.length
  }

  reset(): void {
    this.chars = []
    this.times = []
    this.capturedFrom = Number.POSITIVE_INFINITY
  }

  /** Ends a burst that never received a terminator, returning captured text to replay. */
  flush(): string {
    const captured = this.hasCaptured ? this.chars.slice(this.capturedFrom).join('') : ''
    this.reset()
    return captured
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
    if (lastTime !== undefined && event.timeStamp - lastTime > this.options.maxIntervalMs) {
      const captured = this.flush()
      this.start(char, event.timeStamp)
      return captured ? { type: 'release', captured } : { type: 'pass' }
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

    if (this.chars.length >= 3 && this.averageInterval() <= this.options.maxAverageIntervalMs) {
      if (this.capturedFrom === Number.POSITIVE_INFINITY) {
        this.capturedFrom = this.chars.length - 1
      }
      return { type: 'capture' }
    }
    return { type: 'pass' }
  }

  private start(char: string, timeStamp: number): void {
    this.chars = [char]
    this.times = [timeStamp]
    this.capturedFrom = Number.POSITIVE_INFINITY
  }

  private averageInterval(): number {
    if (this.times.length < 2) return 0
    return (this.times[this.times.length - 1] - this.times[0]) / (this.times.length - 1)
  }

  private feedTerminator(timeStamp: number): ScannerFeedResult {
    const lastTime = this.times[this.times.length - 1]
    const isScan = this.chars.length >= this.options.minLength
      && lastTime !== undefined
      && timeStamp - lastTime <= this.options.maxTerminatorDelayMs
      && this.averageInterval() <= this.options.maxAverageIntervalMs
    if (isScan) {
      const value = this.chars.join('')
      this.reset()
      return { type: 'scan', value }
    }
    if (this.hasCaptured) return { type: 'release', captured: this.flush() }
    this.reset()
    return { type: 'pass' }
  }
}
