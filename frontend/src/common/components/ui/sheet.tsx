import { type HTMLAttributes, type ReactNode } from 'react'
import { X } from 'lucide-react'
import { useOverlayFocusTrap } from '@/common/utils/overlay'
import { cn } from '@/common/utils/cn'

export interface SheetProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly side?: 'start' | 'end'
  readonly children: ReactNode
  readonly width?: string
  readonly closeOnEscape?: boolean
  readonly closeOnBackdropClick?: boolean
  readonly titleId?: string
  readonly descriptionId?: string
}

/**
 * Slide-over drawer component for 360-degree record inspection in RTL.
 * Focus-trapped, accessible, and closes safely without state loss.
 */
export function Sheet({
  open,
  onOpenChange,
  side = 'end',
  children,
  width = 'max-w-xl',
  closeOnEscape = true,
  closeOnBackdropClick = true,
  titleId,
  descriptionId,
}: SheetProps) {
  const containerRef = useOverlayFocusTrap({
    isOpen: open,
    onClose: () => onOpenChange(false),
    closeOnEscape,
  })

  if (!open) return null

  const isStart = side === 'start'

  return (
    <div className="fixed inset-0 z-50 overflow-hidden" dir="rtl">
      {/* Backdrop */}
      <div
        className="fixed inset-0 bg-foreground/60 backdrop-blur-xs transition-opacity animate-in fade-in"
        onClick={() => closeOnBackdropClick && onOpenChange(false)}
        aria-hidden="true"
      />
      {/* Slide drawer container */}
      <div className={cn('fixed inset-y-0 flex max-w-full', isStart ? 'start-0' : 'end-0')}>
        <div
          ref={containerRef}
          role="dialog"
          aria-modal="true"
          aria-labelledby={titleId}
          aria-describedby={descriptionId}
          tabIndex={-1}
          className={cn(
            'relative w-screen bg-card text-card-foreground shadow-2xl border-border flex flex-col outline-none',
            isStart ? 'border-e animate-in slide-in-from-right' : 'border-s animate-in slide-in-from-left',
            width
          )}
        >
          {children}
        </div>
      </div>
    </div>
  )
}

export function SheetHeader({
  className,
  children,
  onClose,
  ...props
}: HTMLAttributes<HTMLDivElement> & { onClose?: () => void }) {
  return (
    <div
      className={cn(
        'flex items-center justify-between border-b border-border-subtle px-6 py-4 bg-muted/40',
        className
      )}
      {...props}
    >
      <div className="space-y-1">{children}</div>
      {onClose && (
        <button
          type="button"
          onClick={onClose}
          className="rounded-lg p-1.5 text-muted-foreground hover:bg-muted hover:text-foreground transition-colors"
          aria-label="إغلاق اللوحة الجانبية"
        >
          <X className="size-5" />
        </button>
      )}
    </div>
  )
}

export function SheetTitle({ className, id, ...props }: HTMLAttributes<HTMLHeadingElement>) {
  return <h2 id={id} className={cn('text-base font-bold text-foreground', className)} {...props} />
}

export function SheetDescription({ className, id, ...props }: HTMLAttributes<HTMLParagraphElement>) {
  return <p id={id} className={cn('text-xs text-muted-foreground leading-relaxed', className)} {...props} />
}

export function SheetContent({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return <div className={cn('flex-1 overflow-y-auto p-6 space-y-5', className)} {...props} />
}

export function SheetFooter({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return (
    <div
      className={cn('flex items-center justify-end gap-2 border-t border-border-subtle p-4 bg-muted/20', className)}
      {...props}
    />
  )
}
