import { expect, test } from '@playwright/test'

test('real Chromium login and Employees list/detail journey reaches PostgreSQL-backed API', async ({ page }) => {
  await page.goto('/login')
  await page.getByRole('button', { name: 'استخدام بيانات حساب المالك' }).click()
  await page.getByRole('button', { name: /تسجيل الدخول للمنظومة/ }).click()
  await expect(page).toHaveURL(/\/platform$/)

  await page.goto('/employees')
  await expect(page.getByRole('heading', { name: 'الموظفون' })).toBeVisible()
  await expect(page.getByText('DEV-EMP-001')).toBeVisible()
  await page.getByText('موظف اختبار محدث').click()
  await expect(page.getByRole('dialog')).toBeVisible()
  await expect(page.getByText('تاريخ التعيين')).toBeVisible()
  await expect(page.getByText('حالة الحساب')).toBeVisible()
})
