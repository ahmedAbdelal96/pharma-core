import { describe, expect, it } from 'vitest'
import { formatExactQuantity } from './exact-quantity-display'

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
