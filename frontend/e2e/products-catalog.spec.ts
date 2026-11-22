import { expect, test } from '@playwright/test'

const productId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'
const product = {
  id: productId,
  nameAr: 'باراسيتامول اختبار',
  nameEn: 'Paracetamol Test',
  scientificNameCandidate: 'Paracetamol',
  notes: 'بيانات اختبارية آمنة.',
  lifecycle: 'Active',
  unitEvidenceStatus: 'Unresolved',
  unitEvidence: { status: 'Unresolved', message: 'بيانات العبوة القديمة محفوظة كدليل ولم يتم اعتماد تحويل علبة أو شريط أو قرص.' },
  identifiers: [{ id: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', kind: 'PrintBarcode', rawValue: '000123', normalizedValue: '000123', sourceField: 'product_print_barcode', provenance: 'MODERN', reviewState: 'APPROVED', conflictStatus: 'AMBIGUOUS' }],
  legacyFlags: {},
  legacyReferences: {},
  createdAtUtc: '2026-01-01T00:00:00Z',
  updatedAtUtc: '2026-01-01T00:00:00Z',
  concurrencyToken: 12,
}

test.beforeEach(async ({ page }) => {
  let currentProduct = { ...product }
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ userId: 'owner', username: 'owner', displayName: 'مالك الصيدلية', status: 'Active', mustChangePassword: false, permissions: ['products.catalog.view', 'products.create', 'products.edit', 'products.delete', 'products.barcode.manage', 'identity.audit.view'], roles: [] }) })
  })
  await page.route('**/api/products?*', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ items: [{ ...product, identifierCount: 1, primaryIdentifier: '000123', hasAmbiguousIdentifier: true }], page: 1, pageSize: 25, totalCount: 1 }) })
  })
  await page.route(`**/api/products/${productId}`, async (route) => {
    if (route.request().method() === 'PUT') {
      const body = route.request().postDataJSON() as { nameAr?: string }
      currentProduct = { ...currentProduct, nameAr: body.nameAr ?? currentProduct.nameAr, concurrencyToken: 13 }
      await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(currentProduct) })
      return
    }
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(currentProduct) })
  })
  await page.route('**/api/products/resolve?*', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ outcome: 'AMBIGUOUS_MATCHES', normalizedValue: '000123', matches: [{ productId, nameAr: product.nameAr, nameEn: product.nameEn, lifecycle: 'Active', kind: 'PrintBarcode', rawValue: '000123' }, { productId: 'cccccccc-cccc-cccc-cccc-cccccccccccc', nameAr: 'باراسيتامول تشابه', lifecycle: 'Active', kind: 'PrintBarcode', rawValue: '000123' }] }) })
  })
  await page.route('**/api/products/duplicates?*', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify([{ id: 'cccccccc-cccc-cccc-cccc-cccccccccccc', nameAr: 'باراسيتامول تشابه', lifecycle: 'Active', matchKind: 'EXACT_ARABIC_NAME' }]) })
  })
  await page.route(`**/api/products/${productId}/history*`, async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ items: [{ id: 'audit-1', occurredAtUtc: '2026-01-01T00:00:00Z', eventType: 'PRODUCT_CREATED', action: 'product_create', result: 'SUCCESS' }], page: 1, pageSize: 25, totalCount: 1 }) })
  })
})

test('authorized operator can search, resolve ambiguity, inspect detail, and edit a product', async ({ page }) => {
  await page.goto('/products')
  await expect(page.getByRole('heading', { name: 'الأصناف' })).toBeVisible()
  await expect(page.getByText(product.nameAr)).toBeVisible()

  await page.getByPlaceholder(/ابحث باسم الصنف/).fill('باراسيتامول')
  await expect(page.getByText('000123')).toBeVisible()
  await page.locator('#product-barcode-resolve').fill('000123')
  await page.locator('#product-barcode-resolve').press('Enter')
  await expect(page.getByRole('dialog')).toContainText('الباركود مرتبط بأكثر من صنف')
  await expect(page.getByRole('dialog')).toContainText('باراسيتامول تشابه')
  await page.getByRole('button', { name: product.nameAr }).click()

  await expect(page).toHaveURL(`/products/${productId}`)
  await page.getByRole('tab', { name: 'سجل التدقيق' }).click()
  await expect(page.getByText('PRODUCT_CREATED')).toBeVisible()
  await page.getByRole('button', { name: 'تعديل بيانات الصنف' }).click()
  await page.getByLabel('اسم الصنف بالعربية').fill('باراسيتامول اختبار محدث')
  await page.getByRole('button', { name: 'حفظ التعديلات' }).click()
  await expect(page).toHaveURL(`/products/${productId}`)
  await expect(page.getByRole('heading', { name: 'باراسيتامول اختبار محدث' })).toBeVisible()
})
