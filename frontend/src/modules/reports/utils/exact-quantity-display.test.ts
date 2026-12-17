import { describe, expect, it } from 'vitest'
import { formatExactQuantity, normalizeDecimalText } from './exact-quantity-display'

describe('formatExactQuantity', () => {
  it('shows improper fractions as exact mixed quantities', () => {
    expect(formatExactQuantity('103', '8')).toBe('12 7/8')
    expect(formatExactQuantity('1', '3')).toBe('1/3')
  })

  it('keeps integer results exact and rejects invalid denominators', () => {
    expect(formatExactQuantity('30', '5')).toBe('6')
    expect(formatExactQuantity('1', '0')).toBeNull()
    expect(formatExactQuantity('x', '3')).toBeNull()
  })
})

describe('normalizeDecimalText', () => {
  it('removes only insignificant decimal zeroes without floating-point conversion', () => {
    expect(normalizeDecimalText('38.2500000000000000')).toBe('38.25')
    expect(normalizeDecimalText('00012.500')).toBe('12.5')
    expect(normalizeDecimalText('-0.000')).toBe('0')
    expect(normalizeDecimalText('1/3')).toBe('1/3')
  })
})
