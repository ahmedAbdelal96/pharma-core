import {
  createContext,
  useContext,
  type HTMLAttributes,
  type ReactNode,
} from 'react'
import { X } from 'lucide-react'
import { useOverlayFocusTrap } from '@/common/utils/overlay'
import { cn } from '@/common/utils/cn'
import { Button, type ButtonProps } from './button'

interface DialogContextValue {
  onClose: () => void
}

const DialogContext = createContext<DialogContextValue | null>(null)

export function useDialog() {
  return useContext(DialogContext)
}

export interface DialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly children: ReactNode
  readonly size?: 'sm' | 'md' | 'lg' | 'xl' | '2xl' | '3xl' | '4xl' | '5xl' | '6xl' | '7xl' | 'full'
  readonly className?: string
  readonly closeOnEscape?: boolean
  readonly closeOnBackdropClick?: boolean
  readonly titleId?: string
  readonly descriptionId?: string
  readonly role?: 'dialog' | 'alertdialog'
}

const sizeClasses: Record<
  'sm' | 'md' | 'lg' | 'xl' | '2xl' | '3xl' | '4xl' | '5xl' | '6xl' | '7xl' | 'full',
  string
> = {
  sm: 'max-w-sm',
  md: 'max-w-md',
  lg: 'max-w-lg',
  xl: 'max-w-xl',
  '2xl': 'max-w-2xl',
  '3xl': 'max-w-3xl',
  '4xl': 'max-w-4xl',
  '5xl': 'max-w-5xl',
  '6xl': 'max-w-6xl',
  '7xl': 'max-w-7xl',
  full: 'max-w-[95vw] lg:max-w-[1400px]',
}

export function Dialog({
  open,
  onOpenChange,
  children,
  size = 'lg',
  className,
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
    <DialogContext.Provider value={{ onClose: () => onOpenChange(false) }}>
      <div
        className="fixed inset-0 z-50 flex items-center justify-center p-4 sm:p-6"
        dir="rtl"
      >
        {/* Backdrop shield */}
        <div
          className="fixed inset-0 bg-slate-950/60 backdrop-blur-xs transition-opacity animate-in fade-in"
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
          className={cn(
            'relative z-50 w-full rounded-2xl border border-slate-200/90 dark:border-slate-800 bg-white dark:bg-slate-900 p-6 shadow-2xl transition-all animate-in zoom-in-95 outline-none text-slate-900 dark:text-slate-100',
            sizeClasses[size],
            className
          )}
        >
          {children}
        </div>
      </div>
    </DialogContext.Provider>
  )
}

export function DialogHeader({
  className,
  children,
  onClose,
  showClose = true,
  ...props
}: HTMLAttributes<HTMLDivElement> & {
  onClose?: () => void
  showClose?: boolean
}) {
  const ctx = useContext(DialogContext)
  const handleClose = onClose ?? ctx?.onClose

  return (
    <div
      className={cn(
        'flex items-start justify-between gap-4 pb-4 border-b border-slate-100 dark:border-slate-800',
        className
      )}
      {...props}
    >
      <div className="space-y-1 min-w-0 flex-1">{children}</div>
      {showClose && handleClose && (
        <button
          type="button"
          onClick={handleClose}
          className="rounded-xl p-1.5 text-rose-500 hover:text-rose-700 bg-rose-50/70 hover:bg-rose-100 dark:bg-rose-950/30 dark:text-rose-400 dark:hover:bg-rose-950/60 transition-colors focus:ring-2 focus:ring-rose-500/20 cursor-pointer shrink-0 border border-rose-200/70 dark:border-rose-900/40"
          aria-label="إغلاق النافذة"
        >
          <X className="size-5 stroke-[2.5]" />
        </button>
      )}
    </div>
  )
}

export function DialogTitle({ className, id, ...props }: HTMLAttributes<HTMLHeadingElement>) {
  return (
    <h2
      id={id}
      className={cn('text-lg font-bold text-slate-900 dark:text-slate-100 tracking-tight', className)}
      {...props}
    />
  )
}

export function DialogDescription({ className, id, ...props }: HTMLAttributes<HTMLParagraphElement>) {
  return (
    <p
      id={id}
      className={cn('text-xs text-slate-500 dark:text-slate-400 leading-relaxed', className)}
      {...props}
    />
  )
}

export function DialogContent({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return <div className={cn('py-4 space-y-4 max-h-[75vh] overflow-y-auto', className)} {...props} />
}

export function DialogCancelButton({
  onClick,
  children = 'إلغاء',
  className,
  disabled,
  ...props
}: Omit<ButtonProps, 'variant'>) {
  const ctx = useContext(DialogContext)
  const handleClick = onClick ?? ctx?.onClose

  return (
    <Button
      type="button"
      variant="outline"
      onClick={handleClick}
      disabled={disabled}
      className={cn(
        'border-rose-200 text-rose-600 hover:bg-rose-50 hover:text-rose-700 hover:border-rose-300 dark:border-rose-900/60 dark:text-rose-400 dark:hover:bg-rose-950/40 font-bold gap-1.5 cursor-pointer',
        className
      )}
      {...props}
    >
      <X className="size-3.5 stroke-[2.5]" />
      <span>{children}</span>
    </Button>
  )
}

export function DialogFooter({
  className,
  children,
  showCancel,
  cancelText = 'إلغاء',
  onCancel,
  ...props
}: HTMLAttributes<HTMLDivElement> & {
  showCancel?: boolean
  cancelText?: string
  onCancel?: () => void
}) {
  const ctx = useContext(DialogContext)
  const handleCancel = onCancel ?? ctx?.onClose

  return (
    <div
      className={cn(
        'flex items-center justify-end gap-2.5 pt-4 border-t border-slate-100 dark:border-slate-800',
        className
      )}
      {...props}
    >
      {showCancel && handleCancel && (
        <DialogCancelButton onClick={handleCancel}>
          {cancelText}
        </DialogCancelButton>
      )}
      {children}
    </div>
  )
}
