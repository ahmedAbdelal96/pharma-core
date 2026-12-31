import { Fragment, type ReactNode } from 'react'
import { ArrowDown, ArrowUp, ArrowUpDown, FilterX } from 'lucide-react'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/common/components/ui/table'
import { Skeleton } from '@/common/components/ui/skeleton'
import { EmptyState } from '@/common/components/primitives/empty-state'
import { ErrorState } from '@/common/components/primitives/error-state'
import { Button } from '@/common/components/ui/button'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { cn } from '@/common/utils/cn'

export interface DataTableProps<T> {
  readonly columns: readonly ColumnDef<T>[]
  readonly data: readonly T[]
  readonly isLoading?: boolean
  readonly error?: Error | string | null
  readonly onRetry?: () => void
  readonly sort?: SortState
  readonly onSortChange?: (sort: SortState) => void
  readonly onRowClick?: (row: T) => void
  readonly isFiltered?: boolean
  readonly emptyTitle?: string
  readonly emptyDescription?: string
  readonly emptyAction?: ReactNode
  readonly filteredEmptyTitle?: string
  readonly filteredEmptyDescription?: string
  readonly onResetFilters?: () => void
  readonly getRowId?: (row: T, index: number) => string | number
  readonly keyExtractor?: (row: T, index: number) => string | number
  readonly className?: string
  readonly containerClassName?: string
  readonly stickyHeader?: boolean
  readonly skeletonRowCount?: number
  readonly tableLayout?: 'auto' | 'fixed'
  readonly density?: 'compact' | 'normal'
  readonly expandedRowIds?: ReadonlySet<string | number>
  readonly renderExpandedRow?: (row: T) => ReactNode
}

/**
 * Production-ready, RTL-native Data Table for PharmaCore.
 * Supports typed columns, required stable row identity, server-side sorting with ARIA,
 * loading skeletons with stable row heights, distinct empty vs filtered states,
 * error state with retry, and responsive horizontal scrolling.
 */
export function DataTable<T>({
  columns,
  data,
  isLoading = false,
  error = null,
  onRetry,
  sort,
  onSortChange,
  onRowClick,
  isFiltered = false,
  emptyTitle = 'لا توجد بيانات متاحة',
  emptyDescription = 'لم يتم العثور على أي سجلات.',
  emptyAction,
  filteredEmptyTitle = 'لا توجد نتائج مطابقة لخيارات البحث',
  filteredEmptyDescription = 'جرّب تعديل مصطلحات البحث أو إعادة ضبط الفلاتر المحددة.',
  onResetFilters,
  getRowId,
  keyExtractor,
  className,
  containerClassName,
  stickyHeader = false,
  skeletonRowCount = 5,
  tableLayout = 'auto',
  density = 'compact',
  expandedRowIds,
  renderExpandedRow,
}: DataTableProps<T>) {
  const getRowKey = getRowId ?? keyExtractor ?? ((row: T, idx: number) => {
    if (typeof row === 'object' && row !== null && 'id' in row) {
      return (row as { id: string | number }).id
    }
    return idx
  })

  const handleSort = (columnId: string, sortable?: boolean) => {
    if (!sortable || !onSortChange) return

    if (sort?.columnId === columnId) {
      onSortChange({
        columnId,
        direction: sort.direction === 'asc' ? 'desc' : 'asc',
      })
    } else {
      onSortChange({
        columnId,
        direction: 'asc',
      })
    }
  }

  return (
    <div className={cn('w-full flex flex-col space-y-4', className)}>
      <div className={cn('relative w-full overflow-x-auto rounded-xl border border-border bg-card shadow-xs', containerClassName)}>
        <Table className={cn(tableLayout === 'fixed' && 'table-fixed')}>
          <TableHeader className={cn(stickyHeader && 'sticky top-0 z-10 bg-muted/95 backdrop-blur-xs shadow-[0_1px_0_0_var(--border)]')}>
            <TableRow className="border-b border-border bg-muted/50 hover:bg-muted/50">
              {columns.map((col) => {
                const isSorted = sort?.columnId === col.id
                const isAsc = isSorted && sort?.direction === 'asc'
                const isDesc = isSorted && sort?.direction === 'desc'
                const sortAria = isSorted
                  ? (isAsc ? 'ascending' : 'descending')
                  : col.sortable ? 'none' : undefined

                const content = (
                  <div
                    className={cn(
                      'inline-flex items-center gap-1.5',
                      col.align === 'center' && 'justify-center',
                      col.align === 'end' && 'justify-end'
                    )}
                  >
                    <span>{col.header}</span>
                    {col.sortable && (
                      <span className="shrink-0">
                        {isAsc ? (
                          <ArrowUp className="size-3.5 text-primary font-bold" />
                        ) : isDesc ? (
                          <ArrowDown className="size-3.5 text-primary font-bold" />
                        ) : (
                          <ArrowUpDown className="size-3 text-muted-foreground/40 group-hover:text-muted-foreground" />
                        )}
                      </span>
                    )}
                  </div>
                )

                return (
                  <TableHead
                    key={col.id}
                    style={col.width ? { width: col.width } : undefined}
                    aria-sort={sortAria}
                    className={cn(
                      col.align === 'center' && 'text-center',
                      col.align === 'end' && 'text-end',
                      col.headerClassName
                    )}
                  >
                    {col.sortable ? (
                      <button
                        type="button"
                        onClick={() => handleSort(col.id, col.sortable)}
                        className={cn(
                          'group flex w-full items-center rounded-md p-1 transition-colors select-none',
                          'focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
                          col.align === 'center' && 'justify-center',
                          col.align === 'end' && 'justify-end'
                        )}
                        aria-label={`ترتيب حسب ${typeof col.header === 'string' ? col.header : col.id}`}
                      >
                        {content}
                      </button>
                    ) : (
                      content
                    )}
                  </TableHead>
                )
              })}
            </TableRow>
          </TableHeader>

          <TableBody>
            {isLoading ? (
              Array.from({ length: skeletonRowCount }).map((_, rIdx) => (
                <TableRow key={`skeleton-row-${rIdx}`} className={density === 'compact' ? 'h-9' : 'h-11'}>
                  {columns.map((col) => (
                    <TableCell key={`skeleton-cell-${col.id}-${rIdx}`}>
                      <Skeleton className="h-3.5 w-3/4" />
                    </TableCell>
                  ))}
                </TableRow>
              ))
            ) : error ? (
              <TableRow>
                <TableCell colSpan={columns.length} className="p-0 border-0">
                  <ErrorState
                    title="تعذر تحميل البيانات"
                    message={typeof error === 'string' ? error : error.message}
                    onRetry={onRetry}
                    className="my-4 border-0 shadow-none bg-transparent"
                  />
                </TableCell>
              </TableRow>
            ) : data.length === 0 ? (
              <TableRow>
                <TableCell colSpan={columns.length} className="p-0 border-0">
                  {isFiltered ? (
                    <EmptyState
                      title={filteredEmptyTitle}
                      description={filteredEmptyDescription}
                      action={
                        onResetFilters ? (
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            onClick={onResetFilters}
                            className="gap-2"
                          >
                            <FilterX className="size-4" />
                            <span>إعادة تعيين الفلاتر</span>
                          </Button>
                        ) : undefined
                      }
                      className="my-6 border-0 shadow-none bg-transparent"
                    />
                  ) : (
                    <EmptyState
                      title={emptyTitle}
                      description={emptyDescription}
                      action={emptyAction}
                      className="my-6 border-0 shadow-none bg-transparent"
                    />
                  )}
                </TableCell>
              </TableRow>
            ) : (
              data.map((row, rIdx) => {
                const key = getRowKey(row, rIdx)
                return (
                  <Fragment key={key}>
                  <TableRow
                    onClick={() => onRowClick?.(row)}
                    className={cn(
                      'transition-colors',
                      density === 'compact' ? 'h-9.5' : 'h-11',
                      onRowClick && 'cursor-pointer hover:bg-muted/50 active:bg-muted'
                    )}
                  >
                    {columns.map((col) => {
                      const rawValue = col.accessorKey ? row[col.accessorKey] : undefined
                      const rendered = col.cell
                        ? col.cell({ row, value: rawValue, index: rIdx })
                        : (rawValue as ReactNode)

                      return (
                        <TableCell
                          key={col.id}
                          className={cn(
                            col.align === 'center' && 'text-center',
                            col.align === 'end' && 'text-end tabular-nums font-medium',
                            col.className
                          )}
                        >
                          {rendered}
                        </TableCell>
                      )
                    })}
                  </TableRow>
                  {expandedRowIds?.has(key) && renderExpandedRow && <TableRow className="bg-muted/20 hover:bg-muted/20"><TableCell colSpan={columns.length} className="p-2 sm:p-3">{renderExpandedRow(row)}</TableCell></TableRow>}
                  </Fragment>
                )
              })
            )}
          </TableBody>
        </Table>
      </div>
    </div>
  )
}
