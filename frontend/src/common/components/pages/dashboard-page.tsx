import type { ReactNode } from 'react'
import { PageHeader, type BreadcrumbItem, type PageAction } from './page-header'
import { KpiCard, type KpiCardProps } from '@/common/components/primitives/kpi-card'
import { cn } from '@/common/utils/cn'

export interface DashboardPageProps {
  readonly title: ReactNode
  readonly subtitle?: ReactNode
  readonly breadcrumbs?: readonly BreadcrumbItem[]
  readonly kpis?: readonly KpiCardProps[]
  readonly primaryAction?: PageAction
  readonly secondaryActions?: ReactNode
  readonly children: ReactNode
  readonly className?: string
}

/**
 * Executive & Analytical Dashboard Page Template for PharmaCore.
 * Perfect for sales analytics, shift closings, and inventory health metrics.
 */
export function DashboardPage({
  title,
  subtitle,
  breadcrumbs,
  kpis,
  primaryAction,
  secondaryActions,
  children,
  className,
}: DashboardPageProps) {
  return (
    <div className={cn('flex flex-col gap-6 w-full', className)}>
      <PageHeader
        title={title}
        subtitle={subtitle}
        breadcrumbs={breadcrumbs}
        primaryAction={primaryAction}
        secondaryActions={secondaryActions}
      />

      {kpis && kpis.length > 0 && (
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {kpis.map((kpi, idx) => (
            <KpiCard key={idx} {...kpi} />
          ))}
        </div>
      )}

      <main className="w-full flex flex-col space-y-6">{children}</main>
    </div>
  )
}
