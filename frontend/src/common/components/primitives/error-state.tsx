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
 * Uses centralized semantic design tokens.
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
      role="alert"
      className={cn(
        'flex flex-col items-center justify-center text-center p-8 sm:p-12 my-4 w-full rounded-xl border border-destructive/30 bg-destructive-muted/40 shadow-2xs',
        className
      )}
    >
      <div className="flex size-14 items-center justify-center rounded-2xl bg-destructive-muted text-destructive ring-8 ring-destructive-muted/60 mb-4 shadow-2xs">
        <AlertTriangle className="size-7" />
      </div>
      <h3 className="text-base font-bold text-foreground mb-1">{title}</h3>
      <p className="text-xs sm:text-sm text-destructive font-medium max-w-md leading-relaxed mb-5">
        {message}
      </p>
      <div className="flex items-center gap-3">
        {onRetry && (
          <Button
            type="button"
            variant="destructive"
            onClick={onRetry}
            className="gap-2 font-semibold shadow-xs"
          >
            <RotateCcw className="size-4" />
            <span>إعادة المحاولة</span>
          </Button>
        )}
        {action}
      </div>
    </div>
  )
}
