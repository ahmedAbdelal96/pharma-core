import type { ReactNode } from 'react'
import { PageHeader, type PageAction, type BreadcrumbItem } from './page-header'
import { cn } from '@/common/utils/cn'

export interface ListPageProps {
  readonly title: ReactNode
  readonly subtitle?: ReactNode
  readonly breadcrumbs?: readonly BreadcrumbItem[]
  readonly primaryAction?: PageAction
  readonly secondaryActions?: ReactNode
  readonly filterBar?: ReactNode
  readonly pagination?: ReactNode
  readonly children: ReactNode
  readonly className?: string
}

/**
 * Standard List Page Template for PharmaCore.
 * Enforces strict separation of concerns: Header + Filters + Table/Content + Pagination.
 */
export function ListPage({
  title,
  subtitle,
  breadcrumbs,
  primaryAction,
  secondaryActions,
  filterBar,
  pagination,
  children,
  className,
}: ListPageProps) {
  return (
    <div className={cn('flex flex-col gap-5 w-full', className)}>
      <PageHeader
        title={title}
        subtitle={subtitle}
        breadcrumbs={breadcrumbs}
        primaryAction={primaryAction}
        secondaryActions={secondaryActions}
      />

      {filterBar && <div className="w-full">{filterBar}</div>}

      <main className="w-full flex flex-col space-y-4">
        {children}
        {pagination && <div className="w-full">{pagination}</div>}
      </main>
    </div>
  )
}
