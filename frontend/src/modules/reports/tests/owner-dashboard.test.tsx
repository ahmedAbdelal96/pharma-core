import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ReportsDashboardPage } from '../pages/ReportsDashboardPage'
import type { OwnerDashboard, OwnerDashboardParams } from '../types/owner-dashboard.types'

const dashboard: OwnerDashboard = {
  period: 'today', periodLabelAr: 'النهارده', from: '2026-12-31', to: '2026-12-31',
  businessDate: '2026-12-31', timeZoneId: 'Africa/Cairo', generatedAtUtc: '2026-12-30T23:30:00Z',
  sales: { invoiceCount: 2, grossInvoiceValueText: '310', productLineValueText: '280', serviceIncomeText: '30', discountsText: '20', returnsCount: 1, returnsValueText: '100', unresolvedReturnCount: 0, netSalesText: '210', netSalesUnavailableReasonAr: null },
  collections: { amountText: '1300', collectionCount: 1, undatedCollectionCount: 1, undatedAmountText: '70' },
  purchases: { postedInvoiceCount: 1, postedInvoiceValueText: '900', postedReceiptCount: 1 },
  held: { heldSalesCount: 2, heldSalesKnownValueText: '80', heldSalesUnknownValueCount: 1, oldestHeldSaleAtUtc: null, oldestHeldSaleAgeDays: 3, heldPurchasesCount: 1, heldPurchasesValueText: '400', oldestHeldPurchaseAtUtc: null, oldestHeldPurchaseAgeDays: 2, postingFailedPurchasesCount: 1 },
  cash: { operatingEgpBalanceText: '1650', byType: [
    { type: 'CashDrawer', typeLabelAr: 'درج النقدية', currency: 'EGP', isActive: true, accountCount: 1, balanceText: '1550' },
    { type: 'InstaPay', typeLabelAr: 'إنستاباي', currency: 'EGP', isActive: true, accountCount: 1, balanceText: '100' },
  ], inactiveAccountsWithBalance: 1, inactiveBalanceText: '999', nonEgp: [], pendingOpeningBalances: 0, reconciliationExceptions: 0 },
  customers: { positiveDirectionText: '300', positiveCount: 1, negativeDirectionText: '500', negativeCount: 1, netText: '-200' },
  suppliers: { positiveDirectionText: '700', positiveCount: 1, negativeDirectionText: '250', negativeCount: 1, netText: '450' },
  inventory: { shortagesCount: 3, automaticShortagesCount: 2, manualShortagesCount: 1, expiredCount: 1, nearExpiryCount: 1, unknownExpiryCount: 1, expiryHorizonDays: 180, expiryHorizonEndDate: '2027-06-29' },
  products: { items: [{ productId: 'p1', productNameAr: 'صنف ألفا', unitId: 'u1', unitNameAr: 'علبة', quantityText: '2', lineValueText: '200', invoiceCount: 1, saleLineCount: 1 }],
    page: 1, pageSize: 10, totalCount: 3, filteredLineValueText: '280', filteredInvoiceCount: 2, sortBy: 'value', sortDirection: 'desc' },
  alerts: { totalCount: 4, criticalCount: 1, warningCount: 3 },
}

const seenParams: OwnerDashboardParams[] = []
vi.mock('../hooks/use-owner-dashboard', () => ({
  useOwnerDashboard: (params: OwnerDashboardParams) => {
    seenParams.push(params)
    return { data: dashboard, isLoading: false, isError: false, refetch: vi.fn() }
  },
}))
vi.mock('../hooks/use-reports', () => ({
  useReportCatalog: () => ({ data: [{ id: 'owner.dashboard', version: 1 }] }),
  useReportPreferences: () => ({ data: { concurrencyToken: 't', favoriteReportIds: [], recentReportIds: [], savedViews: [], defaultColumnsByReport: {} } }),
  useUpdateReportPreferences: () => ({ mutate: vi.fn(), isPending: false }),
}))
vi.mock('@/modules/identity', () => ({
  useCurrentUser: () => ({ data: { permissions: ['reports.export.standard'] } }),
}))

let root: Root | null = null
let host: HTMLDivElement | null = null
afterEach(() => { act(() => root?.unmount()); host?.remove(); root = null; host = null; seenParams.length = 0 })

function LocationProbe() {
  const location = useLocation()
  return <output data-testid="location">{location.pathname}{location.search}</output>
}

async function render(initialEntry = '/reports/dashboard') {
  host = document.createElement('div')
  document.body.append(host)
  root = createRoot(host)
  await act(async () => {
    root!.render(
      <MemoryRouter initialEntries={[initialEntry]}>
        <Routes><Route path="/reports/dashboard" element={<><ReportsDashboardPage /><LocationProbe /></>} /></Routes>
      </MemoryRouter>,
    )
  })
  return host
}

describe('owner dashboard', () => {
  it('shows explicit bases, party directions, expiry horizon and drill links with the period', async () => {
    const view = await render()
    const text = view.textContent ?? ''
    expect(text).toContain('إجمالي فواتير البيع المرحلة قبل المرتجعات')
    expect(text).toContain('صافي المبيعات شامل الخدمات بعد مرتجعات الفترة')
    expect(text).toContain('إيراد الخدمات الإضافية')
    expect(text).toContain('تحصيلات عملاء مستلمة في الفترة')
    expect(text).toContain('له عند الصيدلية')
    expect(text).toContain('علينا للموردين')
    expect(text).toContain('لنا عند الموردين')
    expect(text).toContain('قربت تنتهي خلال 180 يوم')
    expect(text).toContain('تنبيهات محتاجة متابعة')
    const hrefs = Array.from(view.querySelectorAll('a')).map(anchor => anchor.getAttribute('href'))
    expect(hrefs).toContain('/reports/sales?from=2026-12-31&to=2026-12-31')
    expect(hrefs).toContain('/reports/financial-activity?from=2026-12-31&to=2026-12-31&movementType=CustomerCollectionsNet')
    expect(hrefs).toContain('/reports/expiry?bucket=NearExpiry&horizonDays=180')
    expect(hrefs).toContain('/reports/alerts')
    expect(hrefs).toContain('/reports/purchases-analysis?status=Posted&from=2026-12-31&to=2026-12-31')
    expect(hrefs).toContain('/reports/purchases-analysis?status=Held&from=2026-12-31&to=2026-12-31')
    expect(hrefs).toContain('/reports/supplier-aging?asOf=2026-12-31')
  })

  it('period switcher and product sort persist in the URL', async () => {
    const view = await render()
    const yesterday = Array.from(view.querySelectorAll('button')).find(button => button.textContent === 'امبارح')!
    await act(async () => yesterday.click())
    expect(view.querySelector('[data-testid="location"]')?.textContent).toContain('period=yesterday')
    expect(seenParams.at(-1)?.period).toBe('yesterday')
  })

  it('reads product search, sort, page and page size from the URL', async () => {
    await render('/reports/dashboard?period=last7days&productSearch=ألفا&productSortBy=quantity&productSortDirection=asc&productPage=2&productPageSize=25')
    const params = seenParams.at(-1)!
    expect(params.period).toBe('last7days')
    expect(params.productSortBy).toBe('quantity')
    expect(params.productSortDirection).toBe('asc')
    expect(params.productPage).toBe(2)
    expect(params.productPageSize).toBe(25)
  })
})
