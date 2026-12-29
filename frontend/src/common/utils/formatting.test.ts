import { describe, expect, it } from 'vitest'
import { formatDecimalDisplay, formatDecimalNumber, normalizeDecimalInput, parseDecimalInput } from './decimal-parser'
import { formatMoney } from './money-formatter'
import { calculatePackQuantity, formatPackQuantity } from './quantity-formatter'
import { formatExpiryDate, formatFullDateTime, getExpiryStatus, parsePharmacyDate } from './date-formatter'

describe('Formatting & Domain Utilities', () => {
  describe('decimal-parser', () => {
    it('normalizes Eastern Arabic digits to standard decimals', () => {
      expect(normalizeDecimalInput('١٢٥٫٥٠')).toBe('125.50')
      expect(normalizeDecimalInput('١٬٢٥٠٫٧٥')).toBe('1250.75')
    })

    it('parses valid decimals and rejects invalid strings', () => {
      expect(parseDecimalInput('125.50')).toBe('125.50')
      expect(parseDecimalInput('abc')).toBeNull()
      expect(parseDecimalInput('')).toBeNull()
    })

    it('formats decimal numbers with thousands grouping without float drift', () => {
      const res = formatDecimalNumber(1500.5, { decimals: 2 })
      expect(res).toBe('1,500.50')

      // Large precise decimal without float inaccuracy
      const large = formatDecimalNumber('123456789.987', { decimals: 2 })
      expect(large).toBe('123,456,789.99')
    })

    it('formats negative numbers correctly and avoids negative zero', () => {
      expect(formatDecimalNumber(-150.75, { decimals: 2 })).toBe('-150.75')
      expect(formatDecimalNumber('-0.00', { decimals: 2 })).toBe('0.00')
      expect(formatDecimalNumber(0, { decimals: 2 })).toBe('0.00')
    })

    it('limits displayed decimal values to three places without changing source values', () => {
      expect(formatDecimalDisplay('123.12349')).toBe('123.123')
      expect(formatDecimalDisplay('123.1236')).toBe('123.124')
      expect(formatDecimalDisplay('5.0000')).toBe('5')
      expect(formatDecimalDisplay('0.0004')).toBe('0')
      expect(formatDecimalDisplay('1/3')).toBe('1/3')
      expect(formatDecimalDisplay('2026-12-27')).toBe('2026-12-27')
    })
  })

  describe('money-formatter', () => {
    it('formats EGP money values correctly with Arabic currency symbol', () => {
      const formatted = formatMoney('125.50', 'EGP')
      expect(formatted).toBe('125.50 ج.م')
    })

    it('handles negative monetary values correctly', () => {
      const formatted = formatMoney('-45.00', 'EGP')
      expect(formatted).toBe('-45.00 ج.م')
    })

    it('distinguishes zero from null/undefined', () => {
      expect(formatMoney(0)).toBe('0.00 ج.م')
      expect(formatMoney('0')).toBe('0.00 ج.م')
      expect(formatMoney(null)).toBe('—')
      expect(formatMoney(undefined)).toBe('—')
      expect(formatMoney('')).toBe('—')
    })
  })

  describe('quantity-formatter', () => {
    it('breaks down total units into boxes and strips correctly', () => {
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

    it('handles zero or invalid unitsPerBox safely without division by zero', () => {
      const pack = calculatePackQuantity(5, 0)
      expect(pack.boxes).toBe(5)
      expect(pack.looseUnits).toBe(0)
    })
  })

  describe('date-formatter', () => {
    it('formats timestamps with date, hour, and minute only', () => {
      const formatted = formatFullDateTime('2026-10-13T21:57:40.770Z')
      expect(formatted).not.toMatch(/:\d{2}:\d{2}/)
      expect(formatFullDateTime('2029-05-01')).not.toContain(':')
    })

    it('formats expiry date as MM/YYYY', () => {
      expect(formatExpiryDate('2027-08-31')).toBe('08/2027')
      expect(formatExpiryDate('2026-05')).toBe('05/2026')
      expect(formatExpiryDate('invalid-date')).toBe('—')
      expect(formatExpiryDate(null)).toBe('—')
    })

    it('rejects invalid calendar dates strictly', () => {
      expect(parsePharmacyDate('2026-02-31')).toBeNull()
      expect(parsePharmacyDate('2026-13-01')).toBeNull()
      expect(getExpiryStatus('2026-02-31')).toBe('invalid')
      expect(getExpiryStatus('')).toBe('invalid')
      expect(getExpiryStatus(null)).toBe('invalid')
    })

    it('identifies expired dates correctly', () => {
      const pastDate = '2024-01-01'
      const refDate = new Date('2026-11-15')
      expect(getExpiryStatus(pastDate, refDate)).toBe('expired')
    })

    it('identifies near expiry and approaching dates correctly', () => {
      const refDate = new Date('2026-11-15')
      // 30 days away -> near_expiry
      expect(getExpiryStatus('2026-12-15', refDate)).toBe('near_expiry')
      // 120 days away -> approaching
      expect(getExpiryStatus('2027-03-15', refDate)).toBe('approaching')
    })

    it('identifies safe future dates correctly', () => {
      const futureDate = '2028-12-31'
      const refDate = new Date('2026-11-15')
      expect(getExpiryStatus(futureDate, refDate)).toBe('safe')
    })
  })
})
