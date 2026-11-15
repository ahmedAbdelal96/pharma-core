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
          <div className="pointer-events-none absolute inset-y-0 start-0 flex items-center ps-3 text-muted-foreground">
            {startIcon}
          </div>
        )}
        <input
          type={type}
          className={cn(
            'flex h-10 w-full rounded-lg border bg-card px-3 py-2 text-sm text-foreground transition-colors',
            'border-input placeholder:text-muted-foreground focus-visible:outline-none focus-visible:border-primary focus-visible:ring-2 focus-visible:ring-ring shadow-2xs',
            'disabled:cursor-not-allowed disabled:bg-muted disabled:text-muted-foreground',
            'text-start',
            startIcon && 'ps-9',
            (endIcon || shortcut) && 'pe-14',
            error && 'border-destructive focus-visible:border-destructive focus-visible:ring-destructive/20',
            className
          )}
          ref={ref}
          {...props}
        />
        {(endIcon || shortcut) && (
          <div className="pointer-events-none absolute inset-y-0 end-0 flex items-center pe-2.5 gap-1.5 text-muted-foreground">
            {shortcut && (
              <kbd className="hidden sm:inline-flex items-center rounded border border-border bg-muted px-1.5 py-0.5 text-[10px] font-semibold text-muted-foreground font-mono">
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
