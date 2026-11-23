import type { PackagingSnapshot } from '@/modules/products-catalog'

export interface ExactFraction {
  numerator: bigint
  denominator: bigint
}

function gcd(a: bigint, b: bigint): bigint {
  let x = a < 0n ? -a : a
  let y = b < 0n ? -b : b
  while (y !== 0n) {
    const t = y
    y = x % y
    x = t
  }
  return x
}

export function simplifyFraction(n: bigint, d: bigint): ExactFraction {
  if (d === 0n) throw new Error('Division by zero in ExactFraction')
  if (d < 0n) {
    n = -n
    d = -d
  }
  const g = gcd(n, d)
  return { numerator: n / g, denominator: d / g }
}

export function parseExactQuantity(text: string | null | undefined): ExactFraction | null {
  if (!text) return null
  const trimmed = text.trim()
  if (!trimmed) return null

  // Format: "n/d" e.g. "2/3" or "-1/3"
  if (trimmed.includes('/')) {
    const parts = trimmed.split('/')
    if (parts.length !== 2) return null
    try {
      const n = BigInt(parts[0].trim())
      const d = BigInt(parts[1].trim())
      return simplifyFraction(n, d)
    } catch {
      return null
    }
  }

  // Format: decimal e.g. "0.333" or integer "5"
  const isNegative = trimmed.startsWith('-')
  const clean = isNegative ? trimmed.slice(1) : trimmed

  const dotIndex = clean.indexOf('.')
  if (dotIndex === -1) {
    try {
      const n = BigInt(clean)
      return { numerator: isNegative ? -n : n, denominator: 1n }
    } catch {
      return null
    }
  }

  const intPart = clean.slice(0, dotIndex)
  const fracPart = clean.slice(dotIndex + 1)
  const denom = 10n ** BigInt(fracPart.length)
  try {
    const totalN = BigInt(intPart || '0') * denom + BigInt(fracPart || '0')
    return simplifyFraction(isNegative ? -totalN : totalN, denom)
  } catch {
    return null
  }
}

/**
 * Validates that quantity text is a valid exact decimal or rational string,
 * strictly positive (> 0), not exceeding maximum decimal scale (18 places).
 * Does not use floating-point Number parsing.
 */
export function isValidPositiveQuantity(text: string | null | undefined): boolean {
  if (!text) return false
  const trimmed = text.trim()
  if (!trimmed) return false

  const dotIndex = trimmed.indexOf('.')
  if (dotIndex !== -1) {
    const decimals = trimmed.slice(dotIndex + 1)
    if (decimals.length > 18) return false
  }

  const fraction = parseExactQuantity(trimmed)
  if (!fraction) return false
  return fraction.numerator > 0n && fraction.denominator > 0n
}

/**
 * Validates that quantity text is a valid exact decimal or rational string,
 * non-negative (>= 0), not exceeding maximum decimal scale (18 places).
 * Does not use floating-point Number parsing.
 */
export function isValidNonNegativeQuantity(text: string | null | undefined): boolean {
  if (!text) return false
  const trimmed = text.trim()
  if (!trimmed) return false

  const dotIndex = trimmed.indexOf('.')
  if (dotIndex !== -1) {
    const decimals = trimmed.slice(dotIndex + 1)
    if (decimals.length > 18) return false
  }

  const fraction = parseExactQuantity(trimmed)
  if (!fraction) return false
  return fraction.numerator >= 0n && fraction.denominator > 0n
}

export function decomposePackaging(
  quantityText: string | null | undefined,
  packaging: PackagingSnapshot | null | undefined
): string | null {
  const fraction = parseExactQuantity(quantityText)
  if (!fraction) return null

  const isNeg = fraction.numerator < 0n
  let remainingN = isNeg ? -fraction.numerator : fraction.numerator
  let remainingD = fraction.denominator

  if (remainingN === 0n) {
    const refUnit = packaging?.levels?.[0]?.unit?.nameAr ?? 'علبة'
    return `0 ${refUnit}`
  }

  if (!packaging?.levels || packaging.levels.length === 0) {
    return fraction.denominator === 1n
      ? `${fraction.numerator}`
      : `${fraction.numerator}/${fraction.denominator}`
  }

  // Sort levels by levelOrder
  const sortedLevels = [...packaging.levels].sort((a, b) => a.levelOrder - b.levelOrder)

  const parts: string[] = []

  for (const level of sortedLevels) {
    const factorFraction = parseExactQuantity(level.unitsPerReferenceUnit)
    if (!factorFraction) continue

    // quantity in this unit = remaining * factor
    // = (remainingN / remainingD) * (factorFraction.numerator / factorFraction.denominator)
    const scaledN = remainingN * factorFraction.numerator
    const scaledD = remainingD * factorFraction.denominator
    const whole = scaledN / scaledD

    if (whole > 0n) {
      parts.push(`${whole} ${level.unit.nameAr}`)
      // Subtract whole units from remaining:
      // subtracted = whole / factor
      // = (whole * factorFraction.denominator) / factorFraction.numerator
      const subN = whole * factorFraction.denominator
      const subD = factorFraction.numerator
      // remaining = remaining - sub
      const nextN = remainingN * subD - subN * remainingD
      const nextD = remainingD * subD
      const simplified = simplifyFraction(nextN, nextD)
      remainingN = simplified.numerator
      remainingD = simplified.denominator
    }

    if (remainingN === 0n) break
  }

  if (remainingN > 0n) {
    const smallestLevel = sortedLevels[sortedLevels.length - 1]
    const factorFraction = parseExactQuantity(smallestLevel.unitsPerReferenceUnit)
    if (factorFraction) {
      const scaledN = remainingN * factorFraction.numerator
      const scaledD = remainingD * factorFraction.denominator
      const simplified = simplifyFraction(scaledN, scaledD)
      parts.push(`${simplified.numerator}/${simplified.denominator} ${smallestLevel.unit.nameAr}`)
    } else {
      parts.push(`${remainingN}/${remainingD} من الوحدة المرجعية`)
    }
  }

  if (parts.length === 0) {
    return `0 ${sortedLevels[0]?.unit?.nameAr ?? 'علبة'}`
  }

  const result = parts.join(' و ')
  return isNeg ? `-${result}` : result
}

export function formatPharmacyQuantity({
  quantity,
  quantityDisplay,
  exactNumerator,
  exactDenominator,
  packaging,
  unitName,
}: {
  readonly quantity?: string | null
  readonly quantityDisplay?: string | null
  readonly exactNumerator?: string | null
  readonly exactDenominator?: string | null
  readonly packaging?: PackagingSnapshot | null
  readonly unitName?: string | null
}): string | null {
  if (quantityDisplay) return quantityDisplay
  if (quantity === null || quantity === undefined) return null

  // If exact numerator/denominator provided, prefer exact fraction
  let rawText = quantity
  if (exactNumerator && exactDenominator && exactDenominator !== '1') {
    rawText = `${exactNumerator}/${exactDenominator}`
  }

  if (packaging) {
    const decomposed = decomposePackaging(rawText, packaging)
    if (decomposed) return decomposed
  }

  return unitName ? `${rawText} ${unitName}` : rawText
}
