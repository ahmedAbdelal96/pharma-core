import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { createRoot } from 'react-dom/client'
import { act } from 'react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { SupplierDialog } from '../components/SupplierDialog'
import { GoodsReceiptDialog } from '../components/GoodsReceiptDialog'
import { PurchaseReturnDialog } from '../components/PurchaseReturnDialog'
import type { PurchaseDocument } from '../types/purchases.types'

function renderWithProviders(ui: React.ReactNode) {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: {
        retry: false,
      },
    },
  })
  return (
    <QueryClientProvider client={queryClient}>
      <MemoryRouter>
        {ui}
      </MemoryRouter>
    </QueryClientProvider>
  )
}

const mockPurchase: PurchaseDocument = {
  id: 'purch-123',
  invoiceNumber: 'INV-2026-999',
  invoiceDate: '2026-11-24',
  supplierId: 'supp-456',
  storeLocationId: 'store-main',
  status: 'Approved',
  subtotal: 1500,
  discountTotal: 0,
  chargesTotal: 0,
  grandTotal: 1500,
  notes: 'فاتورة توريد معتمدة للتجربة',
  receiptCount: 0,
  returnCount: 0,
  concurrencyToken: 1,
  createdAtUtc: '2026-11-24T08:00:00Z',
  updatedAtUtc: '2026-11-24T08:00:00Z',
  lines: [
    {
      id: 'line-1',
      lineNumber: 1,
      catalogProductId: 'prod-panadol',
      unitDefinitionId: 'unit-box',
      quantityText: '10',
      bonusQuantityText: '2',
      receivedQuantityText: '0',
      outstandingQuantityText: '10',
      unitCost: 150,
      lineTotal: 1500,
      expiryDate: '2028-05-01',
      batchReference: 'BATCH-2028',
      packagingSnapshotJson: null,
    },
  ],
}

describe('Suppliers & Purchases Unit Tests', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockImplementation((url: string) => {
        if (url.includes('/auth/me')) {
          return Promise.resolve({
            ok: true,
            headers: new Headers(),
            json: async () => ({
              id: 'user-admin',
              displayName: 'مدير المشتريات',
              permissions: ['suppliers.view', 'suppliers.create', 'purchases.view', 'purchases.receive', 'purchases.return'],
            }),
          })
        }
        if (url.includes('/inventory/stock-identities')) {
          return Promise.resolve({
            ok: true,
            headers: new Headers(),
            json: async () => ({
              items: [],
              totalCount: 0,
              page: 1,
              pageSize: 50,
              totalPages: 0,
            }),
          })
        }
        if (url.includes('/purchases/') && url.includes('/receipts')) {
          return Promise.resolve({
            ok: true,
            headers: new Headers(),
            json: async () => ({
              items: [],
              totalCount: 0,
              page: 1,
              pageSize: 20,
              totalPages: 0,
            }),
          })
        }
        return Promise.resolve({
          ok: true,
          headers: new Headers(),
          json: async () => ({ items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 }),
        })
      })
    )
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('renders SupplierDialog for new supplier creation with authentic Arabic fields', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    await act(async () => {
      createRoot(host).render(
        renderWithProviders(
          <SupplierDialog
            open={true}
            onOpenChange={() => {}}
            supplier={null}
          />
        )
      )
    })

    expect(host.textContent).toContain('إضافة شركة توزيع / مورد جديد')
    expect(host.textContent).toContain('كود المورد')
    expect(host.textContent).toContain('اسم المورد / الشركة بالعربية')
    expect(host.textContent).toContain('إضافة المورد')
    host.remove()
  })

  it('renders GoodsReceiptDialog with outstanding quantity and receiving action', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    await act(async () => {
      createRoot(host).render(
        renderWithProviders(
          <GoodsReceiptDialog
            open={true}
            onOpenChange={() => {}}
            purchase={mockPurchase}
          />
        )
      )
    })

    expect(host.textContent).toContain('استلام بضاعة وترحيل للمخزن')
    expect(host.textContent).toContain('المتبقي للاستلام')
    expect(host.textContent).toContain('تأكيد وترحيل محضر الاستلام للمخزون')
    host.remove()
  })

  it('renders PurchaseReturnDialog with Egyptian pharmacy return reasons and controls when receipts exist', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockImplementation((url: string) => {
        if (url.includes('/purchases/') && url.includes('/receipts')) {
          return Promise.resolve({
            ok: true,
            headers: new Headers(),
            json: async () => ({
              items: [
                {
                  id: 'rec-1',
                  purchaseDocumentId: 'purch-123',
                  receiptNumber: 'REC-001',
                  status: 'Posted',
                  createdAtUtc: '2026-11-24T08:30:00Z',
                  lines: [
                    {
                      id: 'recl-1',
                      purchaseLineId: 'line-1',
                      quantityText: '5',
                      stockIdentityId: 'si-1',
                      unitDefinitionId: 'unit-box',
                    },
                  ],
                },
              ],
              totalCount: 1,
              page: 1,
              pageSize: 20,
              totalPages: 1,
            }),
          })
        }
        return Promise.resolve({
          ok: true,
          headers: new Headers(),
          json: async () => ({ items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 }),
        })
      })
    )

    const host = document.createElement('div')
    document.body.append(host)

    const root = createRoot(host)
    await act(async () => {
      root.render(
        renderWithProviders(
          <PurchaseReturnDialog
            open={true}
            onOpenChange={() => {}}
            purchase={mockPurchase}
            targetLine={mockPurchase.lines[0]}
          />
        )
      )
    })
    await act(async () => new Promise((resolve) => setTimeout(resolve, 50)))

    expect(host.textContent).toContain('تسجيل مرتجع مشتريات لشركة التوزيع')
    expect(host.textContent).toContain('سطر محضر الاستلام المعتمد')
    expect(host.textContent).toContain('أقصى كمية مسموح بإرجاعها')
    expect(host.textContent).toContain('الكمية المراد إرجاعها للمورد')
    expect(host.textContent).toContain('سبب الإرجاع للمورد')
    expect(host.textContent).toContain('تأكيد إرجاع البضاعة للمورد')
    await act(async () => root.unmount())
    host.remove()
  })
})
