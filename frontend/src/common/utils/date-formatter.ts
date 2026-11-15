import type { ExpiryStatus } from '../types/domain-values'

/**
 * Evaluates the FEFO expiry status against the current date.
 * - 'expired': Date is past or today
 * - 'near_expiry': <= 90 days (under 3 months)
 * - 'approaching': 91 to 180 days (3 to 6 months)
 * - 'safe': > 180 days (more than 6 months)
 */
export function getExpiryStatus(expiryDateStr: string, referenceDate: Date = new Date()): ExpiryStatus {
  if (!expiryDateStr) return 'safe'

  const expiry = parsePharmacyDate(expiryDateStr)
  if (!expiry || isNaN(expiry.getTime())) return 'safe'

  // If date was given as YYYY-MM, consider it valid until end of that month
  const targetDate = new Date(expiry.getFullYear(), expiry.getMonth() + 1, 0, 23, 59, 59)
  const diffTime = targetDate.getTime() - referenceDate.getTime()
  const diffDays = Math.ceil(diffTime / (1000 * 60 * 60 * 24))

  if (diffDays <= 0) return 'expired'
  if (diffDays <= 90) return 'near_expiry'
  if (diffDays <= 180) return 'approaching'
  return 'safe'
}

/**
 * Calculates remaining months until expiry.
 */
export function getMonthsUntilExpiry(expiryDateStr: string, referenceDate: Date = new Date()): number {
  const expiry = parsePharmacyDate(expiryDateStr)
  if (!expiry || isNaN(expiry.getTime())) return 0

  const yearsDiff = expiry.getFullYear() - referenceDate.getFullYear()
  const monthsDiff = expiry.getMonth() - referenceDate.getMonth()
  return yearsDiff * 12 + monthsDiff
}

/**
 * Formats a pharmacy date into short MM/YYYY or Arabic readable format.
 * Examples:
 * - "2026-08-31" -> "08/2026"
 * - "2026-08" -> "08/2026"
 */
export function formatExpiryDate(dateStr: string): string {
  if (!dateStr) return '—'

  const date = parsePharmacyDate(dateStr)
  if (!date || isNaN(date.getTime())) return dateStr

  const month = String(date.getMonth() + 1).padStart(2, '0')
  const year = date.getFullYear()
  return `${month}/${year}`
}

/**
 * Formats a full date/time string into a localized Arabic string for invoices and shifts.
 */
export function formatFullDateTime(dateStr: string | Date, locale: string = 'ar-EG'): string {
  if (!dateStr) return '—'
  const date = typeof dateStr === 'string' ? new Date(dateStr) : dateStr
  if (isNaN(date.getTime())) return '—'

  return new Intl.DateTimeFormat(locale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(date)
}

/**
 * Helper to parse various pharmacy date formats (YYYY-MM-DD, YYYY-MM, MM/YYYY).
 */
function parsePharmacyDate(input: string): Date | null {
  if (!input) return null
  const trimmed = input.trim()

  // Match YYYY-MM-DD or YYYY/MM/DD
  if (/^\d{4}[-/]\d{1,2}[-/]\d{1,2}$/.test(trimmed)) {
    const parts = trimmed.split(/[-/]/)
    return new Date(parseInt(parts[0], 10), parseInt(parts[1], 10) - 1, parseInt(parts[2], 10))
  }

  // Match YYYY-MM or YYYY/MM
  if (/^\d{4}[-/]\d{1,2}$/.test(trimmed)) {
    const parts = trimmed.split(/[-/]/)
    return new Date(parseInt(parts[0], 10), parseInt(parts[1], 10) - 1, 1)
  }

  // Match MM/YYYY or MM-YYYY
  if (/^\d{1,2}[-/]\d{4}$/.test(trimmed)) {
    const parts = trimmed.split(/[-/]/)
    return new Date(parseInt(parts[1], 10), parseInt(parts[0], 10) - 1, 1)
  }

  const parsed = new Date(trimmed)
  return isNaN(parsed.getTime()) ? null : parsed
}
