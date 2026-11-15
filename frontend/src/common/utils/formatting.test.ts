import { describe, expect, it } from 'vitest'
import { formatDecimalNumber, normalizeDecimalInput, parseDecimalInput } from './decimal-parser'
import { formatMoney } from './money-formatter'
import { calculatePackQuantity, formatPackQuantity } from './quantity-formatter'
import { formatExpiryDate, getExpiryStatus } from './date-formatter'

describe('Formatting & Domain Utilities', () => {
  describe('decimal-parser', () => {
    it('normalizes Eastern Arabic digits to standard decimals', () => {
      expect(normalizeDecimalInput('١٢٥٫٥٠')).toBe('125.50')
      expect(normalizeDecimalInput('١٬٢٥٠٫٧٥')).toBe('1250.75')
    })

    it('parses valid decimals and rejects invalid strings', () => {
      expect(parseDecimalInput('125.50')).toBe('125.50')
      expect(parseDecimalInput('abc')).toBeNull()
    })

    it('formats decimal numbers with thousands grouping', () => {
      const res = formatDecimalNumber(1500.5, { locale: 'en-US', decimals: 2 })
      expect(res).toBe('1,500.50')
    })
  })

  describe('money-formatter', () => {
    it('formats EGP money values correctly with Arabic currency symbol', () => {
      const formatted = formatMoney('125.50', 'EGP', { locale: 'en-US' })
      expect(formatted).toBe('125.50 ج.م')
    })

    it('handles null or empty values with an em-dash', () => {
      expect(formatMoney(null)).toBe('—')
      expect(formatMoney(undefined)).toBe('—')
    })
  })

  describe('quantity-formatter', () => {
    it('breaks down total units into boxes and strips correctly', () => {
      // 10 units with 3 units/box = 3 boxes and 1 strip
      const pack = calculatePackQuantity(10, 3)
      expect(pack.boxes).toBe(3)
      expect(pack.looseUnits).toBe(1)
      expect(formatPackQuantity(pack)).toBe('3 علبة و 1 شريط')
    })

    it('formats pure box quantities cleanly', () => {
      const pack = calculatePackQuantity(9, 3)
      expect(formatPackQuantity(pack)).toBe('3 علبة')
    })

    it('formats zero units correctly', () => {
      const pack = calculatePackQuantity(0, 3)
      expect(formatPackQuantity(pack)).toBe('0 علبة')
    })
  })

  describe('date-formatter', () => {
    it('formats expiry date as MM/YYYY', () => {
      expect(formatExpiryDate('2027-08-31')).toBe('08/2027')
      expect(formatExpiryDate('2026-05')).toBe('05/2026')
    })

    it('identifies expired dates correctly', () => {
      const pastDate = '2024-01-01'
      const refDate = new Date('2026-11-15')
      expect(getExpiryStatus(pastDate, refDate)).toBe('expired')
    })

    it('identifies safe future dates correctly', () => {
      const futureDate = '2028-12-31'
      const refDate = new Date('2026-11-15')
      expect(getExpiryStatus(futureDate, refDate)).toBe('safe')
    })
  })
})
