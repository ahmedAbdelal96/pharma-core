export { addExact, compareExact, multiplyExact, percentageExact, subtractExact, sumExact } from '@/common/utils/exact-money'

const DECIMAL_TEXT = /^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/

export function isExactDecimalText(value: string | null | undefined): value is string {
  return typeof value === 'string' && DECIMAL_TEXT.test(value.trim())
}

function toRational(value: string): { numerator: bigint; denominator: bigint } {
  const trimmed = value.trim()
  if (!isExactDecimalText(trimmed)) throw new Error(`Invalid exact decimal text: ${value}`)
  const negative = trimmed.startsWith('-')
  const raw = trimmed.replace(/^[+-]/, '')
  const [integer, fraction = ''] = raw.split('.')
  const numerator = BigInt(`${integer || '0'}${fraction}` || '0')
  return {
    numerator: negative ? -numerator : numerator,
    denominator: 10n ** BigInt(fraction.length),
  }
}

function formatScaled(negative: boolean, digits: bigint, scale: number): string {
  const raw = digits.toString().padStart(scale + 1, '0')
  const point = raw.length - scale
  const value = scale === 0
    ? raw
    : `${raw.slice(0, point)}.${raw.slice(point)}`.replace(/\.0+$/, '').replace(/(\.\d*?)0+$/, '$1')
  return negative && value !== '0' ? `-${value}` : value
}

/**
 * Exact decimal division rounded half-up only at the requested display scale.
 * Used for a smaller return unit (for example 90 EGP / 2 strips = 45 EGP);
 * the backend remains authoritative for the posted refund.
 */
export function divideExactRounded(numeratorText: string, denominatorText: string, scale = 2): string {
  const numerator = toRational(numeratorText)
  const denominator = toRational(denominatorText)
  if (denominator.numerator === 0n) throw new Error('Division by zero exact decimal.')
  const negative = (numerator.numerator < 0n) !== (denominator.numerator < 0n)
  const scaledNumerator = (numerator.numerator < 0n ? -numerator.numerator : numerator.numerator)
    * denominator.denominator * 10n ** BigInt(scale)
  const scaledDenominator = numerator.denominator
    * (denominator.numerator < 0n ? -denominator.numerator : denominator.numerator)
  let result = scaledNumerator / scaledDenominator
  const remainder = scaledNumerator % scaledDenominator
  if (remainder * 2n >= scaledDenominator) result += 1n
  return formatScaled(negative, result, scale)
}

/** amount * (numeratorFactor / denominatorFactor), exact until final scale. */
export function ratioExactRounded(
  amountText: string,
  numeratorFactorText: string,
  denominatorFactorText: string,
  scale = 2,
): string {
  const amount = toRational(amountText)
  const numeratorFactor = toRational(numeratorFactorText)
  const denominatorFactor = toRational(denominatorFactorText)
  if (denominatorFactor.numerator === 0n) throw new Error('Division by zero exact decimal.')
  const negative = ((amount.numerator < 0n) !== (numeratorFactor.numerator < 0n))
    !== (denominatorFactor.numerator < 0n)
  const abs = (value: bigint) => (value < 0n ? -value : value)
  const scaledNumerator = abs(amount.numerator) * abs(numeratorFactor.numerator)
    * denominatorFactor.denominator * 10n ** BigInt(scale)
  const scaledDenominator = amount.denominator * numeratorFactor.denominator
    * abs(denominatorFactor.numerator)
  let result = scaledNumerator / scaledDenominator
  const remainder = scaledNumerator % scaledDenominator
  if (remainder * 2n >= scaledDenominator) result += 1n
  return formatScaled(negative, result, scale)
}

export function absoluteExact(value: string): string {
  const trimmed = value.trim()
  return trimmed.startsWith('-') ? trimmed.slice(1) : trimmed.replace(/^\+/, '')
}
