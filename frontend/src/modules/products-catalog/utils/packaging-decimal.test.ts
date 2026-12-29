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
