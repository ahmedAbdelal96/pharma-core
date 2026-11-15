import type { ReactNode } from 'react'
import { ArrowDown, ArrowUp, ArrowUpDown } from 'lucide-react'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/common/components/ui/table'
import { Skeleton } from '@/common/components/ui/skeleton'
import { EmptyState } from '@/common/components/primitives/empty-state'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { cn } from '@/common/utils/cn'

export interface DataTableProps<T> {
  readonly columns: readonly ColumnDef<T>[]
  readonly data: readonly T[]
  readonly isLoading?: boolean
  readonly sort?: SortState
  readonly onSortChange?: (sort: SortState) => void
  readonly onRowClick?: (row: T) => void
  readonly emptyTitle?: string
  readonly emptyDescription?: string
  readonly emptyAction?: ReactNode
  readonly keyExtractor?: (row: T, index: number) => string | number
  readonly className?: string
}

/**
 * High-performance, RTL-native Data Table for PharmaCore.
 * Supports typed columns, sorting, loading skeletons, and row click handlers.
 */
export function DataTable<T>({
  columns,
  data,
  isLoading = false,
  sort,
  onSortChange,
  onRowClick,
  emptyTitle = 'لا توجد بيانات متاحة',
  emptyDescription = 'لم يتم العثور على أي سجلات تطابق الشروط المحددة.',
  emptyAction,
  keyExtractor,
  className,
}: DataTableProps<T>) {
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
      <Table>
        <TableHeader>
          <TableRow>
            {columns.map((col) => {
              const isSorted = sort?.columnId === col.id
              const isAsc = isSorted && sort?.direction === 'asc'
              const isDesc = isSorted && sort?.direction === 'desc'

              return (
                <TableHead
                  key={col.id}
                  style={col.width ? { width: col.width } : undefined}
                  className={cn(
                    col.align === 'center' && 'text-center',
                    col.align === 'end' && 'text-end',
                    col.sortable && 'cursor-pointer select-none hover:bg-slate-100 transition-colors'
                  )}
                  onClick={() => handleSort(col.id, col.sortable)}
                >
                  <div
                    className={cn(
                      'inline-flex items-center gap-1.5',
                      col.align === 'center' && 'justify-center',
                      col.align === 'end' && 'justify-end'
                    )}
                  >
                    <span>{col.header}</span>
                    {col.sortable && (
                      <span className="text-slate-400">
                        {isAsc ? (
                          <ArrowUp className="size-3.5 text-teal-700 font-bold" />
                        ) : isDesc ? (
                          <ArrowDown className="size-3.5 text-teal-700 font-bold" />
                        ) : (
                          <ArrowUpDown className="size-3 text-slate-300 hover:text-slate-500" />
                        )}
                      </span>
                    )}
                  </div>
                </TableHead>
              )
            })}
          </TableRow>
        </TableHeader>

        <TableBody>
          {isLoading ? (
            // Render 5 skeleton rows to prevent layout shift
            Array.from({ length: 5 }).map((_, rIdx) => (
              <TableRow key={`skeleton-row-${rIdx}`}>
                {columns.map((col) => (
                  <TableCell key={`skeleton-cell-${col.id}-${rIdx}`}>
                    <Skeleton className="h-5 w-3/4" />
                  </TableCell>
                ))}
              </TableRow>
            ))
          ) : data.length === 0 ? (
            <TableRow>
              <TableCell colSpan={columns.length} className="p-0 border-0">
                <EmptyState
                  title={emptyTitle}
                  description={emptyDescription}
                  action={emptyAction}
                  className="my-6 border-0 shadow-none"
                />
              </TableCell>
            </TableRow>
          ) : (
            data.map((row, rIdx) => {
              const key = keyExtractor ? keyExtractor(row, rIdx) : rIdx
              return (
                <TableRow
                  key={key}
                  onClick={() => onRowClick?.(row)}
                  className={cn(
                    onRowClick && 'cursor-pointer hover:bg-teal-50/40 active:bg-teal-100/50'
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
                          col.align === 'end' && 'text-end font-medium'
                        )}
                      >
                        {rendered}
                      </TableCell>
                    )
                  })}
                </TableRow>
              )
            })
          )}
        </TableBody>
      </Table>
    </div>
  )
}
