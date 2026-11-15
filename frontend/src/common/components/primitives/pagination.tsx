import { ChevronLeft, ChevronRight } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { BidiText } from './bidi-text'
import { cn } from '@/common/utils/cn'
import type { BackendPageRequest, BackendPagedResult, PaginationState } from '@/common/types/grid.types'

export type { BackendPageRequest, BackendPagedResult }

export interface PaginationProps {
  readonly pageIndex: number
  readonly pageSize: number
  readonly totalCount: number
  readonly onPageChange: (newPageIndex: number) => void
  readonly onPageSizeChange?: (newPageSize: number) => void
  readonly pageSizeOptions?: readonly number[]
  readonly className?: string
}

/**
 * Backend PageRequest mapping helper.
 * Converts 0-based frontend pageIndex to 1-based backend page number.
 * Returns { page, pageSize } conforming to C# PageRequest.
 */
export function toPageRequest(pageIndex: number, pageSize: number): BackendPageRequest & { pageNumber: number } {
  const page = Math.max(1, pageIndex + 1)
  const size = Math.max(1, pageSize)
  return {
    page,
    pageNumber: page,
    pageSize: size,
  }
}

/**
 * Maps a C# PagedResult<T> response back to frontend 0-based PaginationState.
 */
export function fromPagedResult<T>(result: BackendPagedResult<T>): PaginationState {
  return {
    pageIndex: Math.max(0, result.page - 1),
    pageSize: result.pageSize,
    totalCount: result.totalCount,
  }
}

/**
 * RTL-native server-side Pagination bar for PharmaCore.
 * Chevrons and range text respect Arabic reading direction.
 * Uses centralized semantic design tokens.
 */
export function Pagination({
  pageIndex,
  pageSize,
  totalCount,
  onPageChange,
  onPageSizeChange,
  pageSizeOptions = [10, 25, 50, 100],
  className,
}: PaginationProps) {
  const safePageSize = Math.max(1, pageSize)
  const totalPages = Math.max(1, Math.ceil(totalCount / safePageSize))
  const safePageIndex = Math.max(0, Math.min(pageIndex, totalPages - 1))
  const startItem = totalCount === 0 ? 0 : safePageIndex * safePageSize + 1
  const endItem = Math.min((safePageIndex + 1) * safePageSize, totalCount)

  const canPrevious = safePageIndex > 0
  const canNext = safePageIndex < totalPages - 1

  return (
    <nav
      aria-label="شريط التنقل بين الصفحات"
      className={cn(
        'flex flex-wrap items-center justify-between gap-4 border-t border-border bg-card px-4 py-3 text-xs text-muted-foreground rounded-b-xl select-none',
        className
      )}
    >
      <div className="flex items-center gap-2">
        <span>عرض</span>
        <span className="font-semibold text-foreground">
          <BidiText>{startItem}</BidiText> - <BidiText>{endItem}</BidiText>
        </span>
        <span>من إجمالي</span>
        <span className="font-semibold text-foreground">
          <BidiText>{totalCount}</BidiText>
        </span>
        <span>سجل</span>

        {onPageSizeChange && (
          <div className="ms-4 flex items-center gap-1.5 border-s border-border ps-4">
            <label htmlFor="pagination-page-size" className="text-muted-foreground">لكل صفحة:</label>
            <select
              id="pagination-page-size"
              value={safePageSize}
              onChange={(e) => onPageSizeChange(Number(e.target.value))}
              className="rounded-md border border-input bg-card px-2 py-1 text-xs text-foreground focus:border-primary focus:outline-none focus:ring-1 focus:ring-ring"
            >
              {pageSizeOptions.map((opt) => (
                <option key={opt} value={opt}>
                  {opt}
                </option>
              ))}
            </select>
          </div>
        )}
      </div>

      <div className="flex items-center gap-1.5">
        <span className="me-2 text-muted-foreground">
          صفحة <BidiText>{safePageIndex + 1}</BidiText> من <BidiText>{totalPages}</BidiText>
        </span>

        {/* In RTL, Previous points RIGHT (backwards), Next points LEFT (forwards) */}
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => onPageChange(safePageIndex - 1)}
          disabled={!canPrevious}
          className="size-8 p-0"
          aria-label="الصفحة السابقة"
        >
          <ChevronRight className="size-4" />
        </Button>

        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => onPageChange(safePageIndex + 1)}
          disabled={!canNext}
          className="size-8 p-0"
          aria-label="الصفحة التالية"
        >
          <ChevronLeft className="size-4" />
        </Button>
      </div>
    </nav>
  )
}
