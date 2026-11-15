import type { ReactNode } from 'react'
import { ChevronLeft } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { cn } from '@/common/utils/cn'

export interface BreadcrumbItem {
  readonly label: string
  readonly href?: string
}

export interface PageAction {
  readonly label: string
  readonly onClick: () => void
  readonly icon?: ReactNode
  readonly variant?: 'default' | 'outline' | 'secondary' | 'destructive'
  readonly disabled?: boolean
  readonly hotkey?: string
}

export interface PageHeaderProps {
  readonly title: ReactNode
  readonly subtitle?: ReactNode
  readonly breadcrumbs?: readonly BreadcrumbItem[]
  readonly status?: ReactNode
  readonly primaryAction?: PageAction
  readonly secondaryActions?: ReactNode
  readonly className?: string
}

/**
 * Standard Page Header for PharmaCore.
 * Houses title, status indicators, Arabic breadcrumbs, and primary/secondary actions.
 * Uses centralized semantic design tokens.
 */
export function PageHeader({
  title,
  subtitle,
  breadcrumbs,
  status,
  primaryAction,
  secondaryActions,
  className,
}: PageHeaderProps) {
  return (
    <div className={cn('flex flex-col gap-3 w-full pb-4 border-b border-border', className)}>
      {breadcrumbs && breadcrumbs.length > 0 && (
        <nav aria-label="مسار التنقل" className="flex items-center gap-1.5 text-xs text-muted-foreground">
          {breadcrumbs.map((crumb, idx) => {
            const isLast = idx === breadcrumbs.length - 1
            return (
              <div key={idx} className="flex items-center gap-1.5">
                {crumb.href && !isLast ? (
                  <a href={crumb.href} className="hover:text-primary transition-colors">
                    {crumb.label}
                  </a>
                ) : (
                  <span className={isLast ? 'font-semibold text-foreground' : ''}>
                    {crumb.label}
                  </span>
                )}
                {!isLast && (
                  /* In RTL, ChevronLeft points in forward progression */
                  <ChevronLeft className="size-3.5 text-muted-foreground/70" aria-hidden="true" />
                )}
              </div>
            )
          })}
        </nav>
      )}

      <div className="flex flex-wrap items-center justify-between gap-4">
        <div className="space-y-1">
          <div className="flex items-center gap-3 flex-wrap">
            <h1 className="text-2xl font-bold tracking-tight text-foreground sm:text-3xl">
              {title}
            </h1>
            {status}
          </div>
          {subtitle && <p className="text-xs sm:text-sm text-muted-foreground max-w-3xl">{subtitle}</p>}
        </div>

        <div className="flex items-center gap-2.5 flex-wrap">
          {secondaryActions}
          {primaryAction && (
            <Button
              type="button"
              variant={primaryAction.variant ?? 'default'}
              onClick={primaryAction.onClick}
              disabled={primaryAction.disabled}
              className="gap-2 shadow-xs font-semibold"
            >
              {primaryAction.icon}
              <span>{primaryAction.label}</span>
              {primaryAction.hotkey && (
                <kbd className="hidden sm:inline-flex items-center rounded bg-primary-hover/80 px-1.5 py-0.5 text-[10px] font-mono font-normal text-primary-foreground">
                  {primaryAction.hotkey}
                </kbd>
              )}
            </Button>
          )}
        </div>
      </div>
    </div>
  )
}
