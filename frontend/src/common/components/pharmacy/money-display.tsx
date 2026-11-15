import { formatMoney } from '@/common/utils/money-formatter'
import { BidiText } from '@/common/components/primitives/bidi-text'
import { Badge } from '@/common/components/ui/badge'
import type { MoneyValue } from '@/common/types/domain-values'
import { cn } from '@/common/utils/cn'

export interface MoneyDisplayProps {
  readonly value: MoneyValue | number | string | null | undefined
  readonly currency?: string
  readonly originalValue?: MoneyValue | number | string | null | undefined
  readonly discountPercent?: number
  readonly size?: 'sm' | 'md' | 'lg' | 'xl'
  readonly className?: string
}

/**
 * Currency and Price Display for PharmaCore.
 * Enforces zero-float precision, localized Arabic currency (ج.م), and optional discount comparisons.
 * Uses centralized semantic design tokens.
 */
export function MoneyDisplay({
  value,
  currency = 'EGP',
  originalValue,
  discountPercent,
  size = 'md',
  className,
}: MoneyDisplayProps) {
  const formatted = formatMoney(value, currency)

  const sizeClasses = {
    sm: 'text-xs',
    md: 'text-sm font-semibold',
    lg: 'text-base font-bold',
    xl: 'text-2xl font-black',
  }[size]

  return (
    <div className={cn('inline-flex items-center gap-1.5 flex-wrap', className)}>
      <span className={cn('text-foreground', sizeClasses)}>
        <BidiText>{formatted}</BidiText>
      </span>

      {originalValue && (
        <span className="text-xs text-muted-foreground line-through">
          <BidiText>{formatMoney(originalValue, currency)}</BidiText>
        </span>
      )}

      {discountPercent !== undefined && discountPercent > 0 && (
        <Badge variant="teal" size="sm">
          خصم <BidiText>{discountPercent}%</BidiText>
        </Badge>
      )}
    </div>
  )
}
