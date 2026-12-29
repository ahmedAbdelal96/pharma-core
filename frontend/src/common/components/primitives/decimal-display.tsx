import { BidiText } from '@/common/components/primitives/bidi-text'
import { formatDecimalDisplay } from '@/common/utils/decimal-parser'

export interface DecimalDisplayProps {
  readonly value: string | number | null | undefined
  readonly className?: string
  readonly useGrouping?: boolean
}

/** Displays a decimal with no more than three fractional digits, using exact string rounding. */
export function DecimalDisplay({ value, className, useGrouping = true }: DecimalDisplayProps) {
  return <BidiText className={className}>{formatDecimalDisplay(value, useGrouping)}</BidiText>
}
