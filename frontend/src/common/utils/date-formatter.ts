import type { ExpiryStatus } from '../types/domain-values'

export interface ParsedPharmacyDate {
  readonly date: Date
  readonly isMonthOnly: boolean
}

/**
 * Validates and parses pharmacy date formats:
 * - YYYY-MM-DD or YYYY/MM/DD (exact day)
 * - YYYY-MM or YYYY/MM (end of month)
 * - MM/YYYY or MM-YYYY (end of month)
 * Performs strict calendar validation (e.g. rejects Feb 30/31).
 */
export function parsePharmacyDate(input: string | null | undefined): ParsedPharmacyDate | null {
  if (!input) return null
  const trimmed = input.trim()
  if (!trimmed) return null

  // Match YYYY-MM-DD or YYYY/MM/DD
  const ymdMatch = trimmed.match(/^(\d{4})[-/](\d{1,2})[-/](\d{1,2})$/)
  if (ymdMatch) {
    const year = parseInt(ymdMatch[1], 10)
    const month = parseInt(ymdMatch[2], 10)
    const day = parseInt(ymdMatch[3], 10)
    if (month < 1 || month > 12 || day < 1 || day > 31) return null

    const date = new Date(year, month - 1, day, 23, 59, 59)
    if (date.getFullYear() !== year || date.getMonth() !== month - 1 || date.getDate() !== day) {
      return null // Rolled over invalid calendar day
    }
    return { date, isMonthOnly: false }
  }

  // Match YYYY-MM or YYYY/MM
  const ymMatch = trimmed.match(/^(\d{4})[-/](\d{1,2})$/)
  if (ymMatch) {
    const year = parseInt(ymMatch[1], 10)
    const month = parseInt(ymMatch[2], 10)
    if (month < 1 || month > 12) return null

    // Set to last day of that month at end of day
    const date = new Date(year, month, 0, 23, 59, 59)
    return { date, isMonthOnly: true }
  }

  // Match MM/YYYY or MM-YYYY
  const myMatch = trimmed.match(/^(\d{1,2})[-/](\d{4})$/)
  if (myMatch) {
    const month = parseInt(myMatch[1], 10)
    const year = parseInt(myMatch[2], 10)
    if (month < 1 || month > 12) return null

    const date = new Date(year, month, 0, 23, 59, 59)
    return { date, isMonthOnly: true }
  }

  return null
}

/**
 * Evaluates the FEFO expiry status against the current date.
 * - 'expired': Date is past or today
 * - 'near_expiry': <= 90 days (under 3 months)
 * - 'approaching': 91 to 180 days (3 to 6 months)
 * - 'safe': > 180 days (more than 6 months)
 * - 'invalid': Missing, unparseable, or invalid calendar date (Never defaults to 'safe'!)
 */
export function getExpiryStatus(
  expiryDateStr: string | null | undefined,
  referenceDate: Date = new Date()
): ExpiryStatus {
  if (!expiryDateStr) return 'invalid'

  const parsed = parsePharmacyDate(expiryDateStr)
  if (!parsed || isNaN(parsed.date.getTime())) return 'invalid'

  const diffTime = parsed.date.getTime() - referenceDate.getTime()
  const diffDays = Math.ceil(diffTime / (1000 * 60 * 60 * 24))

  if (diffDays <= 0) return 'expired'
  if (diffDays <= 90) return 'near_expiry'
  if (diffDays <= 180) return 'approaching'
  return 'safe'
}

/**
 * Calculates remaining months until expiry, or null if invalid.
 */
export function getMonthsUntilExpiry(
  expiryDateStr: string | null | undefined,
  referenceDate: Date = new Date()
): number | null {
  const parsed = parsePharmacyDate(expiryDateStr)
  if (!parsed || isNaN(parsed.date.getTime())) return null

  const yearsDiff = parsed.date.getFullYear() - referenceDate.getFullYear()
  const monthsDiff = parsed.date.getMonth() - referenceDate.getMonth()
  return yearsDiff * 12 + monthsDiff
}

/**
 * Formats a pharmacy date into short MM/YYYY.
 * Returns '—' for missing or invalid dates.
 */
export function formatExpiryDate(dateStr: string | null | undefined): string {
  if (!dateStr) return '—'

  const parsed = parsePharmacyDate(dateStr)
  if (!parsed || isNaN(parsed.date.getTime())) return '—'

  const month = String(parsed.date.getMonth() + 1).padStart(2, '0')
  const year = parsed.date.getFullYear()
  return `${month}/${year}`
}

/**
 * Formats a full date/time string into a localized Arabic string for invoices and shifts.
 */
export function formatFullDateTime(dateStr: string | Date | null | undefined, locale: string = 'ar-EG'): string {
  if (!dateStr) return '—'
  const date = typeof dateStr === 'string' ? new Date(dateStr) : dateStr
  if (isNaN(date.getTime())) return '—'

  const isDateOnly = typeof dateStr === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(dateStr)
  return new Intl.DateTimeFormat(locale, isDateOnly
    ? { dateStyle: 'medium' }
    : { dateStyle: 'medium', timeStyle: 'short' }).format(date)
}
