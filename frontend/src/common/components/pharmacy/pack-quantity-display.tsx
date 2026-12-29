import { Package, AlertCircle } from 'lucide-react'
import { Badge } from '@/common/components/ui/badge'
import { BidiText } from '@/common/components/primitives/bidi-text'
import { formatPackQuantity, calculatePackQuantity } from '@/common/utils/quantity-formatter'
import { formatDecimalDisplay } from '@/common/utils/decimal-parser'
import type { PackQuantity } from '@/common/types/domain-values'
import { cn } from '@/common/utils/cn'

export interface PackQuantityDisplayProps {
  readonly totalUnits?: number
  readonly unitsPerBox?: number
  readonly minThreshold?: number
  readonly unitLabel?: string
  readonly boxLabel?: string
  readonly className?: string
  readonly display?: string | null
  readonly quantity?: string | null
  readonly exactNumerator?: string | null
  readonly exactDenominator?: string | null
  readonly isUnestablished?: boolean
  readonly unestablishedMessage?: string
}

/**
 * Pharmacy packaging display component.
 * Breaks down total quantity into Boxes (علبة) and Strips/Units (شريط),
 * or renders authoritative exact rational packaging text from backend.
 * Uses centralized semantic design tokens and natural Arabic terminology.
 */
export function PackQuantityDisplay({
  totalUnits,
  unitsPerBox = 1,
  minThreshold,
  unitLabel = 'شريط',
  boxLabel = 'علبة',
  className,
  display,
  quantity,
  isUnestablished,
  unestablishedMessage,
}: PackQuantityDisplayProps) {
  if (isUnestablished || (totalUnits === undefined && quantity === null && !display)) {
    return (
      <Badge variant="warning" size="sm" dot className={className}>
        {unestablishedMessage ?? 'الرصيد غير مُثبت'}
      </Badge>
    )
  }

  if (display) {
    return (
      <div className={cn('inline-flex items-center gap-2', className)}>
        <span className="font-semibold text-foreground text-sm">
          <BidiText>{formatDecimalDisplay(display)}</BidiText>
        </span>
      </div>
    )
  }

  if (quantity !== undefined && quantity !== null) {
    const displayQuantity = formatDecimalDisplay(quantity)
    const isZero = displayQuantity === '0' || quantity === '0/1'
    if (isZero) {
      return (
        <Badge variant="secondary" size="sm" className={className}>
          0 {unitLabel || boxLabel}
        </Badge>
      )
    }

    return (
      <div className={cn('inline-flex items-center gap-2', className)}>
        <span className="font-semibold text-foreground text-sm">
          <BidiText>{displayQuantity}</BidiText> {unitLabel || boxLabel}
        </span>
      </div>
    )
  }

  if (totalUnits !== undefined) {
    const pack: PackQuantity = calculatePackQuantity(totalUnits, unitsPerBox)
    const isOutOfStock = totalUnits <= 0
    const isShortage = minThreshold !== undefined && totalUnits <= minThreshold && !isOutOfStock

    if (isOutOfStock) {
      return (
        <Badge variant="destructive" size="sm" className={className} icon={<AlertCircle className="size-3" />}>
          نفد من المخزن
        </Badge>
      )
    }

    const formattedText = formatPackQuantity(pack, unitsPerBox, unitLabel, boxLabel)

    return (
      <div className={cn('inline-flex items-center gap-2', className)}>
        <span className="font-semibold text-foreground text-sm">
          <BidiText>{formattedText}</BidiText>
        </span>

        {unitsPerBox > 1 && (
          <span className="text-[11px] text-muted-foreground">
            (إجمالي: <BidiText>{totalUnits}</BidiText> {unitLabel})
          </span>
        )}

        {isShortage && (
          <Badge variant="warning" size="sm" icon={<Package className="size-3" />}>
            نواقص
          </Badge>
        )}
      </div>
    )
  }

  return (
    <Badge variant="warning" size="sm" dot className={className}>
      الرصيد غير مُثبت
    </Badge>
  )
}
