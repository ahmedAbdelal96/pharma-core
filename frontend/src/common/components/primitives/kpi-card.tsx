import type { ReactNode } from 'react'
import { TrendingDown, TrendingUp } from 'lucide-react'
import { Card } from '@/common/components/ui/card'
import { BidiText } from './bidi-text'
import { cn } from '@/common/utils/cn'

export interface KpiCardProps {
  readonly title: string
  readonly value: ReactNode
  readonly icon?: ReactNode
  readonly change?: {
    readonly value: string
    readonly isPositive: boolean
    readonly label?: string
  }
  readonly subtitle?: string
  readonly className?: string
}

/**
 * Metric KPI Card for pharmacy analytics and dashboards.
 * Displays high-contrast metrics, trend percentages, and domain icons.
 */
export function KpiCard({
  title,
  value,
  icon,
  change,
  subtitle,
  className,
}: KpiCardProps) {
  return (
    <Card className={cn('p-5 flex flex-col justify-between space-y-3', className)}>
      <div className="flex items-center justify-between">
        <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
          {title}
        </span>
        {icon && (
          <div className="flex size-9 items-center justify-center rounded-lg bg-teal-50 text-teal-700">
            {icon}
          </div>
        )}
      </div>

      <div>
        <div className="text-2xl font-bold tracking-tight text-slate-950">
          <BidiText>{value}</BidiText>
        </div>

        {(change || subtitle) && (
          <div className="mt-2 flex items-center gap-2 text-xs">
            {change && (
              <span
                className={cn(
                  'inline-flex items-center gap-1 font-semibold',
                  change.isPositive ? 'text-emerald-700' : 'text-red-600'
                )}
              >
                {change.isPositive ? (
                  <TrendingUp className="size-3.5" />
                ) : (
                  <TrendingDown className="size-3.5" />
                )}
                <BidiText>{change.value}</BidiText>
              </span>
            )}
            {change?.label && <span className="text-slate-500">{change.label}</span>}
            {subtitle && !change && <span className="text-slate-500">{subtitle}</span>}
          </div>
        )}
      </div>
    </Card>
  )
}
