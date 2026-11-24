import type { ReactNode } from 'react'
import { Button } from '@/common/components/ui/button'
import { cn } from '@/common/utils/cn'

export interface FormActionsProps {
  readonly onSubmit?: () => void
  readonly onCancel?: () => void
  readonly submitLabel?: string
  readonly cancelLabel?: string
  readonly isSubmitting?: boolean
  readonly submitHotkey?: string
  readonly secondaryActions?: ReactNode
  readonly canSubmit?: boolean
  readonly sticky?: boolean
  readonly className?: string
}

/**
 * Standard Action Bar for forms and multi-step dialogs.
 * Uses centralized semantic design tokens.
 */
export function FormActions({
  onSubmit,
  onCancel,
  submitLabel = 'حفظ التغييرات',
  cancelLabel = 'إلغاء',
  isSubmitting = false,
  submitHotkey = 'F9',
  secondaryActions,
  canSubmit = true,
  sticky = false,
  className,
}: FormActionsProps) {
  return (
    <div
      className={cn(
        'flex flex-wrap items-center justify-between gap-3 border-t border-border bg-card p-4 rounded-b-xl',
        sticky && 'sticky bottom-0 z-10 shadow-lg',
        className
      )}
    >
      <div className="flex items-center gap-2">{secondaryActions}</div>

      <div className="flex items-center gap-2.5 ms-auto">
        {onCancel && (
          <Button
            type="button"
            variant="outline"
            onClick={onCancel}
            disabled={isSubmitting}
            className="border-rose-200 text-rose-600 hover:bg-rose-50 hover:text-rose-700 hover:border-rose-300 dark:border-rose-900/60 dark:text-rose-400 dark:hover:bg-rose-950/40 font-bold"
          >
            {cancelLabel}
          </Button>
        )}

        {canSubmit && (
          <Button
            type={onSubmit ? 'button' : 'submit'}
            onClick={onSubmit}
            disabled={isSubmitting}
            className="font-semibold gap-2 shadow-xs"
          >
            <span>{isSubmitting ? 'جاري الحفظ...' : submitLabel}</span>
            {submitHotkey && (
              <kbd className="hidden sm:inline-flex items-center rounded bg-primary-hover/70 px-1.5 py-0.5 text-[10px] font-mono font-normal text-primary-foreground">
                {submitHotkey}
              </kbd>
            )}
          </Button>
        )}
      </div>
    </div>
  )
}
