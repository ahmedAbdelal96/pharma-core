import { describe, expect, it } from 'vitest'
import { cumulativePackagingFactors, dividePackagingFactors, multiplyPackagingFactors } from './packaging-decimal'

describe('packaging decimal arithmetic', () => {
  it('builds the total tablet count from the adjacent package counts', () => {
    const factors = cumulativePackagingFactors(['1', '3', '10'])
    expect(factors).toEqual(['1', '3', '30'])
  })

  it('keeps finite decimal conversions exact without floating point', () => {
    expect(multiplyPackagingFactors('2.5', '4')).toBe('10')
    expect(dividePackagingFactors('30', '3')).toBe('10')
    expect(dividePackagingFactors('27', '2.5')).toBe('10.8')
  })

  it('does not round a repeating conversion into a decimal', () => {
    expect(dividePackagingFactors('1', '3')).toBeNull()
  })
})

import { deriveUnitPriceText, manualPriceDiffersFromDerived } from './packaging-decimal'

describe('derived smaller-unit public prices', () => {
  it('derives strip and tablet prices from a 100 EGP 3-strip / 30-tablet box', () => {
    expect(deriveUnitPriceText('100', '3')).toBe('33.3333')
    expect(deriveUnitPriceText('100', '30')).toBe('3.3333')
    expect(deriveUnitPriceText('100', '2')).toBe('50')
    expect(deriveUnitPriceText('100', '1')).toBe('100')
  })
  it('flags a manual price that differs from the derived one', () => {
    expect(manualPriceDiffersFromDerived('40', '100', '3')).toBe(true)
    expect(manualPriceDiffersFromDerived('33.3333', '100', '3')).toBe(false)
    expect(manualPriceDiffersFromDerived('', '100', '3')).toBe(false)
  })
})
