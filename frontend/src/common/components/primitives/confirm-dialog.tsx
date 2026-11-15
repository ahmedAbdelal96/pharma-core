import { useId } from 'react'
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
 * Accessible confirmation modal for destructive or critical actions.
 * Full focus trapping, keyboard ESC support, and semantic design tokens.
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
  const baseId = useId()
  const titleId = `${baseId}-title`
  const descriptionId = `${baseId}-desc`
  const isDanger = variant === 'danger'

  return (
    <Dialog
      open={open}
      onOpenChange={onOpenChange}
      role="alertdialog"
      titleId={titleId}
      descriptionId={descriptionId}
    >
      <DialogHeader onClose={() => onOpenChange(false)}>
        <div className="flex items-center gap-3">
          <div
            className={`flex size-10 shrink-0 items-center justify-center rounded-xl ${
              isDanger
                ? 'bg-destructive-muted text-destructive'
                : 'bg-primary-muted text-primary'
            }`}
          >
            {isDanger ? <AlertTriangle className="size-5" /> : <Info className="size-5" />}
          </div>
          <DialogTitle id={titleId}>{title}</DialogTitle>
        </div>
      </DialogHeader>

      <DialogContent>
        <DialogDescription id={descriptionId} className="text-sm text-foreground/80 leading-relaxed">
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
          onClick={() => onConfirm()}
          disabled={isLoading}
        >
          {isLoading ? 'جاري التنفيذ...' : confirmLabel}
        </Button>
      </DialogFooter>
    </Dialog>
  )
}
