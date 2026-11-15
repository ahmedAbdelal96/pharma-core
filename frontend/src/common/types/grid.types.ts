import type { ReactNode } from 'react'

export interface ColumnDef<T> {
  id: string
  header: ReactNode
  accessorKey?: keyof T
  cell?: (props: { row: T; value: unknown; index: number }) => ReactNode
  sortable?: boolean
  align?: 'start' | 'center' | 'end'
  width?: string
}

export type SortDirection = 'asc' | 'desc'

export interface SortState {
  columnId: string
  direction: SortDirection
}

export interface PaginationState {
  pageIndex: number
  pageSize: number
  totalCount: number
}
