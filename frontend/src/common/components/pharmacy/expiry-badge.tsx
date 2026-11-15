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
          className={`border-warning/40 text-warning bg-warning-muted/60 border ${className ?? ''}`}
          icon={<Clock className="size-3.5 text-warning" />}
        >
          <span>قريب</span>
          <BidiText className="font-mono">({formattedDate})</BidiText>
        </Badge>
      )

    case 'invalid':
      return (
        <Badge
          variant="outline"
          className={`border-destructive/30 text-destructive bg-destructive-muted/40 ${className ?? ''}`}
          icon={<AlertTriangle className="size-3.5 text-destructive" />}
        >
          <span>تاريخ غير صالح</span>
          {expiryDate ? <BidiText className="font-mono">({expiryDate})</BidiText> : null}
        </Badge>
      )

    case 'safe':
    default:
      return (
        <Badge
          variant="outline"
          className={`text-foreground/80 border-border bg-muted/40 ${className ?? ''}`}
          icon={<CheckCircle2 className="size-3 text-success" />}
        >
          <BidiText className="font-mono">{formattedDate}</BidiText>
        </Badge>
      )
  }
}
