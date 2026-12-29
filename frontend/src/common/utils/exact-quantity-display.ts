import { formatDecimalDisplay } from './decimal-parser'

/** Formats an exact rational as a readable mixed number without rounding. */
export function formatExactQuantity(numeratorText: string, denominatorText: string): string | null {
  try {
    const numerator = BigInt(numeratorText)
    const denominator = BigInt(denominatorText)
    if (denominator <= 0n) return null
    const whole = numerator / denominator
    const remainder = numerator % denominator
    if (remainder === 0n) return whole.toString()
    if (whole === 0n) return `${remainder}/${denominator}`
    return `${whole} ${remainder}/${denominator}`
  } catch { return null }
}

export function normalizeDecimalText(value: string): string {
  if (!/^-?\d+(?:\.\d+)?$/.test(value)) return value
  return formatDecimalDisplay(value, false)
}
