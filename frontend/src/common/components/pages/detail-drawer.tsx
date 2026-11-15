import { useId, type ReactNode } from 'react'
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
 * Traps focus and restores focus cleanly on close.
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
  const baseId = useId()
  const titleId = `${baseId}-title`
  const descriptionId = subtitle ? `${baseId}-desc` : undefined

  return (
    <Sheet
      open={open}
      onOpenChange={onOpenChange}
      side="end"
      width={width}
      titleId={titleId}
      descriptionId={descriptionId}
    >
      <SheetHeader onClose={() => onOpenChange(false)}>
        <div className="flex items-center gap-3">
          <SheetTitle id={titleId}>{title}</SheetTitle>
          {status}
        </div>
        {subtitle && <SheetDescription id={descriptionId}>{subtitle}</SheetDescription>}
      </SheetHeader>

      <SheetContent>{children}</SheetContent>

      {actions && <SheetFooter>{actions}</SheetFooter>}
    </Sheet>
  )
}
