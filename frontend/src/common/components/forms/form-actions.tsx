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
  readonly sticky?: boolean
  readonly className?: string
}

/**
 * Standard Action Bar for forms and multi-step dialogs.
 * Houses primary submit button with hotkey support, cancel, and secondary actions.
 */
export function FormActions({
  onSubmit,
  onCancel,
  submitLabel = 'حفظ التغييرات',
  cancelLabel = 'إلغاء',
  isSubmitting = false,
  submitHotkey = 'F9',
  secondaryActions,
  sticky = false,
  className,
}: FormActionsProps) {
  return (
    <div
      className={cn(
        'flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 bg-white p-4',
        sticky && 'sticky bottom-0 z-10 shadow-lg rounded-b-xl',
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
          >
            {cancelLabel}
          </Button>
        )}

        <Button
          type={onSubmit ? 'button' : 'submit'}
          onClick={onSubmit}
          disabled={isSubmitting}
          className="bg-teal-700 hover:bg-teal-800 text-white font-semibold gap-2 shadow-sm"
        >
          <span>{isSubmitting ? 'جاري الحفظ...' : submitLabel}</span>
          {submitHotkey && (
            <kbd className="hidden sm:inline-flex items-center rounded bg-teal-800/80 px-1.5 py-0.5 text-[10px] font-mono font-normal">
              {submitHotkey}
            </kbd>
          )}
        </Button>
      </div>
    </div>
  )
}
