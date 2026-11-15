import { act, type ReactElement } from 'react'
import { createRoot } from 'react-dom/client'
import { describe, expect, it } from 'vitest'
import {
  Badge,
  BidiText,
  EmptyState,
  ErrorState,
  SearchField,
  FilterBar,
  Pagination,
  toPageRequest,
  fromPagedResult,
  KpiCard,
  ExpiryBadge,
  PackQuantityDisplay,
  MoneyDisplay,
  BatchDisplay,
  Combobox,
} from './index'

function renderComponent(ui: ReactElement): HTMLElement {
  const host = document.createElement('div')
  document.body.append(host)
  act(() => {
    createRoot(host).render(ui)
  })
  return host
}

describe('Reusable Pharmacy Components', () => {
  it('renders BidiText safely without crashing', () => {
    const host = renderComponent(<BidiText>Augmentin 1g</BidiText>)
    expect(host.querySelector('bdi')?.textContent).toBe('Augmentin 1g')
  })

  it('renders Badge with correct text and classes', () => {
    const host = renderComponent(
      <Badge variant="destructive" dot>
        منتهي الصلاحية
      </Badge>
    )
    expect(host.textContent).toContain('منتهي الصلاحية')
  })

  it('renders EmptyState with Arabic title and description', () => {
    const host = renderComponent(
      <EmptyState
        title="لا توجد نواقص"
        description="جميع الأصناف متوفرة بالكميات المناسبة في المخزن."
      />
    )
    expect(host.textContent).toContain('لا توجد نواقص')
    expect(host.textContent).toContain('جميع الأصناف متوفرة بالكميات المناسبة في المخزن.')
  })

  it('renders ErrorState with retry button', () => {
    let retried = false
    const host = renderComponent(
      <ErrorState
        title="فشل في الاتصال"
        onRetry={() => {
          retried = true
        }}
      />
    )
    expect(host.textContent).toContain('فشل في الاتصال')
    const button = host.querySelector('button')
    button?.click()
    expect(retried).toBe(true)
  })

  it('renders SearchField with shortcut badge', () => {
    const host = renderComponent(
      <SearchField value="" onChange={() => {}} shortcut="F2" />
    )
    expect(host.textContent).toContain('F2')
    const input = host.querySelector('input')
    expect(input?.placeholder).toContain('ابحث بالاسم التجاري')
  })

  it('renders FilterBar with active filter count', () => {
    const host = renderComponent(
      <FilterBar activeFilterCount={3} onResetFilters={() => {}}>
        <span>فلتر مخصص</span>
      </FilterBar>
    )
    expect(host.textContent).toContain('فلاتر مفعلة: 3')
    expect(host.textContent).toContain('مسح الفلاتر')
  })

  it('renders Pagination with correct Arabic ranges and pages', () => {
    const host = renderComponent(
      <Pagination
        pageIndex={0}
        pageSize={10}
        totalCount={45}
        onPageChange={() => {}}
      />
    )
    expect(host.textContent).toContain('1')
    expect(host.textContent).toContain('10')
    expect(host.textContent).toContain('45')
    expect(host.textContent).toContain('5') // totalPages
  })

  it('correctly maps to and from backend PageRequest contracts', () => {
    const pageReq = toPageRequest(2, 20)
    expect(pageReq.page).toBe(3)
    expect(pageReq.pageNumber).toBe(3)
    expect(pageReq.pageSize).toBe(20)

    const pagedState = fromPagedResult({
      items: [],
      totalCount: 50,
      page: 3,
      pageSize: 20,
      totalPages: 3,
      hasPreviousPage: true,
      hasNextPage: false,
    })
    expect(pagedState.pageIndex).toBe(2)
    expect(pagedState.pageSize).toBe(20)
    expect(pagedState.totalCount).toBe(50)
  })

  it('renders KpiCard with title, value, and trend', () => {
    const host = renderComponent(
      <KpiCard
        title="مبيعات اليوم"
        value="12,500.00 ج.م"
        change={{ value: '+15%', isPositive: true }}
      />
    )
    expect(host.textContent).toContain('مبيعات اليوم')
    expect(host.textContent).toContain('12,500.00 ج.م')
    expect(host.textContent).toContain('+15%')
  })

  it('renders ExpiryBadge with correct FEFO classification', () => {
    const host = renderComponent(<ExpiryBadge expiryDate="2024-01-01" />)
    expect(host.textContent).toContain('منتهي')
    expect(host.textContent).toContain('01/2024')
  })

  it('renders PackQuantityDisplay with box and strip breakdown', () => {
    const host = renderComponent(
      <PackQuantityDisplay totalUnits={7} unitsPerBox={3} />
    )
    expect(host.textContent).toContain('2 علبة و 1 شريط')
    expect(host.textContent).toContain('7')
  })

  it('renders MoneyDisplay with EGP currency formatting', () => {
    const host = renderComponent(<MoneyDisplay value="150.00" />)
    expect(host.textContent).toContain('ج.م')
  })

  it('renders BatchDisplay with batch number and expiry', () => {
    const host = renderComponent(
      <BatchDisplay batchNumber="BCH-99" expiryDate="2027-10-31" />
    )
    expect(host.textContent).toContain('BCH-99')
    expect(host.textContent).toContain('10/2027')
  })

  it('renders Combobox with selected item label and placeholder', () => {
    const options = [
      { value: 'tab', label: 'أقراص', description: 'أقراص بلع' },
      { value: 'syr', label: 'شراب', description: 'سوائل فموية' },
    ]
    const host = renderComponent(
      <Combobox
        options={options}
        value="tab"
        onChange={() => {}}
        placeholder="اختر الشكل..."
      />
    )
    expect(host.textContent).toContain('أقراص')
  })
})
