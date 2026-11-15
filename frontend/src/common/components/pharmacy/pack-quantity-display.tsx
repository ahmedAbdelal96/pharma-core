import { Package, AlertCircle } from 'lucide-react'
import { Badge } from '@/common/components/ui/badge'
import { BidiText } from '@/common/components/primitives/bidi-text'
import { formatPackQuantity, calculatePackQuantity } from '@/common/utils/quantity-formatter'
import type { PackQuantity } from '@/common/types/domain-values'
import { cn } from '@/common/utils/cn'

export interface PackQuantityDisplayProps {
  readonly totalUnits: number
  readonly unitsPerBox?: number
  readonly minThreshold?: number
  readonly unitLabel?: string
  readonly boxLabel?: string
  readonly className?: string
}

/**
 * Pharmacy packaging display component.
 * Breaks down total quantity into Boxes (علبة) and Strips/Units (شريط).
 * Uses centralized semantic design tokens and natural Arabic terminology.
 */
export function PackQuantityDisplay({
  totalUnits,
  unitsPerBox = 1,
  minThreshold,
  unitLabel = 'شريط',
  boxLabel = 'علبة',
  className,
}: PackQuantityDisplayProps) {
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
