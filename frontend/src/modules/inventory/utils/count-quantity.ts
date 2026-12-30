import type { StockCountUnit, StockCountUnitComponent } from '../types/inventory.types'
import {
  parseExactQuantity,
  simplifyFraction,
  type ExactFraction,
} from './packaging-quantity'

/**
 * حسابات الجرد بالوحدات الطبيعية كنصوص دقيقة (كسور BigInt) من غير float.
 * الكمية المرجعية دايمًا بالوحدة الكاملة: علبة=1، شريط=1/3، قرص=1/30.
 */

export const ZERO_FRACTION: ExactFraction = { numerator: 0n, denominator: 1n }

export function sortCountUnits(units: readonly StockCountUnit[]): StockCountUnit[] {
  return [...units].sort((a, b) => a.levelOrder - b.levelOrder)
}

export function addFractions(a: ExactFraction, b: ExactFraction): ExactFraction {
  return simplifyFraction(
    a.numerator * b.denominator + b.numerator * a.denominator,
    a.denominator * b.denominator
  )
}

export function subtractFractions(a: ExactFraction, b: ExactFraction): ExactFraction {
  return simplifyFraction(
    a.numerator * b.denominator - b.numerator * a.denominator,
    a.denominator * b.denominator
  )
}

export function fractionToText(fraction: ExactFraction): string {
  return fraction.denominator === 1n
    ? `${fraction.numerator}`
    : `${fraction.numerator}/${fraction.denominator}`
}

/** مكوّنات وحدة واحدة (مثال: 2 علبة و1 شريط و4 أقراص) -> كمية بالوحدة الكاملة */
export function componentsToReferenceQuantity(
  components: readonly StockCountUnitComponent[],
  units: readonly StockCountUnit[]
): ExactFraction | null {
  const factorByUnit = new Map(units.map((unit) => [unit.unitDefinitionId, unit.unitsPerReferenceUnit]))
  let total: ExactFraction = ZERO_FRACTION
  for (const component of components) {
    const text = component.quantityText.trim()
    if (!text) continue
    const quantity = parseExactQuantity(text)
    const factorText = factorByUnit.get(component.unitDefinitionId)
    const factor = factorText ? parseExactQuantity(factorText) : null
    if (!quantity || !factor || factor.numerator <= 0n) return null
    // reference = quantity / factor
    total = addFractions(
      total,
      simplifyFraction(
        quantity.numerator * factor.denominator,
        quantity.denominator * factor.numerator
      )
    )
  }
  return total
}

/** كمية بالوحدة الكاملة -> مكوّنات طبيعية جاهزة للتعديل في نفس السطر */
export function referenceQuantityToComponents(
  referenceQuantityText: string | null | undefined,
  units: readonly StockCountUnit[]
): StockCountUnitComponent[] {
  const sorted = sortCountUnits(units)
  const parsed = parseExactQuantity(referenceQuantityText ?? '0') ?? ZERO_FRACTION
  const negative = parsed.numerator < 0n
  let remaining: ExactFraction = {
    numerator: negative ? -parsed.numerator : parsed.numerator,
    denominator: parsed.denominator,
  }

  return sorted.map((unit, index) => {
    const factor = parseExactQuantity(unit.unitsPerReferenceUnit)
    if (!factor || factor.numerator <= 0n) {
      return { unitDefinitionId: unit.unitDefinitionId, quantityText: '0' }
    }
    const scaled = simplifyFraction(
      remaining.numerator * factor.numerator,
      remaining.denominator * factor.denominator
    )
    const isLast = index === sorted.length - 1
    if (isLast) {
      remaining = ZERO_FRACTION
      const text = fractionToText(scaled)
      return {
        unitDefinitionId: unit.unitDefinitionId,
        quantityText: negative && scaled.numerator !== 0n ? `-${text}` : text,
      }
    }
    const whole = scaled.numerator / scaled.denominator
    const usedReference = simplifyFraction(whole * factor.denominator, factor.numerator)
    remaining = subtractFractions(remaining, usedReference)
    return {
      unitDefinitionId: unit.unitDefinitionId,
      quantityText: `${negative && whole !== 0n ? '-' : ''}${whole}`,
    }
  })
}

/** عرض الكمية بالوحدات الطبيعية: "3 علبة و 2 شريط و 4 قرص" */
export function formatReferenceQuantity(
  fraction: ExactFraction,
  units: readonly StockCountUnit[]
): string {
  const sorted = sortCountUnits(units)
  if (sorted.length === 0) return fractionToText(fraction)
  if (fraction.numerator === 0n) return `0 ${sorted[0].unitNameAr}`

  const components = referenceQuantityToComponents(fractionToText(fraction), sorted)
  const parts = components
    .map((component, index) => ({ component, unit: sorted[index] }))
    .filter(({ component }) => {
      const value = parseExactQuantity(component.quantityText)
      return value !== null && value.numerator !== 0n
    })
    .map(({ component, unit }) => `${component.quantityText.replace('-', '')} ${unit.unitNameAr}`)

  const text = parts.length > 0 ? parts.join(' و ') : `0 ${sorted[0].unitNameAr}`
  return fraction.numerator < 0n ? `-${text}` : text
}

export function formatQuantityText(
  quantityText: string | null | undefined,
  units: readonly StockCountUnit[]
): string {
  const parsed = parseExactQuantity(quantityText ?? '')
  if (!parsed) return quantityText?.trim() ? quantityText.trim() : '0'
  return formatReferenceQuantity(parsed, units)
}

/** كل مكوّن لازم يكون رقم صحيح أو كسر/عشري دقيق غير سالب؛ الفاضي يعني صفر */
export function isValidCountComponentText(text: string): boolean {
  const trimmed = text.trim()
  if (!trimmed) return true
  if (trimmed.startsWith('-') || trimmed.startsWith('+')) return false
  const parsed = parseExactQuantity(trimmed)
  return parsed !== null && parsed.numerator >= 0n
}

export function isZeroComponents(
  components: readonly StockCountUnitComponent[],
  units: readonly StockCountUnit[]
): boolean {
  const total = componentsToReferenceQuantity(components, units)
  return total !== null && total.numerator === 0n
}
