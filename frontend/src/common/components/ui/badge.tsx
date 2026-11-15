import type { HTMLAttributes, ReactNode } from 'react'
import { cva, type VariantProps } from 'class-variance-authority'
import { cn } from '@/common/utils/cn'

export const badgeVariants = cva(
  'inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-semibold transition-colors focus:outline-none focus:ring-2 focus:ring-ring focus:ring-offset-2 select-none',
  {
    variants: {
      variant: {
        default: 'border-transparent bg-slate-900 text-white shadow hover:bg-slate-800',
        secondary: 'border-transparent bg-slate-100 text-slate-800 hover:bg-slate-200',
        destructive: 'border-red-200 bg-red-50 text-red-700 shadow-sm border',
        warning: 'border-amber-200 bg-amber-50 text-amber-800 shadow-sm border',
        success: 'border-emerald-200 bg-emerald-50 text-emerald-800 shadow-sm border',
        info: 'border-sky-200 bg-sky-50 text-sky-800 shadow-sm border',
        teal: 'border-teal-200 bg-teal-50 text-teal-800 shadow-sm border',
        outline: 'border-slate-300 text-slate-700 border bg-white',
      },
      size: {
        sm: 'px-2 py-0.25 text-[11px]',
        md: 'px-2.5 py-0.5 text-xs',
        lg: 'px-3 py-1 text-sm',
      },
    },
    defaultVariants: {
      variant: 'default',
      size: 'md',
    },
  }
)

export interface BadgeProps
  extends HTMLAttributes<HTMLDivElement>,
    VariantProps<typeof badgeVariants> {
  readonly icon?: ReactNode
  readonly dot?: boolean
  readonly dotColor?: string
}

export function Badge({
  className,
  variant,
  size,
  icon,
  dot,
  dotColor,
  children,
  ...props
}: BadgeProps) {
  return (
    <div className={cn(badgeVariants({ variant, size }), className)} {...props}>
      {dot && (
        <span
          className={cn(
            'size-1.5 rounded-full',
            dotColor ?? (variant === 'destructive' ? 'bg-red-500' : variant === 'warning' ? 'bg-amber-500' : variant === 'success' ? 'bg-emerald-500' : 'bg-teal-500')
          )}
          aria-hidden="true"
        />
      )}
      {icon && <span className="inline-flex shrink-0 items-center">{icon}</span>}
      <span>{children}</span>
    </div>
  )
}
