import type { ReactNode } from 'react'
import { Sheet, SheetContent, SheetFooter, SheetHeader, SheetTitle, SheetDescription } from '@/common/components/ui/sheet'

export interface DetailDrawerProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly title: ReactNode
  readonly subtitle?: ReactNode
  readonly status?: ReactNode
  readonly actions?: ReactNode
  readonly children: ReactNode
  readonly width?: string
}

/**
 * 360-Degree Record Inspector Drawer for PharmaCore.
 * Enables in-depth inspection without navigating away, preserving table scroll and filters.
 */
export function DetailDrawer({
  open,
  onOpenChange,
  title,
  subtitle,
  status,
  actions,
  children,
  width = 'max-w-2xl',
}: DetailDrawerProps) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange} side="end" width={width}>
      <SheetHeader onClose={() => onOpenChange(false)}>
        <div className="flex items-center gap-3">
          <SheetTitle>{title}</SheetTitle>
          {status}
        </div>
        {subtitle && <SheetDescription>{subtitle}</SheetDescription>}
      </SheetHeader>

      <SheetContent>{children}</SheetContent>

      {actions && <SheetFooter>{actions}</SheetFooter>}
    </Sheet>
  )
}
