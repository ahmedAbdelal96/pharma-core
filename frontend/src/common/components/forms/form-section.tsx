import type { ReactNode } from 'react'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/common/components/ui/card'
import { cn } from '@/common/utils/cn'

export interface FormSectionProps {
  readonly title: ReactNode
  readonly description?: ReactNode
  readonly icon?: ReactNode
  readonly children: ReactNode
  readonly className?: string
}

/**
 * High-contrast Form Section container.
 * Groups related inputs cleanly to prevent cluttered screens.
 */
export function FormSection({
  title,
  description,
  icon,
  children,
  className,
}: FormSectionProps) {
  return (
    <Card className={cn('overflow-hidden', className)}>
      <CardHeader className="bg-slate-50/70 border-b border-slate-100 p-4 sm:p-5">
        <div className="flex items-center gap-2.5">
          {icon && (
            <div className="flex size-7 items-center justify-center rounded-lg bg-teal-50 text-teal-700">
              {icon}
            </div>
          )}
          <div>
            <CardTitle>{title}</CardTitle>
            {description && <CardDescription>{description}</CardDescription>}
          </div>
        </div>
      </CardHeader>
      <CardContent className="p-4 sm:p-6 space-y-4">{children}</CardContent>
    </Card>
  )
}
