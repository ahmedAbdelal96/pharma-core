import type { HTMLAttributes, ReactNode } from 'react'
import { cva, type VariantProps } from 'class-variance-authority'
import { cn } from '@/common/utils/cn'

export const badgeVariants = cva(
  'inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-semibold transition-colors focus:outline-none focus:ring-2 focus:ring-ring focus:ring-offset-2 select-none',
  {
    variants: {
      variant: {
        default: 'border-transparent bg-foreground text-background shadow-xs hover:bg-foreground/90',
        secondary: 'border-transparent bg-muted text-foreground hover:bg-muted/80',
        destructive: 'border-destructive/30 bg-destructive-muted text-destructive shadow-2xs border',
        warning: 'border-warning/30 bg-warning-muted text-warning-foreground shadow-2xs border',
        success: 'border-success/30 bg-success-muted text-success shadow-2xs border',
        info: 'border-info/30 bg-info-muted text-info shadow-2xs border',
        teal: 'border-primary/30 bg-primary-muted text-primary shadow-2xs border',
        purple: 'border-purple/30 bg-purple-muted text-purple shadow-2xs border',
        outline: 'border-border text-foreground border bg-card',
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
  const defaultDotColor =
    variant === 'destructive'
      ? 'bg-destructive'
      : variant === 'warning'
      ? 'bg-warning'
      : variant === 'success'
      ? 'bg-success'
      : variant === 'info'
      ? 'bg-info'
      : variant === 'purple'
      ? 'bg-purple'
      : 'bg-primary'

  return (
    <div className={cn(badgeVariants({ variant, size }), className)} {...props}>
      {dot && (
        <span
          className={cn('size-1.5 rounded-full', dotColor ?? defaultDotColor)}
          aria-hidden="true"
        />
      )}
      {icon && <span className="inline-flex shrink-0 items-center">{icon}</span>}
      <span>{children}</span>
    </div>
  )
}
