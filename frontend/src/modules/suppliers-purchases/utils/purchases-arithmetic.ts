import {
  parseExactQuantity,
  simplifyFraction,
  isValidPositiveQuantity,
  isValidNonNegativeQuantity,
  type ExactFraction,
} from '@/modules/inventory'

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

/* ------------------------------------------------------------------ */
/* Exact decimal-text money math for the fast purchase flow.           */
/* No JavaScript floating point anywhere below: values are decimal     */
/* strings, arithmetic is BigInt rational, and only the payable line   */
/* total rounds (half-up) to the piaster, exactly like the server.     */
/* ------------------------------------------------------------------ */

import { addExact, compareExact, multiplyExact, subtractExact } from '@/common/utils/exact-money'
import { formatDecimalNumber, isValidDecimal, normalizeDecimalInput } from '@/common/utils/decimal-parser'

export { addExact, compareExact, subtractExact }

export function isValidMoneyText(text: string | null | undefined, { allowZero = false }: { allowZero?: boolean } = {}): boolean {
  if (!text?.trim()) return false
  const normalized = normalizeDecimalInput(text)
  if (!isValidDecimal(normalized) || normalized.startsWith('-')) return false
  return allowZero || /[1-9]/.test(normalized)
}

export function isValidDiscountPercentText(text: string | null | undefined): boolean {
  if (!isValidMoneyText(text, { allowZero: true })) return false
  return compareExact(normalizeDecimalInput(text!), '100') <= 0
}

/** Net unit cost = publicPrice x (100 - discountPercent) / 100. Exact text, e.g. 100 @ 20% -> "80". */
export function netUnitPriceText(publicPrice: string, discountPercent: string): string | null {
  if (!isValidMoneyText(publicPrice, { allowZero: true }) || !isValidDiscountPercentText(discountPercent)) return null
  const keptPercent = subtractExact('100', normalizeDecimalInput(discountPercent))
  const product = multiplyExact(normalizeDecimalInput(publicPrice), keptPercent)
  return divideDecimalTextBy100(product)
}

function divideDecimalTextBy100(text: string): string {
  const negative = text.startsWith('-')
  const raw = negative ? text.slice(1) : text
  const [integer, fraction = ''] = raw.split('.')
  const digits = `${integer}${fraction}`.replace(/^0+(?=\d)/, '')
  const scale = fraction.length + 2
  const padded = digits.padStart(scale + 1, '0')
  const split = padded.length - scale
  const value = `${padded.slice(0, split)}.${padded.slice(split)}`.replace(/\.0+$/, '').replace(/(\.\d*?)0+$/, '$1')
  return negative && value !== '0' ? `-${value}` : value
}

/** Payable line total = paid quantity x net unit price, rounded half-up to the piaster. Bonus quantity is never payable. */
export function payableLineTotalText(quantityText: string, publicPrice: string, discountPercent: string): string | null {
  const net = netUnitPriceText(publicPrice, discountPercent)
  const quantity = parseExactQuantity(quantityText)
  if (net === null || !quantity || quantity.numerator <= 0n) return null
  const netFraction = parseExactQuantity(net)
  if (!netFraction) return null
  const numerator = quantity.numerator * netFraction.numerator
  const denominator = quantity.denominator * netFraction.denominator
  const piasters = (numerator * 100n * 2n + denominator) / (denominator * 2n)
  return formatDecimalNumber(`${piasters / 100n}.${String(piasters % 100n).padStart(2, '0')}`, { decimals: 2, useGrouping: false })
}

/** Value of the paid quantity at public price (for the invoice overview / gross profit). */
export function publicLineTotalText(quantityText: string, publicPrice: string): string | null {
  return payableLineTotalText(quantityText, publicPrice, '0')
}

export interface PurchaseTotals {
  publicTotal: string
  payableTotal: string
  /** publicTotal - payableTotal: the discount that becomes gross profit when sold at public price. */
  discountTotal: string
}

export function purchaseTotalsText(lines: readonly { quantityText: string; publicPrice: string; discountPercent: string }[]): PurchaseTotals {
  let publicTotal = '0'
  let payableTotal = '0'
  for (const line of lines) {
    publicTotal = addExact(publicTotal, publicLineTotalText(line.quantityText, line.publicPrice) ?? '0')
    payableTotal = addExact(payableTotal, payableLineTotalText(line.quantityText, line.publicPrice, line.discountPercent) ?? '0')
  }
  const money = (value: string) => formatDecimalNumber(value, { decimals: 2, useGrouping: false })
  return { publicTotal: money(publicTotal), payableTotal: money(payableTotal), discountTotal: money(subtractExact(publicTotal, payableTotal)) }
}

/** Supplier balance after this invoice = balance before + payable - paid now. */
export function supplierBalanceAfterText(balanceBefore: string, payableTotal: string, paidAmount: string): string {
  return subtractExact(addExact(balanceBefore || '0', payableTotal || '0'), paidAmount || '0')
}

/** True when a set (non-null) supplier limit would be exceeded by the balance after. */
export function exceedsPayableLimit(balanceAfter: string, maxPayableLimit: string | null | undefined): boolean {
  if (!maxPayableLimit?.trim() || !isValidDecimal(normalizeDecimalInput(maxPayableLimit))) return false
  return compareExact(balanceAfter, normalizeDecimalInput(maxPayableLimit)) > 0
}

/** Smaller-unit price from the base-unit price / units-per-base, exact rational rounded half-up to 4 places. */
export function dividePriceText(priceText: string, factorText: string): string | null {
  const price = parseExactQuantity(priceText)
  const factor = parseExactQuantity(factorText)
  if (!price || !factor || price.numerator <= 0n || factor.numerator <= 0n) return null
  const numerator = price.numerator * factor.denominator
  const denominator = price.denominator * factor.numerator
  const scaled = numerator * 10_000n
  let rounded = scaled / denominator
  if ((scaled % denominator) * 2n >= denominator) rounded += 1n
  const text = `${rounded / 10_000n}.${String(rounded % 10_000n).padStart(4, '0')}`
  return text.replace(/\.0+$/, '').replace(/(\.\d*?)0+$/, '$1')
}
