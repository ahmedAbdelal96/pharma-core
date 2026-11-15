import { useEffect, type HTMLAttributes, type ReactNode } from 'react'
import { X } from 'lucide-react'
import { cn } from '@/common/utils/cn'

export interface SheetProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly side?: 'start' | 'end'
  readonly children: ReactNode
  readonly width?: string
}

/**
 * Slide-over drawer component for 360-degree record inspection in RTL.
 * Opens without losing the user's table scroll or filter state.
 */
export function Sheet({
  open,
  onOpenChange,
  side = 'end',
  children,
  width = 'max-w-xl',
}: SheetProps) {
  useEffect(() => {
    if (!open) return
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onOpenChange(false)
    }
    window.addEventListener('keydown', handleKeyDown)
    document.body.style.overflow = 'hidden'
    return () => {
      window.removeEventListener('keydown', handleKeyDown)
      document.body.style.overflow = ''
    }
  }, [open, onOpenChange])

  if (!open) return null

  const isStart = side === 'start'

  return (
    <div className="fixed inset-0 z-50 overflow-hidden" dir="rtl">
      {/* Backdrop */}
      <div
        className="fixed inset-0 bg-slate-950/50 backdrop-blur-xs transition-opacity animate-in fade-in"
        onClick={() => onOpenChange(false)}
        aria-hidden="true"
      />
      {/* Slide drawer container */}
      <div className={cn('fixed inset-y-0 flex max-w-full', isStart ? 'start-0' : 'end-0')}>
        <div
          className={cn(
            'relative w-screen bg-white shadow-2xl border-slate-200 flex flex-col',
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
        'flex items-center justify-between border-b border-slate-200 px-6 py-4 bg-slate-50/70',
        className
      )}
      {...props}
    >
      <div className="space-y-1">{children}</div>
      {onClose && (
        <button
          type="button"
          onClick={onClose}
          className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-200/70 hover:text-slate-700 transition-colors"
          aria-label="إغلاق اللوحة الجانبية"
        >
          <X className="size-5" />
        </button>
      )}
    </div>
  )
}

export function SheetTitle({ className, ...props }: HTMLAttributes<HTMLHeadingElement>) {
  return <h2 className={cn('text-base font-bold text-slate-900', className)} {...props} />
}

export function SheetDescription({ className, ...props }: HTMLAttributes<HTMLParagraphElement>) {
  return <p className={cn('text-xs text-slate-500', className)} {...props} />
}

export function SheetContent({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return <div className={cn('flex-1 overflow-y-auto p-6 space-y-6', className)} {...props} />
}

export function SheetFooter({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return (
    <div
      className={cn(
        'flex items-center justify-end gap-3 border-t border-slate-200 bg-slate-50/70 px-6 py-4',
        className
      )}
      {...props}
    />
  )
}
