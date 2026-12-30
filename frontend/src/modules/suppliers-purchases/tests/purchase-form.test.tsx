import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createRoot } from 'react-dom/client'
import { act } from 'react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { PurchaseFormPage } from '../pages/PurchaseFormPage'
import { QuickProductDialog } from '@/modules/products-catalog'

function render(ui: React.ReactNode) {
  const host = document.createElement('div')
  document.body.append(host)
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return { host, element: <QueryClientProvider client={queryClient}><MemoryRouter>{ui}</MemoryRouter></QueryClientProvider> }
}

describe('fast purchase invoice screen', () => {
  beforeEach(() => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => ({
      ok: true,
      status: 200,
      headers: new Headers(),
      json: async () => url.includes('/products/units')
        ? { items: [{ id: 'unit-box', nameAr: 'علبة', lifecycle: 'Active', provenance: 'test' }], page: 1, pageSize: 100, totalCount: 1 }
        : { items: [], page: 1, pageSize: 25, totalCount: 0 },
    })))
  })
  afterEach(() => vi.unstubAllGlobals())

  it('starts with the supplier and offers only save / hold in the normal path, credit by default', async () => {
    const { host, element } = render(<PurchaseFormPage />)
    const root = createRoot(host)
    await act(async () => root.render(element))
    await act(async () => new Promise((resolve) => setTimeout(resolve, 30)))
    const text = host.textContent ?? ''
    expect(text).toContain('فاتورة شراء جديدة')
    expect(text).toContain('المورد / شركة التوزيع')
    expect(text).toContain('اختار المورد الأول')
    expect(text).toContain('تعليق الفاتورة')
    expect(text).toContain('حفظ')
    expect(text).toContain('آجل — تتسجل على حساب المورد')
    expect(text).toContain('صنف جديد مش موجود؟ ضيفه من هنا')
    expect(text).not.toContain('إرسال للمراجعة')
    expect(text).not.toContain('اعتماد الفاتورة')
    await act(async () => root.unmount())
    host.remove()
  })

  it('quick-add modal asks expiry tracking, public price and flexible units over the invoice', async () => {
    const { host, element } = render(<QuickProductDialog open onOpenChange={() => {}} initialName="صنف جديد" onCreated={() => {}} />)
    const root = createRoot(host)
    await act(async () => root.render(element))
    await act(async () => new Promise((resolve) => setTimeout(resolve, 30)))
    const text = host.textContent ?? ''
    expect(text).toContain('إضافة صنف جديد بسرعة')
    expect(text).toContain('الصنف ده بيتلاحق بتاريخ الصلاحية')
    expect(text).toContain('سعر الجمهور')
    expect(text).toContain('العبوة الأساسية')
    expect(text).toContain('ضيف وحدة أصغر')
    expect(text).toContain('حفظ الصنف ورجوع للفاتورة')
    const checkbox = host.querySelector<HTMLInputElement>('input[type="checkbox"]')
    expect(checkbox?.checked).toBe(true)
    await act(async () => root.unmount())
    host.remove()
  })
})
