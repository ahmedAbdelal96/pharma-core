import { describe, expect, it } from 'vitest'
import {
  BarcodeBurstDetector,
  normalizeScannerChar,
  type ScannerKeyEvent,
} from './barcode-scanner-capture'

const key = (value: string, timeStamp: number, extra: Partial<ScannerKeyEvent> = {}): ScannerKeyEvent => ({
  key: value,
  code: /^[0-9]$/.test(value) ? `Digit${value}` : /^[a-z]$/i.test(value) ? `Key${value.toUpperCase()}` : undefined,
  shiftKey: /^[A-Z]$/.test(value),
  timeStamp,
  ...extra,
})

const burst = (detector: BarcodeBurstDetector, value: string, start = 0, interval = 10) =>
  [...value].map((char, index) => detector.feed(key(char, start + index * interval)))

describe('BarcodeBurstDetector', () => {
  it('detects a rapid burst ending in Enter and captures from the third character', () => {
    const detector = new BarcodeBurstDetector()
    const results = burst(detector, '6221234567891')
    expect(results[0].type).toBe('pass')
    expect(results[1].type).toBe('pass')
    expect(results.slice(2).every((result) => result.type === 'capture')).toBe(true)
    expect(detector.feed(key('Enter', 140))).toEqual({ type: 'scan', value: '6221234567891' })
  })

  it('detects Tab as terminator', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, 'PHARMA-1')
    expect(detector.feed(key('Tab', 100))).toEqual({ type: 'scan', value: 'PHARMA-1' })
  })

  it('never treats slow manual typing as a scan', () => {
    const detector = new BarcodeBurstDetector()
    const results = burst(detector, '62212345', 0, 140)
    expect(results.every((result) => result.type === 'pass')).toBe(true)
    expect(detector.feed(key('Enter', 1200))).toEqual({ type: 'pass' })
  })

  it('completes a no-suffix EAN burst on idle silence, no Enter needed', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, '6221234567891')
    expect(detector.idleCandidate).toBe(true)
    expect(detector.completeIdle()).toEqual({ type: 'scan', value: '6221234567891' })
    expect(detector.pending).toBe(false)
  })

  it('completes a no-suffix CODE128 burst on idle silence', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, 'PHARMA-TEST-001')
    expect(detector.completeIdle()).toEqual({ type: 'scan', value: 'PHARMA-TEST-001' })
  })

  it('suppresses a terminator arriving just after idle completion (exactly once)', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, '6221234567891') // last char at 120ms, idle fires ~220ms
    expect(detector.completeIdle().type).toBe('scan')
    expect(detector.feed(key('Enter', 210))).toEqual({ type: 'suppress' })
    // A much later manual Enter is not swallowed.
    expect(detector.feed(key('Enter', 900))).toEqual({ type: 'pass' })
  })

  it('releases a short fast burst instead of idle-scanning it', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, 'abcd')
    expect(detector.idleCandidate).toBe(false)
    expect(detector.completeIdle()).toEqual({ type: 'release', captured: 'cd' })
    expect(detector.pending).toBe(false)
  })

  it('releases when a slower manual key continues after a qualified burst', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, '6221234567891') // last char at 120ms
    // Human keeps typing 60ms later: held as possible next segment, then
    // released on idle because it never proves itself a scan.
    expect(detector.feed(key('x', 180))).toEqual({ type: 'capture' })
    expect(detector.completeIdle()).toEqual({ type: 'release', captured: '21234567891x' })
    expect(detector.pending).toBe(false)
  })

  it('does not idle-scan a burst whose average pace is manual', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, '62212345', 0, 42) // captured, but avg > idle threshold
    expect(detector.idleCandidate).toBe(false)
    expect(detector.completeIdle().type).toBe('release')
  })

  it('rejects bursts that are too short', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, '123')
    expect(detector.feed(key('Enter', 40))).toEqual({ type: 'release', captured: '3' })
  })

  it('normalizes Arabic-layout keys through physical codes', () => {
    expect(normalizeScannerChar({ key: '١', code: 'Digit1', timeStamp: 0 })).toBe('1')
    expect(normalizeScannerChar({ key: 'ش', code: 'KeyA', timeStamp: 0 })).toBe('a')
    expect(normalizeScannerChar({ key: 'ؤ', code: 'Comma', timeStamp: 0 })).toBe(',')
    expect(normalizeScannerChar({ key: '٥', timeStamp: 0 })).toBe('5')
  })

  it('ignores modified shortcuts', () => {
    const detector = new BarcodeBurstDetector()
    expect(detector.feed(key('a', 0, { ctrlKey: true }))).toEqual({ type: 'pass' })
    expect(detector.pending).toBe(false)
  })
})

describe('BarcodeBurstDetector back-to-back scans', () => {
  it('segments three no-suffix scans with tight gaps, never merging', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, '1111111111111', 0) // last 120
    burst(detector, '2222222222222', 180) // 60ms gap, before idle fires
    expect(detector.takeCompletedScans()).toEqual(['1111111111111'])
    burst(detector, '3333333333333', 360) // 60ms gap again
    expect(detector.takeCompletedScans()).toEqual(['2222222222222'])
    expect(detector.completeIdle()).toEqual({ type: 'scan', value: '3333333333333' })
  })

  it('never dedupes the same item scanned repeatedly', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, '6221234567891', 0)
    burst(detector, '6221234567891', 180)
    expect(detector.takeCompletedScans()).toEqual(['6221234567891'])
    expect(detector.completeIdle()).toEqual({ type: 'scan', value: '6221234567891' })
  })

  it('finalizes previous scan when next burst starts after idle silence', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, '1111111111111', 0)
    const first = detector.feed(key('2', 300))
    expect(first).toEqual({ type: 'scan-and-capture', values: ['1111111111111'] })
    burst(detector, '222222222222', 310)
    expect(detector.completeIdle()).toEqual({ type: 'scan', value: '2222222222222' })
  })
})
