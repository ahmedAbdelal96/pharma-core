import type { DecimalString } from '../types/domain-values'

const EASTERN_ARABIC_DIGITS: Readonly<Record<string, string>> = {
  '٠': '0', '١': '1', '٢': '2', '٣': '3', '٤': '4',
  '٥': '5', '٦': '6', '٧': '7', '٨': '8', '٩': '9',
}

/**
 * Normalizes numbers typed with Eastern Arabic digits (٠-٩) or Arabic comma separators
 * into a standard Western decimal string ("1234.50").
 */
export function normalizeDecimalInput(input: string): string {
  if (!input) return ''

  let converted = ''
  for (const char of input.trim()) {
    if (EASTERN_ARABIC_DIGITS[char]) {
      converted += EASTERN_ARABIC_DIGITS[char]
    } else {
      converted += char
    }
  }

  // Remove Arabic/standard thousands separators
  converted = converted.replace(/[٬,]/g, '')

  // Handle Arabic decimal separator (٫)
  if (converted.includes('٫')) {
    converted = converted.replace(/٫/g, '.')
  }

  return converted
}

/**
 * Validates whether the string is a valid positive or negative decimal number.
 */
export function isValidDecimal(input: string): boolean {
  const normalized = normalizeDecimalInput(input)
  if (!normalized) return false
  return /^-?\d+(\.\d+)?$/.test(normalized)
}

/**
 * Parses and returns a clean DecimalString, or null if invalid.
 */
export function parseDecimalInput(input: string): DecimalString | null {
  const normalized = normalizeDecimalInput(input)
  if (!isValidDecimal(normalized)) return null
  return normalized
}

/**
 * Formats a decimal string or number with standard thousands separators and fixed decimal places.
 */
export function formatDecimalNumber(
  value: DecimalString | number,
  options: {
    locale?: string
    decimals?: number
    useGrouping?: boolean
  } = {}
): string {
  const { locale = 'ar-EG', decimals = 2, useGrouping = true } = options
  const numeric = typeof value === 'number' ? value : parseFloat(value)

  if (isNaN(numeric)) return '—'

  return new Intl.NumberFormat(locale, {
    minimumFractionDigits: decimals,
    maximumFractionDigits: decimals,
    useGrouping,
  }).format(numeric)
}
