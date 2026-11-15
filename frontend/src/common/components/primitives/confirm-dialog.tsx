import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/common/components/ui/dialog'
import { Button } from '@/common/components/ui/button'
import { AlertTriangle, Info } from 'lucide-react'

export interface ConfirmDialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly title: string
  readonly message: string
  readonly onConfirm: () => void
  readonly confirmLabel?: string
  readonly cancelLabel?: string
  readonly variant?: 'danger' | 'primary'
  readonly isLoading?: boolean
}

/**
 * High-contrast confirmation modal for destructive or critical actions.
 */
export function ConfirmDialog({
  open,
  onOpenChange,
  title,
  message,
  onConfirm,
  confirmLabel = 'تأكيد',
  cancelLabel = 'إلغاء',
  variant = 'danger',
  isLoading = false,
}: ConfirmDialogProps) {
  const isDanger = variant === 'danger'

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogHeader onClose={() => onOpenChange(false)}>
        <div className="flex items-center gap-3">
          <div
            className={`flex size-10 shrink-0 items-center justify-center rounded-xl ${
              isDanger ? 'bg-red-50 text-red-600' : 'bg-teal-50 text-teal-700'
            }`}
          >
            {isDanger ? <AlertTriangle className="size-5" /> : <Info className="size-5" />}
          </div>
          <DialogTitle>{title}</DialogTitle>
        </div>
      </DialogHeader>

      <DialogContent>
        <DialogDescription className="text-sm text-slate-600 leading-relaxed">
          {message}
        </DialogDescription>
      </DialogContent>

      <DialogFooter>
        <Button
          type="button"
          variant="outline"
          onClick={() => onOpenChange(false)}
          disabled={isLoading}
        >
          {cancelLabel}
        </Button>
        <Button
          type="button"
          variant={isDanger ? 'destructive' : 'default'}
          onClick={() => {
            onConfirm()
          }}
          disabled={isLoading}
          className={!isDanger ? 'bg-teal-700 hover:bg-teal-800 text-white' : ''}
        >
          {isLoading ? 'جاري التنفيذ...' : confirmLabel}
        </Button>
      </DialogFooter>
    </Dialog>
  )
}
