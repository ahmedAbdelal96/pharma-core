import { ChevronLeft, ChevronRight } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { BidiText } from './bidi-text'
import { cn } from '@/common/utils/cn'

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
 * RTL-native server-side Pagination bar.
 * Chevrons and range text respect Arabic reading direction.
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
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize))
  const startItem = totalCount === 0 ? 0 : pageIndex * pageSize + 1
  const endItem = Math.min((pageIndex + 1) * pageSize, totalCount)

  const canPrevious = pageIndex > 0
  const canNext = pageIndex < totalPages - 1

  return (
    <div
      className={cn(
        'flex flex-wrap items-center justify-between gap-4 border-t border-slate-200 bg-white px-4 py-3 text-xs text-slate-600 rounded-b-xl select-none',
        className
      )}
    >
      <div className="flex items-center gap-2">
        <span>عرض</span>
        <span className="font-semibold text-slate-900">
          <BidiText>{startItem}</BidiText> - <BidiText>{endItem}</BidiText>
        </span>
        <span>من إجمالي</span>
        <span className="font-semibold text-slate-900">
          <BidiText>{totalCount}</BidiText>
        </span>
        <span>سجل</span>

        {onPageSizeChange && (
          <div className="ms-4 flex items-center gap-1.5 border-s border-slate-200 ps-4">
            <span>لكل صفحة:</span>
            <select
              value={pageSize}
              onChange={(e) => onPageSizeChange(Number(e.target.value))}
              className="rounded-md border border-slate-200 bg-white px-2 py-1 text-xs text-slate-800 focus:border-teal-600 focus:outline-none"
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
        <span className="me-2 text-slate-500">
          صفحة <BidiText>{pageIndex + 1}</BidiText> من <BidiText>{totalPages}</BidiText>
        </span>

        {/* In RTL, Previous points RIGHT (backwards), Next points LEFT (forwards) */}
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => onPageChange(pageIndex - 1)}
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
          onClick={() => onPageChange(pageIndex + 1)}
          disabled={!canNext}
          className="size-8 p-0"
          aria-label="الصفحة التالية"
        >
          <ChevronLeft className="size-4" />
        </Button>
      </div>
    </div>
  )
}
