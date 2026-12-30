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

  it('releases captured characters when a fast burst has no terminator', () => {
    const detector = new BarcodeBurstDetector()
    burst(detector, 'abcd')
    expect(detector.flush()).toBe('cd')
    expect(detector.pending).toBe(false)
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
