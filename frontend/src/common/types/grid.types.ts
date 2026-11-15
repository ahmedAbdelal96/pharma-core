import type { ReactNode } from 'react'

export interface ColumnDef<T> {
  id: string
  header: ReactNode
  accessorKey?: keyof T
  cell?: (props: { row: T; value: unknown; index: number }) => ReactNode
  sortable?: boolean
  align?: 'start' | 'center' | 'end'
  width?: string
  className?: string
  headerClassName?: string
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

/**
 * Backend PageRequest DTO matching C# PageRequest (1-based page).
 */
export interface BackendPageRequest {
  page: number
  pageSize: number
}

/**
 * Backend PagedResult<T> DTO matching C# PagedResult<T>.
 */
export interface BackendPagedResult<T> {
  items: readonly T[]
  totalCount: number
  page: number
  pageSize: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

