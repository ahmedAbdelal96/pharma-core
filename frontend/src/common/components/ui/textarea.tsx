import { forwardRef, type TextareaHTMLAttributes } from 'react'
import { cn } from '@/common/utils/cn'

export const Textarea = forwardRef<HTMLTextAreaElement, TextareaHTMLAttributes<HTMLTextAreaElement>>(
  ({ className, ...props }, ref) => (
    <textarea
      ref={ref}
      className={cn(
        'flex min-h-24 w-full resize-y rounded-lg border bg-card px-3 py-2 text-sm text-foreground transition-colors',
        'border-input placeholder:text-muted-foreground focus-visible:outline-none focus-visible:border-primary focus-visible:ring-2 focus-visible:ring-ring shadow-2xs',
        'disabled:cursor-not-allowed disabled:bg-muted disabled:text-muted-foreground',
        'text-start',
        className,
      )}
      {...props}
    />
  ),
)

Textarea.displayName = 'Textarea'
