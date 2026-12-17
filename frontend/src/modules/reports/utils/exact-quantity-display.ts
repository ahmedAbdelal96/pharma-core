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
  } catch {
    return null
  }
}

/** Removes insignificant decimal zeroes without rounding or numeric conversion. */
export function normalizeDecimalText(value: string): string {
  if (!/^-?\d+(?:\.\d+)?$/.test(value)) return value
  const negative = value.startsWith('-')
  const [wholeText = '0', fractionText = ''] = (negative ? value.slice(1) : value).split('.')
  const whole = wholeText.replace(/^0+(?=\d)/, '')
  const fraction = fractionText.replace(/0+$/, '')
  const normalized = `${negative ? '-' : ''}${whole}${fraction ? `.${fraction}` : ''}`
  return normalized === '-0' ? '0' : normalized
}
