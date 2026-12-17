import type { ReactNode } from 'react'
import { FilterX } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { Badge } from '@/common/components/ui/badge'
import { cn } from '@/common/utils/cn'

export interface FilterBarProps {
  readonly searchInput?: ReactNode
  readonly activeFilterCount?: number
  readonly onResetFilters?: () => void
  readonly children?: ReactNode
  readonly className?: string
}

/**
 * High-contrast FilterBar for tables and lists.
 * Groups search, filter controls, active count badges, and clear filters.
 * Uses centralized semantic design tokens.
 */
export function FilterBar({
  searchInput,
  activeFilterCount = 0,
  onResetFilters,
  children,
  className,
}: FilterBarProps) {
  return (
    <div
      className={cn(
        'flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-card p-3 shadow-2xs',
        className
      )}
    >
      <div className="flex min-w-0 flex-1 flex-wrap items-center gap-2 sm:min-w-[260px]">
        {searchInput}
        {children}
      </div>

      <div className="flex items-center gap-2">
        {activeFilterCount > 0 && (
          <Badge variant="teal" size="sm" className="font-medium">
            فلاتر مفعلة: {activeFilterCount}
          </Badge>
        )}

        {activeFilterCount > 0 && onResetFilters && (
          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={onResetFilters}
            className="text-xs text-muted-foreground hover:text-foreground gap-1.5 h-8 px-2.5"
          >
            <FilterX className="size-3.5" />
            <span>مسح الفلاتر</span>
          </Button>
        )}
      </div>
    </div>
  )
}
