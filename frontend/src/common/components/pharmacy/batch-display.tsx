import { Hash } from 'lucide-react'
import { BidiText } from '@/common/components/primitives/bidi-text'
import { ExpiryBadge } from './expiry-badge'
import { cn } from '@/common/utils/cn'

export interface BatchDisplayProps {
  readonly batchNumber: string
  readonly expiryDate: string
  readonly className?: string
}

/**
 * Pharmacy Batch Number & Expiry Date presentation.
 * Uses centralized semantic design tokens.
 */
export function BatchDisplay({
  batchNumber,
  expiryDate,
  className,
}: BatchDisplayProps) {
  return (
    <div className={cn('inline-flex flex-col gap-1', className)}>
      <div className="inline-flex items-center gap-1 text-xs font-mono font-medium text-foreground bg-muted px-2 py-0.5 rounded border border-border">
        <Hash className="size-3 text-muted-foreground" />
        <BidiText>{batchNumber}</BidiText>
      </div>
      <ExpiryBadge expiryDate={expiryDate} />
    </div>
  )
}
