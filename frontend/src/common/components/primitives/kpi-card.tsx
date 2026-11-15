import type { ReactNode } from 'react'
import { Minus, TrendingDown, TrendingUp } from 'lucide-react'
import { Card } from '@/common/components/ui/card'
import { BidiText } from './bidi-text'
import { cn } from '@/common/utils/cn'

export type KpiAccent = 'teal' | 'blue' | 'green' | 'amber' | 'purple' | 'destructive'

export interface KpiTrend {
  readonly value: string
  readonly direction?: 'up' | 'down' | 'neutral'
  readonly sentiment?: 'positive' | 'negative' | 'neutral'
  readonly label?: string
}

export interface KpiCardProps {
  readonly title: string
  readonly value: ReactNode
  readonly icon?: ReactNode
  readonly accent?: KpiAccent
  readonly trend?: KpiTrend
  /** Legacy support for isPositive shape */
  readonly change?: {
    readonly value: string
    readonly isPositive: boolean
    readonly label?: string
  }
  readonly subtitle?: string
  readonly className?: string
}

const ACCENT_STYLES: Record<KpiAccent, { iconBg: string; borderAccent?: string }> = {
  teal: {
    iconBg: 'bg-primary-muted text-primary',
    borderAccent: 'border-s-primary',
  },
  blue: {
    iconBg: 'bg-info-muted text-info',
    borderAccent: 'border-s-info',
  },
  green: {
    iconBg: 'bg-success-muted text-success',
    borderAccent: 'border-s-success',
  },
  amber: {
    iconBg: 'bg-warning-muted text-warning-foreground',
    borderAccent: 'border-s-warning',
  },
  purple: {
    iconBg: 'bg-purple-muted text-purple',
    borderAccent: 'border-s-purple',
  },
  destructive: {
    iconBg: 'bg-destructive-muted text-destructive',
    borderAccent: 'border-s-destructive',
  },
}

/**
 * Metric KPI Card for pharmacy analytics and dashboards.
 * Displays high-contrast metrics, trend percentages with decoupled sentiment,
 * and centralized semantic accents.
 */
export function KpiCard({
  title,
  value,
  icon,
  accent = 'teal',
  trend,
  change,
  subtitle,
  className,
}: KpiCardProps) {
  const accentStyle = ACCENT_STYLES[accent] ?? ACCENT_STYLES.teal

  // Normalize trend/change data
  const resolvedTrend: KpiTrend | undefined = trend ?? (change ? {
    value: change.value,
    direction: change.isPositive ? 'up' : 'down',
    sentiment: change.isPositive ? 'positive' : 'negative',
    label: change.label,
  } : undefined)

  const sentimentColor =
    resolvedTrend?.sentiment === 'positive'
      ? 'text-success'
      : resolvedTrend?.sentiment === 'negative'
      ? 'text-destructive'
      : 'text-muted-foreground'

  return (
    <Card
      className={cn(
        'p-5 flex flex-col justify-between space-y-3 transition-shadow hover:shadow-md border-s-4',
        accentStyle.borderAccent,
        className
      )}
    >
      <div className="flex items-center justify-between">
        <span className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">
          {title}
        </span>
        {icon && (
          <div
            className={cn(
              'flex size-9 items-center justify-center rounded-lg shadow-2xs',
              accentStyle.iconBg
            )}
          >
            {icon}
          </div>
        )}
      </div>

      <div>
        <div className="text-2xl font-bold tracking-tight text-foreground">
          <BidiText>{value}</BidiText>
        </div>

        {(resolvedTrend || subtitle) && (
          <div className="mt-2 flex items-center gap-2 text-xs">
            {resolvedTrend && (
              <span className={cn('inline-flex items-center gap-1 font-semibold', sentimentColor)}>
                {resolvedTrend.direction === 'up' ? (
                  <TrendingUp className="size-3.5" />
                ) : resolvedTrend.direction === 'down' ? (
                  <TrendingDown className="size-3.5" />
                ) : (
                  <Minus className="size-3.5" />
                )}
                <BidiText>{resolvedTrend.value}</BidiText>
              </span>
            )}
            {resolvedTrend?.label && (
              <span className="text-muted-foreground">{resolvedTrend.label}</span>
            )}
            {subtitle && !resolvedTrend && (
              <span className="text-muted-foreground">{subtitle}</span>
            )}
          </div>
        )}
      </div>
    </Card>
  )
}
