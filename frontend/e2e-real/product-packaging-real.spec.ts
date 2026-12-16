import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'

test('real Chromium creates, approves, previews, and reads packaging through API/PostgreSQL', async ({ page }) => {
  await loginOwner(page)
  const suffix = Date.now()
  const boxName = `علبة حقيقية ${suffix}`
  const stripName = `شريط حقيقي ${suffix}`
  const tabletName = `قرص حقيقي ${suffix}`

  const seeded = await page.evaluate(async ({ boxName, stripName, tabletName, suffix }) => {
    const post = async <T>(path: string, body: unknown) => {
      const response = await fetch(path, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) })
      if (!response.ok) throw new Error(`${path} returned ${response.status}`)
      return await response.json() as T
    }
    const [box, strip, tablet] = await Promise.all([
      post<{ id: string }>('/api/products/units', { nameAr: boxName, nameEn: `Real Box ${suffix}`, code: `REAL_BOX_${suffix}` }),
      post<{ id: string }>('/api/products/units', { nameAr: stripName, nameEn: `Real Strip ${suffix}`, code: `REAL_STRIP_${suffix}` }),
      post<{ id: string }>('/api/products/units', { nameAr: tabletName, nameEn: `Real Tablet ${suffix}`, code: `REAL_TABLET_${suffix}` }),
    ])
    const product = await post<{ id: string }>('/api/products', { nameAr: `صنف عبوة حقيقي ${suffix}`, nameEn: `Real Packaging Product ${suffix}`, identifiers: [] })
    return { productId: product.id, units: [box.id, strip.id, tablet.id] }
  }, { boxName, stripName, tabletName, suffix })

  await page.goto(`/products/${seeded.productId}/packaging`)
  await expect(page.getByRole('heading', { name: /^تعريف العبوة —/ })).toBeVisible()

  const unitSelectors = page.getByRole('combobox')
  for (const [index, name] of [boxName, stripName, tabletName].entries()) {
    await unitSelectors.nth(index).click()
    await page.getByRole('option').filter({ hasText: name }).click()
    if (index < 2) await page.getByRole('button', { name: 'إضافة مستوى' }).click()
  }

  const numericInputs = page.locator('input[type="number"]')
  await numericInputs.nth(1).fill('3')
  await numericInputs.nth(2).fill('30')
  await page.getByRole('button', { name: 'حفظ كمسودة' }).click()
  await expect(page.getByText('مسودة', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('v1', { exact: true }).first()).toBeVisible()

  await page.getByRole('button', { name: 'اعتماد الإصدار' }).click()
  await page.getByRole('dialog').locator('input').fill('اختبار قبول حقيقي للتحويل والإصدار المعتمد')
  await page.getByRole('button', { name: 'تأكيد الاعتماد' }).click()
  await expect(page.getByText('معتمدة', { exact: true }).first()).toBeVisible()

  await page.getByRole('button', { name: 'احسب بدقة' }).click()
  await expect(page.getByText('3', { exact: true }).last()).toBeVisible()

  const inventory = await page.evaluate(async (productId) => {
    const response = await fetch(`/api/inventory/stock/${productId}`, { credentials: 'include' })
    if (!response.ok) throw new Error(`inventory returned ${response.status}`)
    return await response.json() as { item: { stockStatus: string; quantity: string | null }; approvedPackaging?: { versionNumber: number; levels: Array<{ unitsPerReferenceUnit: string }> } }
  }, seeded.productId)
  expect(inventory.item.stockStatus).toBe('NOT_ESTABLISHED')
  expect(inventory.item.quantity).toBeNull()
  expect(inventory.approvedPackaging?.versionNumber).toBe(1)
  expect(inventory.approvedPackaging?.levels.map((level) => level.unitsPerReferenceUnit)).toEqual(['1', '3', '30'])
})
