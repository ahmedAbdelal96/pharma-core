import { type HTMLAttributes, type ReactNode } from 'react'
import { X } from 'lucide-react'
import { useOverlayFocusTrap } from '@/common/utils/overlay'
import { cn } from '@/common/utils/cn'

export interface DialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly children: ReactNode
  readonly closeOnEscape?: boolean
  readonly closeOnBackdropClick?: boolean
  readonly titleId?: string
  readonly descriptionId?: string
  readonly role?: 'dialog' | 'alertdialog'
}

export function Dialog({
  open,
  onOpenChange,
  children,
  closeOnEscape = true,
  closeOnBackdropClick = true,
  titleId,
  descriptionId,
  role = 'dialog',
}: DialogProps) {
  const containerRef = useOverlayFocusTrap({
    isOpen: open,
    onClose: () => onOpenChange(false),
    closeOnEscape,
  })

  if (!open) return null

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center p-4 sm:p-6"
      dir="rtl"
    >
      {/* Backdrop shield */}
      <div
        className="fixed inset-0 bg-foreground/60 backdrop-blur-xs transition-opacity animate-in fade-in"
        onClick={() => closeOnBackdropClick && onOpenChange(false)}
        aria-hidden="true"
      />
      {/* Dialog card */}
      <div
        ref={containerRef}
        role={role}
        aria-modal="true"
        aria-labelledby={titleId}
        aria-describedby={descriptionId}
        tabIndex={-1}
        className="relative z-50 w-full max-w-lg rounded-2xl border border-border bg-card p-6 shadow-2xl transition-all animate-in zoom-in-95 outline-none text-card-foreground"
      >
        {children}
      </div>
    </div>
  )
}

export function DialogHeader({
  className,
  children,
  onClose,
  ...props
}: HTMLAttributes<HTMLDivElement> & { onClose?: () => void }) {
  return (
    <div
      className={cn('flex items-start justify-between gap-4 pb-4 border-b border-border-subtle', className)}
      {...props}
    >
      <div className="space-y-1">{children}</div>
      {onClose && (
        <button
          type="button"
          onClick={onClose}
          className="rounded-lg p-1 text-muted-foreground hover:bg-muted hover:text-foreground transition-colors"
          aria-label="إغلاق النافذة"
        >
          <X className="size-5" />
        </button>
      )}
    </div>
  )
}

export function DialogTitle({ className, id, ...props }: HTMLAttributes<HTMLHeadingElement>) {
  return <h2 id={id} className={cn('text-lg font-bold text-foreground', className)} {...props} />
}

export function DialogDescription({ className, id, ...props }: HTMLAttributes<HTMLParagraphElement>) {
  return <p id={id} className={cn('text-xs text-muted-foreground leading-relaxed', className)} {...props} />
}

export function DialogContent({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return <div className={cn('py-4 space-y-4', className)} {...props} />
}

export function DialogFooter({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return (
    <div
      className={cn('flex items-center justify-end gap-2 pt-4 border-t border-border-subtle', className)}
      {...props}
    />
  )
}
