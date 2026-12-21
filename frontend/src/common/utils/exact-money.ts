function split(value: string): { negative: boolean; digits: bigint; scale: number } {
  const normalized = value.trim().replace(/,/g, '')
  const negative = normalized.startsWith('-')
  const raw = negative ? normalized.slice(1) : normalized
  const [integer, fraction = ''] = raw.split('.')
  return { negative, digits: BigInt(`${integer || '0'}${fraction}` || '0'), scale: fraction.length }
}

function format(negative: boolean, digits: bigint, scale: number): string {
  const raw = digits.toString().padStart(scale + 1, '0')
  const point = raw.length - scale
  const value = scale === 0 ? raw : `${raw.slice(0, point)}.${raw.slice(point)}`.replace(/\.0+$/, '').replace(/(\.\d*?)0+$/, '$1')
  return negative && value !== '0' ? `-${value}` : value
}

export function addExact(left: string, right: string): string {
  const a = split(left)
  const b = split(right)
  const scale = Math.max(a.scale, b.scale)
  const aDigits = (a.negative ? -a.digits : a.digits) * 10n ** BigInt(scale - a.scale)
  const bDigits = (b.negative ? -b.digits : b.digits) * 10n ** BigInt(scale - b.scale)
  const total = aDigits + bDigits
  return format(total < 0n, total < 0n ? -total : total, scale)
}

export function subtractExact(left: string, right: string): string {
  const trimmed = right.trim()
  const b = trimmed.startsWith('-') ? trimmed.slice(1) : `-${trimmed}`
  return addExact(left, b)
}

export function compareExact(left: string, right: string): number {
  const diff = subtractExact(left, right)
  if (diff === '0' || diff === '-0') return 0
  return diff.startsWith('-') ? -1 : 1
}

export function multiplyExact(left: string, right: string): string {
  const a = split(left)
  const b = split(right)
  const digits = a.digits * b.digits
  return format(a.negative !== b.negative, digits, a.scale + b.scale)
}

export function percentageExact(amount: string, percentage: string): string {
  const base = split(amount)
  const rate = split(percentage)
  if (base.negative || rate.negative) throw new Error('Percentage calculation requires non-negative values.')
  const numerator = base.digits * rate.digits * 10_000n
  const denominator = 100n * 10n ** BigInt(base.scale + rate.scale)
  let result = numerator / denominator
  const remainder = numerator % denominator
  if (remainder * 2n >= denominator) result += 1n
  return format(false, result, 4)
}

export function sumExact(values: readonly string[]): string {
  return values.reduce(addExact, '0')
}
