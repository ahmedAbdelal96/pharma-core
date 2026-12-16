import { expect, test } from '@playwright/test'

const supplierId = '11111111-1111-1111-1111-111111111111'
const purchaseId = '22222222-2222-2222-2222-222222222222'
const productId = '33333333-3333-3333-3333-333333333333'
const storeId = '44444444-4444-4444-4444-444444444444'
const unitId = '55555555-5555-5555-5555-555555555555'

const supplierState = {
  id: supplierId,
  code: 'SUPP-001',
  nameAr: 'الشركة المصرية لتوزيع الأدوية',
  nameEn: 'Egyptian Drug Distribution Co',
  phone: '01012345678',
  address: 'القاهرة - مدينة نصر',
  lifecycle: 'Active',
  createdAtUtc: '2026-01-01T00:00:00Z',
  updatedAtUtc: '2026-01-01T00:00:00Z',
  concurrencyToken: 1,
  associationCount: 1,
}

let purchaseState = {
  id: purchaseId,
  invoiceNumber: 'INV-2026-001',
  invoiceDate: '2026-11-24',
  supplierId,
  storeLocationId: storeId,
  status: 'Draft',
  documentSubtotal: 1000,
  documentTax: 0,
  documentTotal: 1000,
  notes: 'فاتورة توريد تجريبية',
  linesCount: 1,
  totalUnitsReceived: 0,
  concurrencyToken: 1,
  createdAtUtc: '2026-11-24T08:00:00Z',
  updatedAtUtc: '2026-11-24T08:00:00Z',
  lines: [
    {
      id: 'line-001',
      purchaseDocumentId: purchaseId,
      lineNumber: 1,
      catalogProductId: productId,
      unitDefinitionId: unitId,
      quantityText: '10',
      bonusQuantityText: '1',
      receivedQuantityText: '0',
      outstandingQuantityText: '10',
      unitCost: 100,
      lineSubtotal: 1000,
      lineTotal: 1000,
      expiryDate: '2028-12-01',
      batchReference: 'BATCH-2028-X',
      packagingSnapshotJson: null,
      createdAtUtc: '2026-11-24T08:00:00Z',
      updatedAtUtc: '2026-11-24T08:00:00Z',
    },
  ],
}

test.beforeEach(async ({ page }) => {
  // Auth state with full permissions
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        userId: 'owner',
        username: 'owner',
        displayName: 'مالك الصيدلية',
        status: 'Active',
        mustChangePassword: false,
        permissions: [
          'suppliers.view',
          'suppliers.create',
          'suppliers.edit',
          'suppliers.associations.edit',
          'purchases.view',
          'purchases.create',
          'purchases.edit',
          'purchases.review',
          'purchases.approve',
          'purchases.receive',
          'purchases.return',
          'purchases.cancel',
          'purchases.recovery',
          'inventory.stock.view',
        ],
        roles: ['OWNER'],
      }),
    })
  })

  // Platform status
  await page.route('**/api/platform/status*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        productName: 'PharmaCore',
        databaseProvider: 'PostgreSQL',
        environment: 'Development',
        databaseConnected: true,
        checkedAtUtc: '2026-11-24T08:00:00Z',
      }),
    })
  })

  // Stock identities
  await page.route('**/api/inventory/stock-identities*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [],
        totalCount: 0,
        page: 1,
        pageSize: 200,
        totalPages: 0,
      }),
    })
  })

  // Stores
  await page.route('**/api/inventory/stores*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [{ id: storeId, code: 'MAIN', nameAr: 'المخزن الرئيسي', lifecycle: 'Active' }],
        totalCount: 1,
        page: 1,
        pageSize: 50,
        totalPages: 1,
      }),
    })
  })

  // Products
  await page.route('**/api/products?*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [
          {
            id: productId,
            nameAr: 'أوجمنتين 1 جم أقراص',
            nameEn: 'Augmentin 1g Tablets',
            lifecycle: 'Active',
            primaryIdentifier: '6221234567890',
          },
        ],
        totalCount: 1,
        page: 1,
        pageSize: 200,
        totalPages: 1,
      }),
    })
  })

  // Units
  await page.route('**/api/products/units*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [
          { id: unitId, nameAr: 'علبة', code: 'BOX', lifecycle: 'Active' },
        ],
        totalCount: 1,
        page: 1,
        pageSize: 100,
        totalPages: 1,
      }),
    })
  })

  // Product Packaging
  await page.route(`**/api/products/${productId}/packaging*`, async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        id: 'pack-001',
        productId,
        versionNumber: 1,
        status: 'Approved',
        levels: [
          {
            levelOrder: 1,
            unit: { id: unitId, nameAr: 'علبة', code: 'BOX' },
            unitsPerReferenceUnit: '1',
            sellable: true,
            purchasable: true,
          },
        ],
      }),
    })
  })

  // Suppliers routes
  await page.route('**/api/suppliers?*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [supplierState],
        totalCount: 1,
        page: 1,
        pageSize: 25,
        totalPages: 1,
      }),
    })
  })

  await page.route(`**/api/suppliers/${supplierId}`, async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(supplierState),
    })
  })

  await page.route(`**/api/suppliers/${supplierId}/products*`, async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [
          {
            id: 'assoc-001',
            supplierId,
            catalogProductId: productId,
            supplierProductCode: 'AUG-1G',
            lastBuyPrice: 95.5,
            notes: 'توريد مباشر',
            isActive: true,
            updatedAtUtc: '2026-01-01T00:00:00Z',
            concurrencyToken: 1,
          },
        ],
        totalCount: 1,
        page: 1,
        pageSize: 25,
        totalPages: 1,
      }),
    })
  })

  // Purchases routes
  await page.route('**/api/purchases?*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [purchaseState],
        totalCount: 1,
        page: 1,
        pageSize: 25,
        totalPages: 1,
      }),
    })
  })

  await page.route(`**/api/purchases/${purchaseId}`, async (route) => {
    if (route.request().method() === 'PUT') {
      const body = route.request().postDataJSON()
      purchaseState = { ...purchaseState, ...body, concurrencyToken: purchaseState.concurrencyToken + 1 }
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(purchaseState),
      })
      return
    }
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(purchaseState),
    })
  })

  await page.route(`**/api/purchases/${purchaseId}/submit`, async (route) => {
    purchaseState = { ...purchaseState, status: 'Review', concurrencyToken: purchaseState.concurrencyToken + 1 }
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(purchaseState),
    })
  })

  await page.route(`**/api/purchases/${purchaseId}/approve`, async (route) => {
    purchaseState = { ...purchaseState, status: 'Approved', concurrencyToken: purchaseState.concurrencyToken + 1 }
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(purchaseState),
    })
  })

  await page.route(`**/api/purchases/${purchaseId}/receipts*`, async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [],
        totalCount: 0,
        page: 1,
        pageSize: 20,
        totalPages: 0,
      }),
    })
  })

  await page.route(`**/api/purchases/${purchaseId}/returns*`, async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [],
        totalCount: 0,
        page: 1,
        pageSize: 20,
        totalPages: 0,
      }),
    })
  })

  await page.route(`**/api/purchases/*/eligible-stock-identities*`, async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([]),
    })
  })
})

test('Suppliers: Operator views supplier list and navigates to details', async ({ page }) => {
  await page.goto('/suppliers')
  await expect(page.getByRole('heading', { name: 'شركات التوزيع والموردين' })).toBeVisible()
  await expect(page.getByText('الشركة المصرية لتوزيع الأدوية')).toBeVisible()
  await expect(page.getByText('SUPP-001')).toBeVisible()

  // Click on supplier to view details
  await page.getByText('الشركة المصرية لتوزيع الأدوية').click()
  await expect(page).toHaveURL(new RegExp(`/suppliers/${supplierId}`))
  await expect(page.getByText('الأصناف والأدوية الموردة من الشركة')).toBeVisible()
  await expect(page.getByText('AUG-1G')).toBeVisible()
})

test('Purchases: Operator views invoices and navigates workflow states', async ({ page }) => {
  await page.goto('/purchases')
  await expect(page.getByRole('heading', { name: 'فواتير المشتريات والتوريد' })).toBeVisible()
  await expect(page.getByText('INV-2026-001')).toBeVisible()

  // Open invoice detail
  await page.getByText('INV-2026-001').click()
  await expect(page).toHaveURL(new RegExp(`/purchases/${purchaseId}`))
  await expect(page.getByRole('main').getByText('مسودة', { exact: true }).last()).toBeVisible()

  // Submit for review
  await page.getByRole('button', { name: /إرسال للمراجعة/ }).click()
  await expect(page.getByText('قيد المراجعة')).toBeVisible()

  // Approve invoice
  await page.getByRole('button', { name: /اعتماد الفاتورة/ }).click()
  await expect(page.getByText('معتمدة - جاهزة للاستلام')).toBeVisible()

  // Goods receipt action is now enabled
  await expect(page.getByRole('button', { name: /استلام البضاعة بالمخزن/ })).toBeVisible()
})

test('Purchases: Operator enters new purchase invoice with exact line calculation', async ({ page }) => {
  await page.route('**/api/purchases', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({
        status: 201,
        contentType: 'application/json',
        body: JSON.stringify({
          ...purchaseState,
          id: 'new-purch-999',
          invoiceNumber: 'INV-TEST-888',
        }),
      })
      return
    }
  })

  await page.goto('/purchases/new')
  await expect(page.getByRole('heading', { name: 'تسجيل فاتورة مشتريات جديدة' })).toBeVisible()

  // Select supplier
  await page.locator('select').first().selectOption(supplierId)

  // Enter supplier invoice number
  await page.getByPlaceholder(/INV-98234/).fill('INV-TEST-888')

  // Select product for line entry using Combobox
  await page.getByText('ابحث بالاسم أو الباركود...').click()
  await page.getByRole('option', { name: /أوجمنتين 1 جم أقراص/ }).click()

  // Fill line quantity and unit cost
  await page.getByPlaceholder('مثال: 5 أو 0.5').fill('5')
  await page.getByPlaceholder('0.00').fill('120')

  // Add line
  await page.getByRole('button', { name: /إدراج السطر/ }).click()

  // Verify line added and subtotal displayed (5 * 120 = 600)
  await expect(page.getByRole('cell', { name: 'أوجمنتين 1 جم أقراص' })).toBeVisible()
  await expect(page.getByRole('cell', { name: '600.00 ج.م' })).toBeVisible()

  // Save invoice
  await page.getByRole('button', { name: /حفظ الفاتورة كمسودة/ }).click()
  await expect(page).toHaveURL(new RegExp('/purchases/new-purch-999'))
})
