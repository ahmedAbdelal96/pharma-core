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
 * Uses string-based exact arithmetic to avoid JavaScript floating point errors.
 */
export function formatDecimalNumber(
  value: DecimalString | number | null | undefined,
  options: {
    locale?: string
    decimals?: number
    useGrouping?: boolean
  } = {}
): string {
  if (value === null || value === undefined || value === '') {
    return '—'
  }

  const { decimals = 2, useGrouping = true } = options
  const strVal = typeof value === 'number' ? String(value) : normalizeDecimalInput(String(value))

  if (!isValidDecimal(strVal)) {
    return '—'
  }

  let isNegative = strVal.startsWith('-')
  const raw = isNegative ? strVal.slice(1) : strVal

  // Split into integer and fractional parts
  const dotIndex = raw.indexOf('.')
  let intPart = dotIndex >= 0 ? raw.slice(0, dotIndex) : raw
  let fracPart = dotIndex >= 0 ? raw.slice(dotIndex + 1) : ''

  // Normalize integer part: strip leading zeros unless it's just '0'
  intPart = intPart.replace(/^0+(?=\d)/, '')
  if (intPart === '') intPart = '0'

  if (decimals === 0) {
    if (fracPart.length > 0 && Number(fracPart[0]) >= 5) {
      intPart = addOneToString(intPart)
    }
    fracPart = ''
  } else if (fracPart.length < decimals) {
    fracPart = fracPart.padEnd(decimals, '0')
  } else if (fracPart.length > decimals) {
    const nextDigit = Number(fracPart[decimals])
    fracPart = fracPart.slice(0, decimals)
    if (nextDigit >= 5) {
      const roundedFrac = addOneToString(fracPart)
      if (roundedFrac.length > decimals) {
        intPart = addOneToString(intPart)
        fracPart = '0'.repeat(decimals)
      } else {
        fracPart = roundedFrac.padStart(decimals, '0')
      }
    }
  }

  // Prevent negative zero e.g. "-0.00"
  if (intPart === '0' && (!fracPart || /^0+$/.test(fracPart))) {
    isNegative = false
  }

  // Format integer with grouping
  const formattedInt = useGrouping
    ? intPart.replace(/\B(?=(\d{3})+(?!\d))/g, ',')
    : intPart

  const result = decimals > 0 ? `${formattedInt}.${fracPart}` : formattedInt
  return isNegative ? `-${result}` : result
}

/** Formats a decimal for display with at most three fractional digits.
 * Uses exact string rounding and leaves non-decimal values (IDs, dates, fractions) untouched.
 */
export function formatDecimalDisplay(value: string | number | null | undefined, useGrouping = true): string {
  if (value === null || value === undefined || value === '') return '—'
  const normalized = typeof value === 'number' ? String(value) : normalizeDecimalInput(value)
  if (!isValidDecimal(normalized)) return String(value)
  const formatted = formatDecimalNumber(normalized, { decimals: 3, useGrouping })
  if (formatted === '—') return formatted
  const [whole = formatted, fraction = ''] = formatted.split('.')
  const trimmedFraction = fraction.replace(/0+$/, '')
  return trimmedFraction ? `${whole}.${trimmedFraction}` : whole
}

function addOneToString(numStr: string): string {
  const digits = numStr.split('').map(Number)
  let carry = 1
  for (let i = digits.length - 1; i >= 0; i--) {
    const sum = digits[i] + carry
    digits[i] = sum % 10
    carry = Math.floor(sum / 10)
    if (carry === 0) break
  }
  if (carry > 0) {
    digits.unshift(carry)
  }
  return digits.join('')
}
