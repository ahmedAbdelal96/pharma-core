import * as React from 'react'
import { cva, type VariantProps } from 'class-variance-authority'
import { cn } from '@/common/utils/cn'

const alertVariants = cva('relative w-full rounded-xl border px-4 py-3 text-sm shadow-2xs', {
  variants: {
    variant: {
      default: 'border-border bg-card text-card-foreground',
      destructive: 'border-destructive/30 bg-destructive-muted text-destructive',
      warning: 'border-warning/30 bg-warning-muted text-warning-foreground',
      info: 'border-info/30 bg-info-muted text-info',
      success: 'border-success/30 bg-success-muted text-success',
    },
  },
  defaultVariants: { variant: 'default' },
})

function Alert({ className, variant, ...props }: React.ComponentProps<'div'> & VariantProps<typeof alertVariants>) {
  return <div role="alert" className={cn(alertVariants({ variant }), className)} {...props} />
}

function AlertTitle({ className, ...props }: React.ComponentProps<'h3'>) {
  return <h3 className={cn('mb-1 font-semibold leading-none tracking-tight', className)} {...props} />
}

function AlertDescription({ className, ...props }: React.ComponentProps<'div'>) {
  return <div className={cn('text-xs opacity-90 leading-relaxed', className)} {...props} />
}

export { Alert, AlertTitle, AlertDescription }
