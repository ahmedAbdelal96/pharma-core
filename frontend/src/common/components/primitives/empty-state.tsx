import type { ReactNode } from 'react'
import { PackageOpen } from 'lucide-react'
import { cn } from '@/common/utils/cn'

export interface EmptyStateProps {
  readonly icon?: ReactNode
  readonly title: string
  readonly description?: string
  readonly action?: ReactNode
  readonly className?: string
}

/**
 * Guided Empty State for Arabic interfaces.
 * Provides clear context and actionable next steps when no records or data are found.
 */
export function EmptyState({
  icon,
  title,
  description,
  action,
  className,
}: EmptyStateProps) {
  return (
    <div
      className={cn(
        'flex flex-col items-center justify-center text-center p-8 sm:p-12 my-4 w-full rounded-xl border border-slate-200 bg-white shadow-xs',
        className
      )}
    >
      <div className="flex size-14 items-center justify-center rounded-2xl bg-teal-50 text-teal-700 ring-8 ring-teal-50/50 mb-4">
        {icon ?? <PackageOpen className="size-7" />}
      </div>
      <h3 className="text-base font-bold text-slate-900 mb-1">{title}</h3>
      {description && (
        <p className="text-xs sm:text-sm text-slate-500 max-w-md leading-relaxed mb-5">
          {description}
        </p>
      )}
      {action && <div className="mt-1">{action}</div>}
    </div>
  )
}
