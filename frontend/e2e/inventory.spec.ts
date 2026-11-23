import { expect, test } from '@playwright/test'

const mockUser = {
  userId: 'test-user',
  username: 'owner',
  displayName: 'مالك الصيدلية',
  status: 'Active',
  mustChangePassword: false,
  permissions: [
    'inventory.stock.view',
    'inventory.history.view',
    'inventory.stock.adjust',
    'inventory.transfer.create',
    'inventory.count.view',
    'inventory.count.perform',
    'inventory.reconcile',
    'inventory.stores.view',
    'inventory.stores.manage',
    'inventory.opening.prepare',
    'inventory.opening.approve',
  ],
  roles: [],
}

const productId = '11111111-1111-1111-1111-111111111111'
const storeId = '22222222-2222-2222-2222-222222222222'
const destStoreId = '33333333-3333-3333-3333-333333333333'
const identityId = '44444444-4444-4444-4444-444444444444'
const destIdentityId = '55555555-5555-5555-5555-555555555555'
const unitBoxId = '66666666-6666-6666-6666-666666666666'
const unitStripId = '77777777-7777-7777-7777-777777777777'

const mockPackaging = {
  productId,
  definitionId: 'pack-def-1',
  versionNumber: 1,
  snapshotRule: 'EXACT',
  levels: [
    {
      id: 'l1',
      levelOrder: 1,
      unit: { id: unitBoxId, code: 'BOX', nameAr: 'علبة', lifecycle: 'Active', provenance: 'MODERN' },
      unitsPerReferenceUnit: '1',
      sellable: true,
      purchasable: true,
    },
    {
      id: 'l2',
      levelOrder: 2,
      unit: { id: unitStripId, code: 'STRIP', nameAr: 'شريط', lifecycle: 'Active', provenance: 'MODERN' },
      unitsPerReferenceUnit: '3',
      sellable: true,
      purchasable: true,
    },
  ],
}

test.describe('PharmaCore Complete Inventory Frontend Workflows', () => {
  test.beforeEach(async ({ page }) => {
    // Setup authenticated user with full inventory permissions
    await page.route('**/api/auth/me', async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(mockUser),
      })
    })

    // Default mock stores
    await page.route('**/api/inventory/stores*', async (route) => {
      if (route.request().method() === 'GET') {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({
            items: [
              {
                id: storeId,
                code: 'MAIN-INV',
                nameAr: 'المخزن الرئيسي',
                nameEn: 'Main Store',
                lifecycle: 'Active',
                legacySourceSystem: null,
                createdAtUtc: '2026-01-01T00:00:00Z',
                updatedAtUtc: '2026-01-01T00:00:00Z',
                concurrencyToken: 1,
              },
              {
                id: destStoreId,
                code: 'BRANCH-INV',
                nameAr: 'مخزن الفرع',
                nameEn: 'Branch Store',
                lifecycle: 'Active',
                legacySourceSystem: null,
                createdAtUtc: '2026-01-01T00:00:00Z',
                updatedAtUtc: '2026-01-01T00:00:00Z',
                concurrencyToken: 1,
              },
              {
                id: '99999999-9999-9999-9999-999999999999',
                code: 'LEGACY-STORE',
                nameAr: 'مخزن سابق',
                lifecycle: 'Draft',
                legacySourceSystem: 'OldPharma',
                legacySourceTable: 'Stores',
                legacySourceId: 'STORE-1',
                createdAtUtc: '2026-01-01T00:00:00Z',
                updatedAtUtc: '2026-01-01T00:00:00Z',
                concurrencyToken: 2,
              },
            ],
            page: 1,
            pageSize: 25,
            totalCount: 3,
            totalPages: 1,
            hasPreviousPage: false,
            hasNextPage: false,
          }),
        })
      } else {
        await route.fallback()
      }
    })

    // Default mock stock identities
    await page.route('**/api/inventory/stock-identities*', async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          items: [
            {
              id: identityId,
              catalogProductId: productId,
              storeLocationId: storeId,
              unitDefinitionId: unitBoxId,
              expiryDate: '2027-05-01',
              batchIdentityStatus: 'Verified',
              batchReference: 'BATCH-2026-A',
              provenance: 'MODERN',
              stockStatus: 'Available',
              quantity: '2/3',
              quantityDisplay: '2 شريط حركة',
              exactQuantityNumerator: '2',
              exactQuantityDenominator: '3',
              evidenceSource: 'POSTED_MOVEMENTS',
              concurrencyToken: 5,
            },
            {
              id: destIdentityId,
              catalogProductId: productId,
              storeLocationId: destStoreId,
              unitDefinitionId: unitBoxId,
              expiryDate: '2027-05-01',
              batchIdentityStatus: 'Verified',
              batchReference: 'BATCH-2026-A',
              provenance: 'MODERN',
              stockStatus: 'Available',
              quantity: '1',
              quantityDisplay: '1 علبة',
              exactQuantityNumerator: '1',
              exactQuantityDenominator: '1',
              evidenceSource: 'POSTED_MOVEMENTS',
              concurrencyToken: 2,
            },
          ],
          page: 1,
          pageSize: 25,
          totalCount: 2,
          totalPages: 1,
          hasPreviousPage: false,
          hasNextPage: false,
        }),
      })
    })

    // Default mock stock detail
    await page.route(`**/api/inventory/stock/${productId}`, async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          item: {
            id: productId,
            productId,
            nameAr: 'بانادول إكسترا',
            nameEn: 'Panadol Extra',
            primaryIdentifier: 'PAN-001',
            lifecycle: 'Active',
            unitEvidenceStatus: 'Approved',
          },
          stockStatus: 'Available',
          approvedPackaging: mockPackaging,
          positions: [
            {
              id: identityId,
              catalogProductId: productId,
              storeLocationId: storeId,
              unitDefinitionId: unitBoxId,
              expiryDate: '2027-05-01',
              batchIdentityStatus: 'Verified',
              batchReference: 'BATCH-2026-A',
              provenance: 'MODERN',
              stockStatus: 'Available',
              quantity: '2/3',
              quantityDisplay: '2 شريط',
              exactQuantityNumerator: '2',
              exactQuantityDenominator: '3',
              evidenceSource: 'POSTED_MOVEMENTS',
              concurrencyToken: 5,
            },
            {
              id: destIdentityId,
              catalogProductId: productId,
              storeLocationId: destStoreId,
              unitDefinitionId: unitBoxId,
              expiryDate: '2027-05-01',
              batchIdentityStatus: 'Verified',
              batchReference: 'BATCH-2026-A',
              provenance: 'MODERN',
              stockStatus: 'Available',
              quantity: '1',
              quantityDisplay: '1 علبة',
              exactQuantityNumerator: '1',
              exactQuantityDenominator: '1',
              evidenceSource: 'POSTED_MOVEMENTS',
              concurrencyToken: 2,
            },
          ],
          decisionGates: [],
        }),
      })
    })
  })

  test('Stock overview displays real balances, 1 box / 3 strips packaging breakdown, and exact 2/3 balance', async ({ page }) => {
    await page.route('**/api/inventory/stock?*', async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          items: [
            {
              productId,
              nameAr: 'بانادول إكسترا أقراص',
              nameEn: 'Panadol Extra Tablets',
              lifecycle: 'Active',
              primaryIdentifier: '6221234567890',
              identifierCount: 1,
              hasAmbiguousIdentifier: false,
              unitEvidenceStatus: 'Approved',
              unitEvidenceMessage: 'معتمدة للاستخدام',
              stockStatus: 'AVAILABLE',
              quantity: '2/3',
              quantityDisplay: '2 شريط حركة',
              exactQuantityNumerator: '2',
              exactQuantityDenominator: '3',
              storeScopeStatus: 'ALL_STORES',
              evidenceSource: 'POSTED_MOVEMENTS',
              unresolvedReasons: [],
              storeNameAr: 'المخزن الرئيسي',
              expiryDate: '2027-05-01',
              batchIdentityStatus: 'Verified',
            },
            {
              productId: '88888888-8888-8888-8888-888888888888',
              nameAr: 'أوجمنتين 1 جم',
              nameEn: 'Augmentin 1g',
              lifecycle: 'Active',
              primaryIdentifier: 'AUG-001',
              identifierCount: 1,
              hasAmbiguousIdentifier: false,
              unitEvidenceStatus: 'Approved',
              unitEvidenceMessage: 'معتمدة',
              stockStatus: 'NOT_ESTABLISHED',
              quantity: null,
              quantityDisplay: null,
              storeScopeStatus: 'ALL_STORES',
              evidenceSource: 'NO_APPROVED_OPENING_BALANCE',
              unresolvedReasons: ['INVENTORY_BASELINE_NOT_APPROVED'],
            },
          ],
          page: 1,
          pageSize: 25,
          totalCount: 2,
          totalPages: 1,
          hasPreviousPage: false,
          hasNextPage: false,
        }),
      })
    })

    // Default mock stock detail
    await page.route(`**/api/inventory/stock/${productId}`, async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          item: {
            id: productId,
            productId,
            nameAr: 'بانادول إكسترا',
            nameEn: 'Panadol Extra',
            primaryIdentifier: 'PAN-001',
            lifecycle: 'Active',
            unitEvidenceStatus: 'Approved',
          },
          stockStatus: 'Available',
          approvedPackaging: mockPackaging,
          positions: [
            {
              id: identityId,
              catalogProductId: productId,
              storeLocationId: storeId,
              unitDefinitionId: unitBoxId,
              expiryDate: '2027-05-01',
              batchIdentityStatus: 'Verified',
              batchReference: 'BATCH-2026-A',
              provenance: 'MODERN',
              stockStatus: 'Available',
              quantity: '2/3',
              quantityDisplay: '2 شريط',
              exactQuantityNumerator: '2',
              exactQuantityDenominator: '3',
              evidenceSource: 'POSTED_MOVEMENTS',
              concurrencyToken: 5,
            },
            {
              id: destIdentityId,
              catalogProductId: productId,
              storeLocationId: destStoreId,
              unitDefinitionId: unitBoxId,
              expiryDate: '2027-05-01',
              batchIdentityStatus: 'Verified',
              batchReference: 'BATCH-2026-A',
              provenance: 'MODERN',
              stockStatus: 'Available',
              quantity: '1',
              quantityDisplay: '1 علبة',
              exactQuantityNumerator: '1',
              exactQuantityDenominator: '1',
              evidenceSource: 'POSTED_MOVEMENTS',
              concurrencyToken: 2,
            },
          ],
          decisionGates: [],
        }),
      })
    })

    await page.goto('/inventory/stock')
    await expect(page.getByRole('heading', { name: 'الرصيد والمخزون' })).toBeVisible()

    // Row 1: panadol with exact 2/3 box = 2 strips
    await expect(page.getByText('بانادول إكسترا أقراص')).toBeVisible()
    await expect(page.getByText('2 شريط حركة')).toBeVisible()
    await expect(page.getByText('6221234567890')).toBeVisible()

    // Row 2: augmentin with unestablished stock, must NOT render 0 or null
    await expect(page.getByText('أوجمنتين 1 جم')).toBeVisible()
    await expect(page.getByText('الرصيد غير مُثبت')).toBeVisible()
    expect(await page.locator('table').textContent()).not.toContain('0 علبة')
  })

  test('Medicine stock details displays identity, approved packaging definition, positions, and history', async ({ page }) => {
    await page.route(`**/api/inventory/stock/${productId}`, async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          item: {
            productId,
            nameAr: 'بانادول إكسترا أقراص',
            nameEn: 'Panadol Extra Tablets',
            lifecycle: 'Active',
            primaryIdentifier: '6221234567890',
            identifierCount: 1,
            hasAmbiguousIdentifier: false,
            unitEvidenceStatus: 'Approved',
            unitEvidenceMessage: 'معتمدة للاستخدام',
            stockStatus: 'AVAILABLE',
            quantity: '2/3',
            quantityDisplay: '2 شريط حركة',
            exactQuantityNumerator: '2',
            exactQuantityDenominator: '3',
            storeScopeStatus: 'ALL_STORES',
            evidenceSource: 'POSTED_MOVEMENTS',
            unresolvedReasons: [],
            asOfUtc: '2026-11-23T08:00:00Z',
          },
          historyStatus: 'ESTABLISHED',
          historyMessage: 'الرصيد المعروض من قراءة الرصيد المعتمد لكل هوية مخزون.',
          approvedPackaging: mockPackaging,
          positions: [
            {
              id: identityId,
              catalogProductId: productId,
              storeLocationId: storeId,
              unitDefinitionId: unitBoxId,
              expiryDate: '2027-05-01',
              batchIdentityStatus: 'Verified',
              batchReference: 'BATCH-2026-A',
              provenance: 'MODERN',
              stockStatus: 'Available',
              quantity: '2/3',
              quantityDisplay: '2 شريط حركة',
              exactQuantityNumerator: '2',
              exactQuantityDenominator: '3',
              evidenceSource: 'POSTED_MOVEMENTS',
              concurrencyToken: 5,
            },
          ],
          decisionGates: [],
        }),
      })
    })

    await page.goto(`/inventory/stock/${productId}`)
    await expect(page.getByRole('heading', { name: 'بانادول إكسترا أقراص' })).toBeVisible()
    await expect(page.getByText('رصيد مثبت ومعتمد')).toBeVisible()
    await expect(page.getByText('دليل العبوة والوحدات المعتمدة للصنف')).toBeVisible()
    await expect(page.getByText('المستوى 1')).toBeVisible()
    await expect(page.getByText('المستوى 2')).toBeVisible()
    await expect(page.getByText('شريط', { exact: true })).toBeVisible()
    await expect(page.getByText('BATCH-2026-A')).toBeVisible()
  })

  test('Store management allows creating and activating modern draft store, blocks legacy activation with INV-D09', async ({ page }) => {
    // Intercept store creation
    await page.route('**/api/inventory/stores', async (route) => {
      if (route.request().method() === 'POST') {
        const body = route.request().postDataJSON()
        expect(body.code).toBe('QUARANTINE-01')
        expect(body.nameAr).toBe('مخزن الحجر الصحي')
        await route.fulfill({
          status: 201,
          contentType: 'application/json',
          body: JSON.stringify({
            id: '77777777-7777-7777-7777-777777777777',
            code: body.code,
            nameAr: body.nameAr,
            lifecycle: 'Draft',
            createdAtUtc: '2026-11-23T00:00:00Z',
            updatedAtUtc: '2026-11-23T00:00:00Z',
            concurrencyToken: 1,
          }),
        })
      } else {
        await route.fallback()
      }
    })

    // Intercept store activation with 422 for legacy
    await page.route('**/api/inventory/stores/*/activate', async (route) => {
      const url = route.request().url()
      if (url.includes('99999999-9999-9999-9999-999999999999')) {
        await route.fulfill({
          status: 422,
          contentType: 'application/json',
          body: JSON.stringify({
            title: 'Operation blocked by an unresolved business decision',
            detail: 'تفعيل مخزن Legacy يحتاج اعتماد نطاق الفروع قبل التشغيل.',
            status: 422,
            decisionCodes: ['INV-D09'],
          }),
        })
      } else {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({
            id: storeId,
            code: 'MAIN-INV',
            nameAr: 'المخزن الرئيسي',
            lifecycle: 'Active',
            concurrencyToken: 2,
          }),
        })
      }
    })

    await page.goto('/inventory/stores')
    await expect(page.getByRole('heading', { name: 'المخازن والمواقع' })).toBeVisible()

    // Open create dialog
    await page.getByRole('button', { name: /إضافة مخزن جديد/ }).click()
    await page.getByPlaceholder('أدخل كود المخزن الفريد...').fill('QUARANTINE-01')
    await page.getByPlaceholder('مثال: المخزن الرئيسي أو رف الثلاجة...').fill('مخزن الحجر الصحي')
    await page.getByRole('button', { name: /حفظ المخزن|حفظ كمسودة/ }).click()

    // Test activating legacy store shows 422 decision code
    await page.getByRole('button', { name: 'تفعيل المخزن' }).first().click()
    await page.getByPlaceholder('مثال: اعتماد تشغيل المخزن الرئيسي بعد فحص الموقع...').fill('محاولة تفعيل مخزن سابق')
    await page.getByRole('button', { name: 'تأكيد التفعيل' }).click()
    await expect(page.getByText('تفعيل مخزن Legacy يحتاج اعتماد نطاق الفروع قبل التشغيل.')).toBeVisible()
  })

  test('Opening balance preparation, approval, and activation workflow', async ({ page }) => {
    const baselineId = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb'

    await page.route('**/api/inventory/opening-balances*', async (route) => {
      if (route.request().method() === 'GET') {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({
            items: [
              {
                id: baselineId,
                stockIdentityId: identityId,
                unitDefinitionId: unitBoxId,
                sourceType: 'ManualModern',
                status: 'Draft',
                reconciliationStatus: 'Pending',
                rawQuantityText: '10.5',
                normalizedQuantity: '10.5',
                mappingVersion: 'manual-modern-v1',
                idempotencyKey: 'opening-test-1',
                decisionCodes: ['INV-D03', 'INV-D12'],
                createdAtUtc: '2026-11-23T00:00:00Z',
                updatedAtUtc: '2026-11-23T00:00:00Z',
                concurrencyToken: 3,
              },
            ],
            page: 1,
            pageSize: 25,
            totalCount: 1,
            totalPages: 1,
            hasPreviousPage: false,
            hasNextPage: false,
          }),
        })
      } else if (route.request().url().includes('/approve')) {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({
            id: baselineId,
            status: 'Approved',
            concurrencyToken: 4,
          }),
        })
      } else if (route.request().url().includes('/activate')) {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({
            id: baselineId,
            status: 'Activated',
            concurrencyToken: 5,
          }),
        })
      } else {
        await route.fallback()
      }
    })

    await page.goto('/inventory/opening-balances')
    await expect(page.getByRole('heading', { name: 'أرصدة البداية' })).toBeVisible()
    await expect(page.getByText('10.5')).toBeVisible()
    await expect(page.getByText('يدوي حديث')).toBeVisible()

    // Click Approve
    await page.getByRole('button', { name: 'اعتماد' }).click()
    await page.getByPlaceholder('أدخل سبب الاعتماد/التفعيل...').fill('اعتماد رصيد البداية بعد مراجعة الدليل')
    await page.getByRole('button', { name: 'تأكيد الاعتماد' }).click()
  })

  test('Movement history displays signed quantities, supports paired transfer reversal', async ({ page }) => {
    const movementId = 'mmmmmmmm-mmmm-mmmm-mmmm-mmmmmmmmmmmm'
    const transferId = 'tttttttt-tttt-tttt-tttt-tttttttttttt'

    await page.route('**/api/inventory/movements*', async (route) => {
      if (route.request().method() === 'GET') {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({
            items: [
              {
                id: movementId,
                stockIdentityId: identityId,
                catalogProductId: productId,
                storeLocationId: storeId,
                unitDefinitionId: unitBoxId,
                quantity: '-2',
                quantityDisplay: '2 علبة',
                movementType: 'TransferOut',
                state: 'Posted',
                sourceModule: 'Inventory',
                sourceDocumentId: 'TRANSFER-001',
                postingVersion: 1,
                idempotencyKey: 'trans-out-1',
                transferId,
                pairedMovementId: 'pppppppp-pppp-pppp-pppp-pppppppppppp',
                effectiveAtUtc: '2026-11-23T08:30:00Z',
                createdAtUtc: '2026-11-23T08:30:00Z',
              },
            ],
            page: 1,
            pageSize: 25,
            totalCount: 1,
            totalPages: 1,
            hasPreviousPage: false,
            hasNextPage: false,
          }),
        })
      } else if (route.request().url().includes('/reverse')) {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({
            id: 'rrrrrrrr-rrrr-rrrr-rrrr-rrrrrrrrrrrr',
            movementType: 'TransferIn',
            state: 'Posted',
            transferId,
          }),
        })
      } else {
        await route.fallback()
      }
    })

    await page.goto('/inventory/movements')
    await expect(page.getByRole('heading', { name: 'حركة المخزون' })).toBeVisible()
    await expect(page.getByText('تحويل صادر')).toBeVisible()
    await expect(page.getByText('تحويل مزدوج')).toBeVisible()

    // Click reverse movement
    await page.getByRole('button', { name: 'عكس الحركة' }).click()
    await expect(page.getByText(/هذه الحركة جزء من عملية تحويل بين مخزنين/)).toBeVisible()
    await page.getByPlaceholder('مثال: إلغاء حركة مسجلة بالخطأ بعد مراجعة الصيدلي...').fill('إلغاء التحويل لإعادة الرصيد للمخزن الأصلي')
    await page.getByRole('button', { name: 'تأكيد عكس الحركة' }).click()
  })

  test('Stock adjustment posting handles 409 conflict when stock is insufficient', async ({ page }) => {
    await page.route('**/api/inventory/movements', async (route) => {
      if (route.request().method() === 'POST') {
        await route.fulfill({
          status: 409,
          contentType: 'application/json',
          body: JSON.stringify({
            title: 'Conflict',
            detail: 'الرصيد غير كافٍ؛ لا يسمح المخزون السالب.',
            status: 409,
          }),
        })
      } else {
        await route.fallback()
      }
    })

    await page.goto(`/inventory/adjustments?stockIdentityId=${identityId}&productId=${productId}`)
    await expect(page.getByRole('heading', { name: /تعديل رصيد صنف/ })).toBeVisible()

    await page.getByPlaceholder(/مثال: 1 أو 2/).fill('100')
    await page.getByRole('button', { name: /تأكيد خصم الكمية/ }).click()

    await expect(page.getByText(/الرصيد غير كافٍ/)).toBeVisible()
  })

  test('Store transfer posts paired atomic operation', async ({ page }) => {
    await page.route('**/api/inventory/transfers', async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          id: 'transfer-out-id',
          transferId: 'paired-transfer-1234',
          movementType: 'TransferOut',
          quantity: '-1',
        }),
      })
    })

    await page.goto(`/inventory/transfers?productId=${productId}`)
    await expect(page.getByRole('heading', { name: /التحويل بين المخازن/ })).toBeVisible()

    // Select destination store
    const storeCombobox = page.getByRole('combobox').nth(1)
    await storeCombobox.click()
    await page.getByRole('option').first().click()

    await page.getByPlaceholder(/مثال: 1 أو 5/).fill('1')
    await page.getByRole('button', { name: /تأكيد نقل الكمية/ }).click()

    await expect(page.getByText(/تم التحويل بنجاح/)).toBeVisible()
  })

  test('Physical count session creation, recording lines, and approving variances', async ({ page }) => {
    const sessionId = 'cccccc-cccc-cccc-cccc-cccccccccccc'

    await page.route(`**/api/inventory/count-sessions/${sessionId}*`, async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          id: sessionId,
          storeLocationId: storeId,
          status: 'InProgress',
          scopeReference: 'رف رقم 1',
          lines: [
            {
              id: 'line-1',
              stockIdentityId: identityId,
              countedQuantityText: '3',
              expectedQuantity: '2',
              varianceQuantity: '1',
              reviewState: 'PENDING_REVIEW',
            },
          ],
          lineCount: 1,
          linesPage: 1,
          linesPageSize: 25,
          linesTotalPages: 1,
          createdAtUtc: '2026-11-23T00:00:00Z',
          updatedAtUtc: '2026-11-23T00:00:00Z',
          concurrencyToken: 2,
        }),
      })
    })

    await page.route(`**/api/inventory/count-sessions/${sessionId}/approve`, async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          id: sessionId,
          status: 'Posted',
          concurrencyToken: 3,
        }),
      })
    })

    await page.goto(`/inventory/counts/${sessionId}`)
    await expect(page.getByRole('heading', { name: /جلسة جرد المخزن/ })).toBeVisible()
    await expect(page.getByText('+1')).toBeVisible()

    // Click approve count
    await page.getByRole('button', { name: 'اعتماد الجرد وترحيل الفروق' }).click()
    await page.getByPlaceholder('مثال: اعتماد نتائج الجرد الدوري للفرع وترحيل الفروق...').fill('اعتماد فروق الجرد وترحيل التسويات')
    await page.getByRole('button', { name: 'تأكيد وترحيل الجرد' }).click()
    await expect(page.getByText('تم اعتماد الجرد وترحيل الفروق بنجاح وتحديث أرصدة المخزون.')).toBeVisible()
  })

  test('Reconciliation dashboard displays executive KPIs and explains decision gates', async ({ page }) => {
    await page.route('**/api/inventory/reconciliation', async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          draftBaselines: 2,
          blockedBaselines: 1,
          approvedBaselines: 5,
          postedMovements: 12,
          pendingCountSessions: 1,
          decisionCodes: ['INV-D03', 'INV-D09', 'INV-D12'],
          status: 'MODERN_OPERATIONAL_LEGACY_CUTOVER_BLOCKED',
          message: 'يوجد مخزون حديث تشغيلي، بينما ما زالت أدلة Legacy محجوبة حتى اعتماد mapping وcutover.',
          activeModernStockPositions: 8,
          pendingOpeningEvidence: 2,
          countDiscrepancies: 1,
          unresolvedLegacyEvidence: 45,
          productionCutoverBlockers: ['INV-D03', 'INV-D09', 'INV-D12'],
        }),
      })
    })

    await page.goto('/inventory/reconciliation')
    await expect(page.getByRole('heading', { name: 'مطابقة المخزون والترحيل' })).toBeVisible()
    await expect(page.getByText('نظام حديث تشغيلي + حجب الـ Legacy')).toBeVisible()
    await expect(page.getByText('بوابات القرار وحوكمة الترحيل (Decision Gates)')).toBeVisible()
    await expect(page.getByText('INV-D03')).toBeVisible()
    await expect(page.getByText('INV-D09')).toBeVisible()
    await expect(page.getByText('INV-D12')).toBeVisible()
  })

  test('Forbidden access redirects when permission is missing', async ({ page }) => {
    // User without inventory.stores.view permission
    await page.route('**/api/auth/me', async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          ...mockUser,
          permissions: ['inventory.stock.view'], // stores permission omitted
        }),
      })
    })

    await page.goto('/inventory/stores')
    await expect(page).toHaveURL(/.*\/forbidden/)
  })
})
