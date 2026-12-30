import { afterEach, describe, expect, it, vi } from 'vitest'
import { act } from 'react'
import { createRoot } from 'react-dom/client'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { ApiError } from '@/common/api/api-error'
import { CountProductEditor } from '../components/CountProductEditor'
import { CountProductSearch } from '../components/ProductSearchCombobox'
import { InventoryCountsPage } from '../pages/InventoryCountsPage'
import { InventoryMovementsPage } from '../pages/InventoryMovementsPage'
import type { StockCountProductDetail } from '../types/inventory.types'

const units = [
  { unitDefinitionId: 'box', unitNameAr: 'علبة', levelOrder: 1, unitsPerReferenceUnit: '1' },
  { unitDefinitionId: 'strip', unitNameAr: 'شريط', levelOrder: 2, unitsPerReferenceUnit: '3' },
  { unitDefinitionId: 'tablet', unitNameAr: 'قرص', levelOrder: 3, unitsPerReferenceUnit: '30' },
]

const detail: StockCountProductDetail = {
  sessionId: 'session-1',
  catalogProductId: 'product-1',
  productNameAr: 'بنادول إكسترا',
  primaryIdentifier: '622100000001',
  storeLocationId: 'store-1',
  storeNameAr: 'الصيدلية',
  kind: 'Random',
  expiryTracked: true,
  expectedFingerprint: 'fp-1',
  units,
  lines: [
    { stockIdentityId: 'pos-1', expiryDate: '2028-05-01', batchReference: 'B1', expectedQuantityText: '2' },
    { stockIdentityId: 'pos-2', expiryDate: '2027-05-01', batchReference: null, expectedQuantityText: '2' },
    { stockIdentityId: 'pos-3', expiryDate: '2028-12-01', batchReference: null, expectedQuantityText: '2' },
  ],
  expectedTotalQuantityText: '6',
}

function setInputValue(input: HTMLInputElement, value: string) {
  const setter = Object.getOwnPropertyDescriptor(window.HTMLInputElement.prototype, 'value')?.set
  setter?.call(input, value)
  input.dispatchEvent(new Event('input', { bubbles: true }))
  input.dispatchEvent(new Event('change', { bubbles: true }))
}

function buttonByText(host: HTMLElement, text: string) {
  const button = Array.from(host.querySelectorAll('button')).find((item) =>
    item.textContent?.includes(text)
  )
  if (!button) throw new Error(`button not found: ${text}`)
  return button as HTMLButtonElement
}

async function render(ui: React.ReactNode) {
  const host = document.createElement('div')
  document.body.append(host)
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  await act(async () => {
    createRoot(host).render(
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>{ui}</MemoryRouter>
      </QueryClientProvider>
    )
  })
  return host
}

async function flush() {
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0))
  })
}

afterEach(() => {
  document.body.innerHTML = ''
  vi.unstubAllGlobals()
})

describe('CountProductEditor', () => {
  it('edits expiry lines in place with natural units, zero, add line, live total and before/after confirm', async () => {
    const onPost = vi.fn(async (_request: { expectedFingerprint: string; idempotencyKey: string; lines: Array<{ stockIdentityId: string | null; expiryDate: string | null; batchReference: string | null; components: Array<{ unitDefinitionId: string; quantityText: string }> }> }) => ({
      sessionId: 'session-1',
      catalogProductId: 'product-1',
      productNameAr: 'بنادول إكسترا',
      lines: [],
      progress: null,
    }))
    const onSaved = vi.fn()
    const host = await render(
      <CountProductEditor
        detail={detail}
        canPerform
        onPost={onPost}
        onRefetchDetail={async () => detail}
        onSaved={onSaved}
        onClose={() => {}}
      />
    )

    expect(host.textContent).toContain('بيتحسب بالصلاحية')
    expect(host.textContent).toContain('الإجمالي اللي عدّيته')
    expect(host.textContent).toContain('6 علبة')

    // السطر التالت مش موجود على الرف: صفره، والسطر الأول 3 علب و2 شريط و4 أقراص
    const boxInputs = Array.from(host.querySelectorAll<HTMLInputElement>('input[aria-label^="علبة في سطر"]'))
    expect(boxInputs).toHaveLength(3)
    await act(async () => setInputValue(boxInputs[2], '0'))
    await act(async () => setInputValue(boxInputs[0], '3'))
    const stripInput = host.querySelector<HTMLInputElement>('input[aria-label="شريط في سطر 1"]')!
    const tabletInput = host.querySelector<HTMLInputElement>('input[aria-label="قرص في سطر 1"]')!
    await act(async () => setInputValue(stripInput, '2'))
    await act(async () => setInputValue(tabletInput, '4'))
    expect(host.textContent).toContain('3 علبة و 2 شريط و 4 قرص')

    // إضافة سطر صلاحية جديد وتعديل صلاحيته في نفس السطر
    await act(async () => buttonByText(host, 'إضافة سطر صلاحية').click())
    const dateInputs = Array.from(host.querySelectorAll<HTMLInputElement>('input[type="date"]'))
    expect(dateInputs).toHaveLength(4)
    await act(async () => setInputValue(dateInputs[3], '2029-01-15'))
    const newBox = host.querySelector<HTMLInputElement>('input[aria-label="علبة في سطر 4"]')!
    await act(async () => setInputValue(newBox, '1'))

    await act(async () => buttonByText(host, 'حفظ الصنف').click())
    expect(host.textContent).toContain('تأكيد جرد: بنادول إكسترا')
    expect(host.textContent).toContain('كان 2 علبة ← بقى 3 علبة و 2 شريط و 4 قرص')
    expect(host.textContent).toContain('كان 6 علبة')

    await act(async () => buttonByText(host, 'تأكيد وحفظ الصنف').click())
    await flush()
    expect(onPost).toHaveBeenCalledTimes(1)
    const request = onPost.mock.calls[0]![0]
    expect(request.expectedFingerprint).toBe('fp-1')
    expect(request.idempotencyKey).toBeTruthy()
    expect(request.lines).toHaveLength(4)
    expect(request.lines[0]).toEqual({
      stockIdentityId: 'pos-1',
      expiryDate: '2028-05-01',
      batchReference: 'B1',
      components: [
        { unitDefinitionId: 'box', quantityText: '3' },
        { unitDefinitionId: 'strip', quantityText: '2' },
        { unitDefinitionId: 'tablet', quantityText: '4' },
      ],
    })
    expect(request.lines[2].components[0].quantityText).toBe('0')
    expect(request.lines[3]).toMatchObject({ stockIdentityId: null, expiryDate: '2029-01-15' })
    expect(onSaved).toHaveBeenCalledTimes(1)
  })

  it('blocks saving an expiry-tracked line without expiry date', async () => {
    const host = await render(
      <CountProductEditor
        detail={detail}
        canPerform
        onPost={vi.fn()}
        onRefetchDetail={async () => detail}
        onSaved={() => {}}
        onClose={() => {}}
      />
    )
    await act(async () => buttonByText(host, 'إضافة سطر صلاحية').click())
    await act(async () => buttonByText(host, 'حفظ الصنف').click())
    expect(host.textContent).toContain('السطر ده ناقص تاريخ الصلاحية')
    expect(host.textContent).not.toContain('تأكيد وحفظ الصنف')
  })

  it('on stock conflict shows refreshed before values and re-confirms with the new fingerprint', async () => {
    const refreshed: StockCountProductDetail = {
      ...detail,
      expectedFingerprint: 'fp-2',
      expectedTotalQuantityText: '5',
      lines: [
        { stockIdentityId: 'pos-1', expiryDate: '2028-05-01', batchReference: 'B1', expectedQuantityText: '1' },
        { stockIdentityId: 'pos-2', expiryDate: '2027-05-01', batchReference: null, expectedQuantityText: '2' },
        { stockIdentityId: 'pos-3', expiryDate: '2028-12-01', batchReference: null, expectedQuantityText: '2' },
      ],
    }
    const onPost = vi
      .fn()
      .mockRejectedValueOnce(
        new ApiError(409, { title: 'conflict', detail: 'اتغير الرصيد', currentProduct: refreshed })
      )
      .mockResolvedValueOnce({
        sessionId: 'session-1',
        catalogProductId: 'product-1',
        productNameAr: 'بنادول إكسترا',
        lines: [],
        progress: null,
      })
    const onSaved = vi.fn()
    const host = await render(
      <CountProductEditor
        detail={detail}
        canPerform
        onPost={onPost}
        onRefetchDetail={async () => refreshed}
        onSaved={onSaved}
        onClose={() => {}}
      />
    )

    await act(async () => buttonByText(host, 'حفظ الصنف').click())
    await act(async () => buttonByText(host, 'تأكيد وحفظ الصنف').click())
    await flush()

    expect(host.textContent).toContain('الرصيد اتغير وانت بتجرد')
    expect(host.textContent).toContain('كان 1 علبة ← بقى 2 علبة')
    expect(host.textContent).toContain('كان 5 علبة')

    await act(async () => buttonByText(host, 'تأكيد وحفظ الصنف').click())
    await flush()
    expect(onPost).toHaveBeenCalledTimes(2)
    expect(onPost.mock.calls[1][0].expectedFingerprint).toBe('fp-2')
    expect(onPost.mock.calls[1][0].idempotencyKey).not.toBe(onPost.mock.calls[0][0].idempotencyKey)
    expect(onSaved).toHaveBeenCalledTimes(1)
  })
})

describe('InventoryCountsPage create kind', () => {
  it('sends kind Full when full count is chosen', async () => {
    const calls: { url: string; body?: string }[] = []
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        calls.push({ url: String(url), body: init?.body as string | undefined })
        const json = async () => {
          if (String(url).includes('/auth/me')) {
            return { id: 'u1', displayName: 'أحمد', permissions: ['inventory.count.perform', 'inventory.count.view'] }
          }
          if (String(url).includes('/inventory/stores')) {
            return {
              items: [{ id: 'store-1', code: 'MAIN', nameAr: 'الصيدلية', lifecycle: 'Active', isPrimary: true, createdAtUtc: '', updatedAtUtc: '', concurrencyToken: 1 }],
              totalCount: 1, page: 1, pageSize: 100, totalPages: 1,
            }
          }
          if (String(url).includes('/inventory/count-sessions') && init?.method === 'POST') {
            return { id: 'session-9', storeLocationId: 'store-1', kind: 'Full', status: 'InProgress', lines: [], lineCount: 0, linesPage: 1, linesPageSize: 25, linesTotalPages: 0, createdAtUtc: '2026-12-30T00:00:00Z', updatedAtUtc: '2026-12-30T00:00:00Z', concurrencyToken: 1 }
          }
          return { items: [], totalCount: 0, page: 1, pageSize: 25, totalPages: 0 }
        }
        return { ok: true, headers: new Headers(), json }
      })
    )

    const host = await render(
      <Routes>
        <Route path="/" element={<InventoryCountsPage />} />
        <Route path="/inventory/counts/:id" element={<div>شاشة الجرد</div>} />
      </Routes>
    )
    await flush()
    await act(async () => buttonByText(host, 'بدء جلسة جرد جديدة').click())
    expect(host.textContent).toContain('جرد عشوائي')
    expect(host.textContent).toContain('جرد كامل')
    await act(async () => buttonByText(host, 'جرد كامل').click())
    await act(async () => buttonByText(host, 'بدء الجرد الآن').click())
    await flush()

    const createCall = calls.find((call) => call.url.includes('/inventory/count-sessions') && call.body)
    expect(createCall).toBeTruthy()
    expect(JSON.parse(createCall!.body!)).toMatchObject({ storeLocationId: 'store-1', kind: 'Full' })
  })
})

describe('InventoryMovementsPage product movement', () => {
  it('shows before/after, actor, expiry, batch and unit for the product from the link', async () => {
    const urls: string[] = []
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        urls.push(String(url))
        const json = async () => {
          if (String(url).includes('/auth/me')) {
            return { id: 'u1', displayName: 'أحمد', permissions: ['inventory.history.view'] }
          }
          if (String(url).includes('/inventory/movements')) {
            return {
              items: [
                {
                  id: 'mov-1', stockIdentityId: 'pos-1', catalogProductId: 'product-1',
                  productNameAr: 'بنادول إكسترا', productPrimaryIdentifier: '622100000001',
                  unitNameAr: 'علبة', expiryDate: '2028-05-01', batchReference: 'B1',
                  actorName: 'محمود', beforeQuantityDisplay: '6 علبة', afterQuantityDisplay: '4 علبة',
                  storeLocationId: 'store-1', unitDefinitionId: 'box', quantity: '-2',
                  quantityDisplay: '-2', movementType: 'StockCount', state: 'Posted',
                  sourceModule: 'Inventory', sourceDocumentId: 'session-1', postingVersion: 1,
                  idempotencyKey: 'k1', reason: 'جرد عشوائي',
                  effectiveAtUtc: '2026-12-30T00:00:00Z', createdAtUtc: '2026-12-30T00:00:00Z',
                },
              ],
              totalCount: 1, page: 1, pageSize: 25, totalPages: 1,
            }
          }
          return { items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 0 }
        }
        return { ok: true, headers: new Headers(), json }
      })
    )

    const host = document.createElement('div')
    document.body.append(host)
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    await act(async () => {
      createRoot(host).render(
        <QueryClientProvider client={queryClient}>
          <MemoryRouter initialEntries={['/inventory/movements?catalogProductId=product-1&productName=بنادول']}>
            <Routes>
              <Route path="/inventory/movements" element={<InventoryMovementsPage />} />
            </Routes>
          </MemoryRouter>
        </QueryClientProvider>
      )
    })
    await flush()
    await flush()

    expect(urls.some((url) => url.includes('catalogProductId=product-1'))).toBe(true)
    expect(host.textContent).toContain('بنادول إكسترا')
    expect(host.textContent).toContain('كان 6 علبة ← بقى 4 علبة')
    expect(host.textContent).toContain('محمود')
    expect(host.textContent).toContain('تشغيلة: B1')
    expect(host.textContent).toContain('الوحدة: علبة')
    expect(host.textContent).toContain('جرد')
  })
})

function dispatchScan(target: Element, value: string, start = 5000) {
  ;[...value].forEach((char, index) => {
    const event = new KeyboardEvent('keydown', { key: char, code: `Digit${char}`, bubbles: true, cancelable: true })
    Object.defineProperty(event, 'timeStamp', { value: start + index * 10 })
    target.dispatchEvent(event)
  })
  const enter = new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', bubbles: true, cancelable: true })
  Object.defineProperty(enter, 'timeStamp', { value: start + value.length * 10 })
  target.dispatchEvent(enter)
}

describe('CountProductSearch hidden scanner capture', () => {
  it('scan with focus on a button selects the item for counting', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => ({
      ok: true,
      status: 200,
      headers: new Headers(),
      json: async () => ({
        items: [{ productId: 'product-1', nameAr: 'بنادول إكسترا', primaryIdentifier: '622100000001' }],
        page: 1, pageSize: 20, totalCount: 1,
      }),
    })))
    const onSelect = vi.fn()
    const host = await render(
      <div>
        <CountProductSearch onSelect={onSelect} />
        <button type="button">حفظ الجرد</button>
      </div>
    )
    const button = buttonByText(host, 'حفظ الجرد')
    button.focus()
    await act(async () => dispatchScan(button, '622100000001'))
    await flush()
    await flush()
    expect(onSelect).toHaveBeenCalledTimes(1)
    expect(onSelect).toHaveBeenCalledWith(expect.objectContaining({ catalogProductId: 'product-1' }))
  })
})
