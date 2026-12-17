import { describe, expect, it } from 'vitest'
import { currencyAxisTicks } from './currency-axis-ticks'

describe('currencyAxisTicks', () => {
  it('formats currency ticks using exact decimal integer arithmetic', () => {
    expect(currencyAxisTicks('100.0000')).toEqual(['100', '75', '50', '25', '0'])
    expect(currencyAxisTicks('1.0000')).toEqual(['1', '0.75', '0.5', '0.25', '0'])
  })

  it('rounds chart labels to the nearest piastre without floating point', () => {
    expect(currencyAxisTicks('0.0199')).toEqual(['0.02', '0.02', '0.01', '0.01', '0'])
    expect(currencyAxisTicks(undefined)).toEqual(['—', '—', '—', '—', '0'])
  })
})
