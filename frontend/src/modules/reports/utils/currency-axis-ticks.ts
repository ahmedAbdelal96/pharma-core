const digits = new Intl.NumberFormat('ar-EG-u-nu-latn', { maximumFractionDigits: 0 })

/** Builds readable 0/25/50/75/100% currency ticks without converting money to JS floating point. */
export function currencyAxisTicks(peakValueText: string | null | undefined): string[] {
  const match = /^(\d+)(?:\.(\d+))?$/.exec(peakValueText?.trim() ?? '')
  if (!match) return ['—', '—', '—', '—', '0']

  const fraction = match[2] ?? ''
  const whole = BigInt(match[1])
  const centsText = fraction.padEnd(2, '0')
  let cents = whole * 100n + BigInt(centsText.slice(0, 2) || '0')
  if (fraction.length > 2 && fraction[2] >= '5') cents += 1n

  return [4n, 3n, 2n, 1n, 0n].map(divisor => {
    const numerator = cents * divisor
    let tick = numerator / 4n
    if ((numerator % 4n) * 2n >= 4n) tick += 1n
    const integer = tick / 100n
    const remainder = (tick % 100n).toString().padStart(2, '0').replace(/0+$/, '')
    const label = remainder ? `${digits.format(integer)}.${remainder}` : digits.format(integer)
    return label
  })
}
