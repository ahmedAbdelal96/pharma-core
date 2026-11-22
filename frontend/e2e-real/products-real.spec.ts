import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'

test('real Chromium creates, reloads, edits, resolves ambiguity, and enforces product permissions', async ({ page }) => {
  await loginOwner(page)
  const suffix = Date.now()
  const firstName = `صنف اختبار ${suffix}`
  const secondName = `صنف متكرر ${suffix}`
  const barcode = `00${suffix}`

  await page.goto('/products/new')
  await page.getByLabel('اسم الصنف بالعربية').fill(firstName)
  await page.getByLabel('الاسم بالإنجليزية').fill(`PharmaCore Product ${suffix}`)
  await page.getByRole('button', { name: 'إضافة معرّف' }).click()
  await page.getByLabel('القيمة').fill(barcode)
  await page.getByRole('button', { name: 'حفظ الصنف' }).click()
  await expect(page).toHaveURL(/\/products\/[0-9a-f-]+$/)
  const firstProductUrl = page.url()
  const firstProductId = firstProductUrl.split('/').pop()!
  await expect(page.getByRole('heading', { name: firstName })).toBeVisible()
  await page.reload()
  await expect(page.getByRole('heading', { name: firstName })).toBeVisible()

  await page.getByRole('button', { name: 'تعديل بيانات الصنف' }).click()
  await page.getByLabel('ملاحظات الصنف').fill('تعديل واقعي موثق من اختبار Chromium.')
  await page.getByRole('button', { name: 'حفظ التعديلات' }).click()
  await expect(page).toHaveURL(new RegExp(`/products/${firstProductId}$`))
  await expect(page.getByText('تعديل واقعي موثق من اختبار Chromium.')).toBeVisible()

  await page.goto('/products/new')
  await page.getByLabel('اسم الصنف بالعربية').fill(secondName)
  await page.getByRole('button', { name: 'إضافة معرّف' }).click()
  await page.getByLabel('القيمة').fill(barcode)
  await page.getByRole('button', { name: 'حفظ الصنف' }).click()
  await expect(page).toHaveURL(/\/products\/[0-9a-f-]+$/)

  await page.goto('/products')
  await page.locator('#product-barcode-resolve').fill(barcode)
  await page.locator('#product-barcode-resolve').press('Enter')
  await expect(page.getByRole('dialog')).toContainText('الباركود مرتبط بأكثر من صنف')
  await expect(page.getByRole('dialog')).toContainText(firstName)
  await expect(page.getByRole('dialog')).toContainText(secondName)
  await page.getByRole('button', { name: 'إلغاء' }).click()

  await page.goto(`/products/${firstProductId}`)
  await page.getByRole('tab', { name: 'سجل التدقيق' }).click()
  await expect(page.getByText('PRODUCT_CREATED')).toBeVisible()

  const securityResults = await page.evaluate(async (productId) => {
    const permissions = await (await fetch('/api/roles/permissions')).json() as Array<{ id: string; code: string }>
    const me = await (await fetch('/api/auth/me')).json() as { userId: string }
    const editPermission = permissions.find((permission) => permission.code === 'products.edit')!
    const product = await (await fetch(`/api/products/${productId}`)).json() as { nameAr: string; lifecycle: string; concurrencyToken: number }
    const deny = await fetch(`/api/users/${me.userId}/permissions/${editPermission.id}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ isGranted: false, reason: 'اختبار منع تعديل الأصناف' }) })
    const forbidden = await fetch(`/api/products/${productId}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ nameAr: product.nameAr, lifecycle: product.lifecycle, concurrencyToken: product.concurrencyToken }) })
    return { deny: deny.status, forbidden: forbidden.status }
  }, firstProductId)
  expect(securityResults).toEqual({ deny: 204, forbidden: 403 })
})
