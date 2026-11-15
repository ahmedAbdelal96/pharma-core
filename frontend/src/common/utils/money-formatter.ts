import type { MoneyValue } from '../types/domain-values'
import { formatDecimalNumber } from './decimal-parser'

export interface FormatMoneyOptions {
  /** Locale for formatting (default 'ar-EG') */
  readonly locale?: string
  /** Whether to show the currency code instead of symbol (e.g. 'EGP' instead of 'ج.م') */
  readonly showCode?: boolean
  /** Force specific decimal places (default 2) */
  readonly decimals?: number
  /** Whether to use thousands grouping separator (default true) */
  readonly useGrouping?: boolean
}

const ARABIC_CURRENCY_SYMBOLS: Readonly<Record<string, string>> = {
  EGP: 'ج.م',
  SAR: 'ر.س',
  AED: 'د.إ',
  KWD: 'د.ك',
  USD: '$',
  EUR: '€',
}

/**
 * Formats a MoneyValue into a clean, localized string without float calculation errors.
 * Returns '—' for null or empty values.
 */
export function formatMoney(
  value: MoneyValue | number | string | null | undefined,
  currency: string = 'EGP',
  options: FormatMoneyOptions = {}
): string {
  if (value === null || value === undefined || value === '') {
    return '—'
  }

  const { locale = 'ar-EG', showCode = false, decimals = 2, useGrouping = true } = options

  let rawAmount: string | number
  let curr = currency

  if (typeof value === 'object' && 'amount' in value) {
    rawAmount = value.amount
    curr = value.currency || currency
  } else {
    rawAmount = value
  }

  const formattedAmount = formatDecimalNumber(rawAmount, {
    locale,
    decimals,
    useGrouping,
  })

  if (formattedAmount === '—') return '—'

  const upperCurr = curr.toUpperCase()
  const symbol = ARABIC_CURRENCY_SYMBOLS[upperCurr] ?? upperCurr
  const displayedCurrency = showCode ? upperCurr : symbol

  // In RTL Arabic, formatted amount followed by symbol: "125.50 ج.م"
  return `${formattedAmount} ${displayedCurrency}`
}
