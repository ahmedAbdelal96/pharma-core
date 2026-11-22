import { expect, test } from '@playwright/test'

const productId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'
const unit = (id: string, nameAr: string) => ({ id, nameAr, lifecycle: 'Active', provenance: 'MODERN' })

test('authorized operator can review packaging levels and exact conversion preview', async ({ page }) => {
  const units = [unit('11111111-1111-1111-1111-111111111111', 'علبة'), unit('22222222-2222-2222-2222-222222222222', 'شريط'), unit('33333333-3333-3333-3333-333333333333', 'قرص')]
  await page.route('**/api/auth/me', async (route) => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ userId: 'owner', username: 'owner', displayName: 'مالك الصيدلية', status: 'Active', mustChangePassword: false, permissions: ['products.catalog.view', 'products.packaging.view', 'products.packaging.edit', 'products.packaging.approve'], roles: [] }) }))
  await page.route(`**/api/products/${productId}`, async (route) => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ id: productId, nameAr: 'صنف عبوات اختبار', nameEn: 'Packaging Test', lifecycle: 'Active', unitEvidenceStatus: 'Unresolved', unitEvidence: { status: 'Unresolved', message: 'يحتاج مراجعة' }, identifiers: [], legacyFlags: {}, legacyReferences: {}, createdAtUtc: '2026-01-01T00:00:00Z', updatedAtUtc: '2026-01-01T00:00:00Z', concurrencyToken: 4 }) }))
  await page.route('**/api/products/units?*', async (route) => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ items: units, page: 1, pageSize: 100, totalCount: 3, totalPages: 1, hasPreviousPage: false, hasNextPage: false }) }))
  await page.route(`**/api/products/${productId}/packaging/history*`, async (route) => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ items: [{ id: '44444444-4444-4444-4444-444444444444', versionNumber: 1, status: 'Approved', validationStatus: 'Valid', createdAtUtc: '2026-01-01T00:00:00Z' }], page: 1, pageSize: 25, totalCount: 1, totalPages: 1, hasPreviousPage: false, hasNextPage: false }) }))
  await page.route(`**/api/products/${productId}/packaging?*`, async (route) => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ id: '44444444-4444-4444-4444-444444444444', productId, versionNumber: 1, status: 'Approved', validationStatus: 'Valid', provenance: 'MODERN', levels: [{ id: 'l1', levelOrder: 1, unit: units[0], unitsPerReferenceUnit: '1', sellable: true, purchasable: true }, { id: 'l2', levelOrder: 2, unit: units[1], unitsPerReferenceUnit: '3', sellable: true, purchasable: true }, { id: 'l3', levelOrder: 3, unit: units[2], unitsPerReferenceUnit: '7', sellable: true, purchasable: false }], validation: { status: 'Valid', errors: [], warnings: ['المعامل يحتاج مراجعة'] }, createdAtUtc: '2026-01-01T00:00:00Z', updatedAtUtc: '2026-01-01T00:00:00Z', concurrencyToken: 8 }) }))
  await page.route(`**/api/products/${productId}/packaging/preview`, async (route) => route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ outcome: 'EXACT_RATIONAL', inputQuantity: '1', fromLevel: 2, toLevel: 3, exactNumerator: '7', exactDenominator: '3', requiresRounding: true, message: 'النتيجة محفوظة ككسر دقيق؛ لا يتم التقريب تلقائيًا.', definitionId: '44444444-4444-4444-4444-444444444444', versionNumber: 1 }) }))

  await page.goto(`/products/${productId}/packaging`)
  await expect(page.getByRole('heading', { name: 'تعريف العبوة — صنف عبوات اختبار' })).toBeVisible()
  await expect(page.getByRole('combobox').first()).toContainText('علبة')
  await expect(page.getByText('سجل إصدارات تعريف العبوة')).toBeVisible()
  await page.getByRole('button', { name: 'احسب بدقة' }).click()
  await expect(page.getByText('7/3')).toBeVisible()
  await expect(page.getByText(/لا يتم التقريب تلقائيًا/)).toBeVisible()
})
