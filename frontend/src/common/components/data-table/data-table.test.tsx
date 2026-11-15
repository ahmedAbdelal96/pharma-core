import { describe, it, expect, vi, afterEach } from 'vitest'
import { createRoot } from 'react-dom/client'
import { act } from 'react'
import { DataTable } from './data-table'
import type { ColumnDef } from '@/common/types/grid.types'

interface SampleDrug {
  id: string
  name: string
  price: string
  stock: number
}

const columns: ColumnDef<SampleDrug>[] = [
  { id: 'name', header: 'اسم الصنف', accessorKey: 'name', sortable: true },
  { id: 'price', header: 'سعر الجمهور', accessorKey: 'price', align: 'end' },
  { id: 'stock', header: 'المخزون', accessorKey: 'stock', align: 'end' },
]

const sampleData: SampleDrug[] = [
  { id: 'd1', name: 'أوجمنتين 1 جم', price: '135.00', stock: 12 },
  { id: 'd2', name: 'بانادول إكسترا', price: '45.00', stock: 50 },
]

describe('DataTable Foundation', () => {
  afterEach(() => {
    document.body.innerHTML = ''
  })
  it('renders columns and data rows with stable row identity', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    await act(async () => {
      createRoot(host).render(
        <DataTable
          columns={columns}
          data={sampleData}
          getRowId={(row) => row.id}
        />
      )
    })

    expect(host.textContent).toContain('اسم الصنف')
    expect(host.textContent).toContain('أوجمنتين 1 جم')
    expect(host.textContent).toContain('بانادول إكسترا')

    // Verifies numeric alignment
    const priceCells = host.querySelectorAll('td.text-end')
    expect(priceCells.length).toBeGreaterThan(0)
  })

  it('triggers onSortChange with correct direction and updates aria-sort', async () => {
    const host = document.createElement('div')
    document.body.append(host)
    const handleSortChange = vi.fn()

    await act(async () => {
      createRoot(host).render(
        <DataTable
          columns={columns}
          data={sampleData}
          sort={{ columnId: 'name', direction: 'asc' }}
          onSortChange={handleSortChange}
        />
      )
    })

    const nameHeader = host.querySelector('th[aria-sort="ascending"]')
    expect(nameHeader).toBeTruthy()

    const sortButton = nameHeader?.querySelector('button')
    expect(sortButton).toBeTruthy()

    await act(async () => {
      sortButton?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    expect(handleSortChange).toHaveBeenCalledWith({
      columnId: 'name',
      direction: 'desc',
    })
  })

  it('renders loading skeletons with stable rows during fetch', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    await act(async () => {
      createRoot(host).render(
        <DataTable
          columns={columns}
          data={[]}
          isLoading={true}
          skeletonRowCount={4}
        />
      )
    })

    const rows = host.querySelectorAll('tbody tr')
    expect(rows.length).toBe(4)
    expect(host.textContent).not.toContain('أوجمنتين')
  })

  it('renders distinct empty state vs filtered empty state', async () => {
    const host = document.createElement('div')
    document.body.append(host)
    const handleResetFilters = vi.fn()

    // Normal empty state
    const root = createRoot(host)
    await act(async () => {
      root.render(
        <DataTable
          columns={columns}
          data={[]}
          isFiltered={false}
          emptyTitle="لا توجد أصناف مسجلة"
        />
      )
    })
    expect(host.textContent).toContain('لا توجد أصناف مسجلة')

    // Filtered empty state with reset button
    await act(async () => {
      root.render(
        <DataTable
          columns={columns}
          data={[]}
          isFiltered={true}
          filteredEmptyTitle="لم يتم العثور على أدوية مطابقة للبحث"
          onResetFilters={handleResetFilters}
        />
      )
    })
    expect(host.textContent).toContain('لم يتم العثور على أدوية مطابقة للبحث')

    const resetBtn = host.querySelector('tbody button')
    expect(resetBtn?.textContent).toContain('إعادة تعيين الفلاتر')

    await act(async () => {
      resetBtn?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    expect(handleResetFilters).toHaveBeenCalled()
  })

  it('renders error state with retry button when error is provided', async () => {
    const host = document.createElement('div')
    document.body.append(host)
    const handleRetry = vi.fn()

    await act(async () => {
      createRoot(host).render(
        <DataTable
          columns={columns}
          data={[]}
          error="فشل الاتصال بقاعدة بيانات الأدوية"
          onRetry={handleRetry}
        />
      )
    })

    expect(host.textContent).toContain('فشل الاتصال بقاعدة بيانات الأدوية')
    const retryBtn = host.querySelector('tbody button')
    expect(retryBtn?.textContent).toContain('إعادة المحاولة')

    await act(async () => {
      retryBtn?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    expect(handleRetry).toHaveBeenCalled()
  })
})
