import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { DiscountLimitsForm, discountLimitsSummary, validateDiscountLimits, type DiscountLimits } from '../components/DiscountLimitsForm'
import { identityApi, normalizeUser } from '../services/identity.api'

let root: Root | null = null
let host: HTMLDivElement | null = null

afterEach(() => {
  act(() => root?.unmount())
  host?.remove()
  root = null
  host = null
  vi.unstubAllGlobals()
})

function setInputValue(input: HTMLInputElement, value: string) {
  const setter = Object.getOwnPropertyDescriptor(window.HTMLInputElement.prototype, 'value')?.set
  act(() => {
    setter?.call(input, value)
    input.dispatchEvent(new Event('input', { bubbles: true }))
  })
}

describe('user sales discount limits', () => {
  it('keeps percent and amount as exact strings and treats empty as no limit', () => {
    const user = normalizeUser({
      id: 'u1',
      username: 'ahmed',
      displayName: 'أحمد',
      status: 'Active',
      isLocked: false,
      createdAtUtc: '2026-12-30T00:00:00Z',
      maxSalesDiscountPercent: 10,
      maxSalesDiscountAmountText: '50.25',
      roles: [],
      directPermissions: [],
    })
    expect(user.maxSalesDiscountPercent).toBe('10')
    expect(user.maxSalesDiscountAmount).toBe('50.25')
    expect(discountLimitsSummary(user)).toBe('لحد 10% · لحد 50.25 ج.م')
    expect(discountLimitsSummary({ maxSalesDiscountPercent: null, maxSalesDiscountAmount: null })).toBe('مفيش حد محدد')
  })

  it('validates each limit independently with a clear Arabic message', () => {
    expect(validateDiscountLimits('', '')).toBeNull()
    expect(validateDiscountLimits('10', '')).toBeNull()
    expect(validateDiscountLimits('', '50')).toBeNull()
    expect(validateDiscountLimits('101', '')).toContain('100%')
    expect(validateDiscountLimits('abc', '')).toContain('أقصى خصم بالنسبة')
    expect(validateDiscountLimits('', '-5')).toContain('أقصى خصم بالجنيه')
  })

  it('saves both limits from the user profile form and can clear them', async () => {
    const saved: DiscountLimits[] = []
    host = document.createElement('div')
    document.body.append(host)
    root = createRoot(host)
    await act(async () => {
      root?.render(
        <DiscountLimitsForm
          initial={{ maxSalesDiscountPercent: '10', maxSalesDiscountAmount: null }}
          onSave={(limits) => saved.push(limits)}
        />,
      )
    })

    const percent = host.querySelector<HTMLInputElement>('input[aria-label="أقصى خصم بالنسبة"]')
    const amount = host.querySelector<HTMLInputElement>('input[aria-label="أقصى خصم بالجنيه"]')
    expect(percent?.value).toBe('10')
    expect(amount?.value).toBe('')

    setInputValue(amount!, '50')
    const saveButton = Array.from(host.querySelectorAll('button')).find((button) => button.textContent?.includes('حفظ حدود الخصم'))
    await act(async () => saveButton?.click())
    expect(saved).toEqual([{ maxSalesDiscountPercent: '10', maxSalesDiscountAmount: '50' }])

    const clearButtons = Array.from(host.querySelectorAll('button')).filter((button) => button.textContent?.trim() === 'مسح')
    await act(async () => clearButtons[0]?.click())
    await act(async () => saveButton?.click())
    expect(saved[1]).toEqual({ maxSalesDiscountPercent: null, maxSalesDiscountAmount: '50' })
  })

  it('sends the limits as exact strings on user update', async () => {
    const bodies: Record<string, unknown>[] = []
    vi.stubGlobal(
      'fetch',
      vi.fn(async (_url: string, init?: RequestInit) => {
        bodies.push(JSON.parse(String(init?.body)) as Record<string, unknown>)
        return {
          ok: true,
          status: 200,
          headers: { get: () => null },
          json: async () => ({
            id: 'u1',
            username: 'ahmed',
            displayName: 'أحمد',
            status: 'Active',
            isLocked: false,
            createdAtUtc: '2026-12-30T00:00:00Z',
            maxSalesDiscountPercent: '10',
            maxSalesDiscountAmount: null,
            roles: [],
            directPermissions: [],
          }),
        }
      }),
    )
    await identityApi.updateUser('u1', { displayName: 'أحمد', maxSalesDiscountPercent: '10', maxSalesDiscountAmount: null })
    expect(bodies[0]).toMatchObject({ maxSalesDiscountPercent: '10', maxSalesDiscountAmount: null })
  })
})
