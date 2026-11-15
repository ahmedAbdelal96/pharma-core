import { forwardRef, type InputHTMLAttributes, type ReactNode } from 'react'
import { cn } from '@/common/utils/cn'

export interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  readonly startIcon?: ReactNode
  readonly endIcon?: ReactNode
  readonly shortcut?: string
  readonly error?: boolean
}

export const Input = forwardRef<HTMLInputElement, InputProps>(
  ({ className, type = 'text', startIcon, endIcon, shortcut, error, ...props }, ref) => {
    return (
      <div className="relative flex w-full items-center">
        {startIcon && (
          <div className="pointer-events-none absolute inset-y-0 start-0 flex items-center ps-3 text-slate-400">
            {startIcon}
          </div>
        )}
        <input
          type={type}
          className={cn(
            'flex h-10 w-full rounded-lg border bg-white px-3 py-2 text-sm text-slate-900 transition-colors file:border-0 file:bg-transparent file:text-sm file:font-medium placeholder:text-slate-400 focus-visible:outline-none disabled:cursor-not-allowed disabled:bg-slate-50 disabled:text-slate-400',
            'border-slate-300 focus-visible:border-teal-600 focus-visible:ring-2 focus-visible:ring-teal-600/20 shadow-xs',
            'text-start',
            startIcon && 'ps-9',
            (endIcon || shortcut) && 'pe-14',
            error && 'border-red-400 focus-visible:border-red-600 focus-visible:ring-red-500/20',
            className
          )}
          ref={ref}
          {...props}
        />
        {(endIcon || shortcut) && (
          <div className="pointer-events-none absolute inset-y-0 end-0 flex items-center pe-2.5 gap-1.5 text-slate-400">
            {shortcut && (
              <kbd className="hidden sm:inline-flex items-center rounded border border-slate-200 bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-500 font-mono">
                {shortcut}
              </kbd>
            )}
            {endIcon}
          </div>
        )}
      </div>
    )
  }
)

Input.displayName = 'Input'
