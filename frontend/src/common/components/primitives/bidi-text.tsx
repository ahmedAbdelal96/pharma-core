import type { HTMLAttributes, ReactNode } from 'react'
import { cn } from '@/common/utils/cn'

export interface BidiTextProps extends Omit<HTMLAttributes<HTMLElement>, 'children' | 'dir'> {
  readonly children: ReactNode
  readonly direction?: 'auto' | 'ltr' | 'rtl'
  readonly className?: string
}

/**
 * Bi-directional text isolation component for Arabic RTL interfaces.
 * Crucial for drug trade names (Augmentin 1g), batch numbers (BCH-2026),
 * barcodes, phone numbers, and currency values to prevent reversed punctuation.
 */
export function BidiText({
  children,
  direction = 'auto',
  className,
  ...props
}: BidiTextProps) {
  return (
    <bdi dir={direction} className={cn('inline-block', className)} {...props}>
      {children}
    </bdi>
  )
}
