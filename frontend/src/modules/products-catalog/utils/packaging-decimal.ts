type DecimalParts = { coefficient: bigint; scale: number }

function parseDecimal(text: string): DecimalParts | null {
  const match = /^(\d+)(?:\.(\d+))?$/.exec(text.trim())
  if (!match) return null
  const fraction = match[2] ?? ''
  return normalize({ coefficient: BigInt(`${match[1]}${fraction}`), scale: fraction.length })
}

function normalize(value: DecimalParts): DecimalParts {
  let { coefficient, scale } = value
  while (scale > 0 && coefficient % 10n === 0n) {
    coefficient /= 10n
    scale -= 1
  }
  return { coefficient, scale }
}

function formatDecimal(value: DecimalParts): string {
  const normalized = normalize(value)
  const digits = normalized.coefficient.toString()
  if (normalized.scale === 0) return digits
  const padded = digits.padStart(normalized.scale + 1, '0')
  const split = padded.length - normalized.scale
  return `${padded.slice(0, split)}.${padded.slice(split)}`
}

export function multiplyPackagingFactors(leftText: string, rightText: string): string | null {
  const left = parseDecimal(leftText)
  const right = parseDecimal(rightText)
  if (!left || !right || left.coefficient <= 0n || right.coefficient <= 0n) return null
  const result = normalize({ coefficient: left.coefficient * right.coefficient, scale: left.scale + right.scale })
  if (result.scale > 18 || result.coefficient.toString().length > 28) return null
  return formatDecimal(result)
}

export function dividePackagingFactors(numeratorText: string, denominatorText: string): string | null {
  const numerator = parseDecimal(numeratorText)
  const denominator = parseDecimal(denominatorText)
  if (!numerator || !denominator || numerator.coefficient <= 0n || denominator.coefficient <= 0n) return null

  let top = numerator.coefficient * 10n ** BigInt(denominator.scale)
  let bottom = denominator.coefficient * 10n ** BigInt(numerator.scale)
  const gcd = greatestCommonDivisor(top, bottom)
  top /= gcd
  bottom /= gcd

  let twos = 0
  let fives = 0
  while (bottom % 2n === 0n) { bottom /= 2n; twos += 1 }
  while (bottom % 5n === 0n) { bottom /= 5n; fives += 1 }
  if (bottom !== 1n) return null

  const scale = Math.max(twos, fives)
  if (scale > 18) return null
  top *= 2n ** BigInt(scale - twos) * 5n ** BigInt(scale - fives)
  if (top.toString().length > 28) return null
  return formatDecimal({ coefficient: top, scale })
}

export function cumulativePackagingFactors(directCounts: string[]): string[] | null {
  const cumulative = ['1']
  for (const count of directCounts.slice(1)) {
    const next = multiplyPackagingFactors(cumulative[cumulative.length - 1], count)
    if (!next) return null
    cumulative.push(next)
  }
  return cumulative
}

function greatestCommonDivisor(left: bigint, right: bigint): bigint {
  let a = left
  let b = right
  while (b !== 0n) [a, b] = [b, a % b]
  return a
}
