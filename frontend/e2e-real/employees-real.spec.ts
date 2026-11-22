import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'

test('real Chromium login and Employees list/detail journey reaches PostgreSQL-backed API', async ({ page }) => {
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
})
