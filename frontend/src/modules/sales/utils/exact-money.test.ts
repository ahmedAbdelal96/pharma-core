import { describe, expect, it } from 'vitest'
import { addExact, compareExact, divideExactRounded, multiplyExact, percentageExact, ratioExactRounded, subtractExact, sumExact } from './exact-money'

describe('POS exact display arithmetic', () => {
  it('keeps decimal additions and multiplication out of binary floating point', () => {
    expect(addExact('0.1', '0.2')).toBe('0.3')
    expect(multiplyExact('3', '0.1')).toBe('0.3')
    expect(sumExact(['0.1', '0.2', '0.3'])).toBe('0.6')
  })

  it('subtracts and compares exact decimals without floating point inaccuracies', () => {
    expect(subtractExact('100', '75.25')).toBe('24.75')
    expect(subtractExact('50.5', '50.5')).toBe('0')
    expect(compareExact('100', '75.25')).toBe(1)
    expect(compareExact('50', '50')).toBe(0)
    expect(compareExact('20', '50')).toBe(-1)
  })

  it('preserves large valid decimal text without rounding', () => {
    expect(multiplyExact('100000000000000000000.125', '3')).toBe('300000000000000000000.375')
  })

  it('divides a paid box into smaller return units exactly', () => {
    expect(divideExactRounded('90', '2')).toBe('45')
    expect(divideExactRounded('100', '3')).toBe('33.33')
    expect(ratioExactRounded('90', '1', '2')).toBe('45')
  })

  it('calculates percentage discounts with an explicit four-place half-up policy', () => {
    expect(percentageExact('100', '7.5')).toBe('7.5')
    expect(percentageExact('0.0001', '50')).toBe('0.0001')
    expect(percentageExact('999999999999.99', '12.5')).toBe('124999999999.9988')
  })
})
