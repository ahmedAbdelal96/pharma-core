import { AlertOctagon, AlertTriangle, CheckCircle2, Clock } from 'lucide-react'
import { Badge } from '@/common/components/ui/badge'
import { BidiText } from '@/common/components/primitives/bidi-text'
import { formatExpiryDate, getExpiryStatus } from '@/common/utils/date-formatter'

export interface ExpiryBadgeProps {
  readonly expiryDate: string
  readonly className?: string
}

/**
 * شارة الصلاحية - بلغة صيدلانية طبيعية ومباشرة وبدون فذلكة:
 * - منتهي: أحمر مع تاريخ
 * - قرب ينتهي: برتقالي مع تاريخ
 * - الصلاحية عادية: رمادي أو أخضر مع تاريخ
 */
export function ExpiryBadge({
  expiryDate,
  className,
}: ExpiryBadgeProps) {
  const status = getExpiryStatus(expiryDate)
  const formattedDate = formatExpiryDate(expiryDate)

  switch (status) {
    case 'expired':
      return (
        <Badge
          variant="destructive"
          className={className}
          icon={<AlertOctagon className="size-3.5" />}
        >
          <span>منتهي</span>
          <BidiText className="font-mono">({formattedDate})</BidiText>
        </Badge>
      )

    case 'near_expiry':
      return (
        <Badge
          variant="warning"
          className={className}
          icon={<AlertTriangle className="size-3.5" />}
        >
          <span>قرب ينتهي</span>
          <BidiText className="font-mono">({formattedDate})</BidiText>
        </Badge>
      )

    case 'approaching':
      return (
        <Badge
          variant="secondary"
          className={`border-amber-300 text-amber-900 bg-amber-50/70 border ${className ?? ''}`}
          icon={<Clock className="size-3.5 text-amber-600" />}
        >
          <span>قريب</span>
          <BidiText className="font-mono">({formattedDate})</BidiText>
        </Badge>
      )

    case 'safe':
    default:
      return (
        <Badge
          variant="outline"
          className={`text-slate-700 border-slate-200 bg-slate-50/50 ${className ?? ''}`}
          icon={<CheckCircle2 className="size-3 text-emerald-600" />}
        >
          <BidiText className="font-mono">{formattedDate}</BidiText>
        </Badge>
      )
  }
}
