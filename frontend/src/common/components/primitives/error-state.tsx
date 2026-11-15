import type { ReactNode } from 'react'
import { AlertTriangle, RotateCcw } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { cn } from '@/common/utils/cn'

export interface ErrorStateProps {
  readonly title?: string
  readonly message?: string
  readonly onRetry?: () => void
  readonly action?: ReactNode
  readonly className?: string
}

/**
 * Actionable Error State for PharmaCore.
 * Displays clear Arabic messaging with an immediate retry button.
 */
export function ErrorState({
  title = 'تعذر تحميل البيانات',
  message = 'حدث خطأ أثناء الاتصال بالخادم. يرجى التحقق من الاتصال والمحاولة مرة أخرى.',
  onRetry,
  action,
  className,
}: ErrorStateProps) {
  return (
    <div
      className={cn(
        'flex flex-col items-center justify-center text-center p-8 sm:p-12 my-4 w-full rounded-xl border border-red-200 bg-red-50/40 shadow-xs',
        className
      )}
    >
      <div className="flex size-14 items-center justify-center rounded-2xl bg-red-100 text-red-600 ring-8 ring-red-50 mb-4">
        <AlertTriangle className="size-7" />
      </div>
      <h3 className="text-base font-bold text-red-950 mb-1">{title}</h3>
      <p className="text-xs sm:text-sm text-red-700/90 max-w-md leading-relaxed mb-5">
        {message}
      </p>
      <div className="flex items-center gap-3">
        {onRetry && (
          <Button
            type="button"
            variant="default"
            onClick={onRetry}
            className="bg-red-700 hover:bg-red-800 text-white gap-2"
          >
            <RotateCcw className="size-4" />
            إعادة المحاولة
          </Button>
        )}
        {action}
      </div>
    </div>
  )
}
