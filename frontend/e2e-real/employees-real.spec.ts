import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'

test('real Chromium login and Employees list/detail journey reaches PostgreSQL-backed API', async ({ page }) => {
  test.setTimeout(120_000)
  await loginOwner(page)

  await page.goto('/employees')
  await expect(page.getByRole('heading', { name: 'الموظفون' })).toBeVisible()

  const employeeName = `موظف اختبار ${Date.now()}`
  const employeeCode = `E2E-${Date.now()}`
  await page.getByRole('button', { name: 'إضافة موظف' }).click()
  const form = page.getByRole('dialog')
  await form.getByLabel('الاسم بالعربية').fill(employeeName)
  await form.getByLabel('كود الموظف').fill(employeeCode)
  await form.getByLabel('الاسم بالإنجليزية').fill('PharmaCore E2E Employee')
  await form.getByRole('button', { name: 'حفظ بيانات الموظف' }).click()
  await expect(form).toBeHidden()
  await expect(page.getByText(employeeCode)).toBeVisible()

  await page.getByText(employeeCode).click()
  await expect(page).toHaveURL(/\/employees\/[0-9a-f-]+$/)
  await expect(page.getByRole('heading', { name: employeeName })).toBeVisible()
  await expect(page.getByText('تاريخ التعيين', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('حساب الدخول', { exact: true }).first()).toBeVisible()

  const salaryField = page.getByLabel('المبلغ المتفق عليه')
  await salaryField.fill('1250.50')
  await page.getByLabel('سبب التعديل').fill('اتفاق راتب الاختبار')
  await page.getByRole('button', { name: 'حفظ الراتب' }).click()
  await expect(salaryField).toHaveValue('1250.50')

  const csrfHeaders = { Origin: 'http://localhost:5173' }
  const storeResponse = await page.request.post('/api/inventory/stores', { headers: csrfHeaders, data: { code: `R3-${Date.now()}`, nameAr: 'مخزن اختبار المرتبات' } })
  expect(storeResponse.status()).toBe(201)
  const store = await storeResponse.json() as { id: string; concurrencyToken: number }
  const activate = await page.request.post(`/api/inventory/stores/${store.id}/activate`, { headers: csrfHeaders, data: { concurrencyToken: store.concurrencyToken, reason: 'تجهيز حساب صرف اختبار الرواتب' } })
  expect(activate.ok()).toBeTruthy()
  const accountResponse = await page.request.post('/api/cash-financial/accounts', { headers: csrfHeaders, data: { storeLocationId: store.id, type: 'CashDrawer', name: `درج راتب ${Date.now()}`, isDefault: true } })
  expect(accountResponse.ok()).toBeTruthy()
  const account = await accountResponse.json() as { name: string }

  await page.goto('/employees/salaries')
  await expect(page.getByRole('heading', { name: 'مرتبات الشهر' })).toBeVisible()
  await page.getByRole('button', { name: 'تجهيز مستحقات الشهر' }).click()
  const salaryRow = page.getByRole('heading', { name: employeeName }).locator('xpath=ancestor::div[contains(@class, "space-y-3")][1]')
  await expect(salaryRow).toContainText('1250.5')
  await salaryRow.getByRole('button', { name: 'صرف راتب' }).click()
  const paymentDialog = page.getByRole('dialog')
  await expect(paymentDialog.getByLabel('مبلغ الدفعة')).toHaveValue('1250.5')
  await paymentDialog.getByLabel('حساب الصرف').click()
  await page.getByRole('option', { name: account.name }).click()
  await paymentDialog.getByRole('button', { name: 'تأكيد الصرف' }).click()
  await expect(paymentDialog).toBeHidden()
  await expect(salaryRow).toContainText('مدفوع')
  await expect(salaryRow).toContainText('مصروف رواتب مرحّل')
})
