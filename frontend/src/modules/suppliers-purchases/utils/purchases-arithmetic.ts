import {
  parseExactQuantity,
  simplifyFraction,
  isValidPositiveQuantity,
  isValidNonNegativeQuantity,
  type ExactFraction,
} from '@/modules/inventory/utils/packaging-quantity'

export {
  parseExactQuantity,
  simplifyFraction,
  isValidPositiveQuantity,
  isValidNonNegativeQuantity,
  type ExactFraction,
}

/**
 * Compares two exact rational or decimal strings.
 * Returns -1 if a < b, 0 if a == b, 1 if a > b.
 * Returns null if either string is invalid.
 */
export function compareExactQuantities(
  a: string | null | undefined,
  b: string | null | undefined
): number | null {
  const fa = parseExactQuantity(a)
  const fb = parseExactQuantity(b)
  if (!fa || !fb) return null

  const diff = fa.numerator * fb.denominator - fb.numerator * fa.denominator
  if (diff < 0n) return -1
  if (diff > 0n) return 1
  return 0
}

/**
 * Subtracts b from a: returns exact simplified fraction or integer string (a - b).
 * Returns '0' if invalid.
 */
export function subtractExactQuantities(
  a: string | null | undefined,
  b: string | null | undefined
): string {
  const fa = parseExactQuantity(a)
  const fb = parseExactQuantity(b)
  if (!fa || !fb) return '0'

  const num = fa.numerator * fb.denominator - fb.numerator * fa.denominator
  const den = fa.denominator * fb.denominator
  const res = simplifyFraction(num, den)
  if (res.denominator === 1n) return res.numerator.toString()
  return `${res.numerator}/${res.denominator}`
}

/**
 * Calculates a provisional line total estimate without floating-point binary drift.
 * Keeps precision up to 4 decimal places for unit cost.
 * Note: Server is authoritative for final document totals.
 */
export function calculateProvisionalLineTotal(
  quantityText: string | null | undefined,
  unitCost: number | string
): number {
  const fQty = parseExactQuantity(quantityText)
  if (!fQty || fQty.numerator <= 0n) return 0

  const costStr = typeof unitCost === 'number' ? unitCost.toFixed(4) : unitCost
  const fCost = parseExactQuantity(costStr)
  if (!fCost || fCost.numerator < 0n) return 0

  const num = fQty.numerator * fCost.numerator
  const den = fQty.denominator * fCost.denominator
  if (den === 0n) return 0

  // Convert to fixed 2 decimal places rounded half-up
  const centsNumerator = (num * 100n + den / 2n) / den
  return Number(centsNumerator) / 100
}

/**
 * Calculates a provisional subtotal estimate for a list of lines.
 */
export function calculateProvisionalSubtotal(
  lines: ReadonlyArray<{ readonly quantityText: string; readonly unitCost: number }>
): number {
  return lines.reduce((acc, line) => {
    return acc + calculateProvisionalLineTotal(line.quantityText, line.unitCost)
  }, 0)
}
