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
 */
export function BatchDisplay({
  batchNumber,
  expiryDate,
  className,
}: BatchDisplayProps) {
  return (
    <div className={cn('inline-flex flex-col gap-1', className)}>
      <div className="inline-flex items-center gap-1 text-xs font-mono font-medium text-slate-700 bg-slate-100 px-2 py-0.5 rounded border border-slate-200">
        <Hash className="size-3 text-slate-400" />
        <BidiText>{batchNumber}</BidiText>
      </div>
      <ExpiryBadge expiryDate={expiryDate} />
    </div>
  )
}
