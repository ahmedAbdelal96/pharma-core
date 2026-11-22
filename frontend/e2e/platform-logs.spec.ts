import { expect, test } from '@playwright/test'

const logs = {
  items: [
    {
      id: '2026-11-22:2',
      timestampUtc: '2026-11-22T10:15:00Z',
      level: 'Error',
      category: 'PharmaCore.Api.Database',
      eventId: 20004,
      message: 'تعذر الاتصال بقاعدة البيانات.',
      exceptionType: 'Npgsql.PostgresException',
      exceptionMessage: 'فشل الاتصال الآمن بقاعدة البيانات.',
      httpMethod: 'GET',
      requestPath: '/api/auth/login',
      statusCode: 503,
      durationMs: 412.4,
      correlationId: 'trace-2026-11-22-001',
      userId: 'anonymous',
    },
  ],
  page: 1,
  pageSize: 25,
  totalCount: 1,
  totalPages: 1,
  summary: { total: 4, information: 2, warning: 1, error: 1, critical: 0, other: 0 },
  date: '2026-11-22',
}

test('authorized reviewer can inspect colored daily platform logs', async ({ page }) => {
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ userId: 'owner', username: 'owner', displayName: 'مالك الصيدلية', status: 'Active', mustChangePassword: false, permissions: ['platform.status.view', 'identity.audit.view'], roles: [] }) })
  })
  await page.route('**/api/platform/status', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ productName: 'PharmaCore', environment: 'Development', databaseProvider: 'PostgreSQL', databaseConnected: true, checkedAtUtc: new Date().toISOString() }) })
  })
  await page.route('**/api/platform/logs/days', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify([{ date: '2026-11-22', entryCount: 4 }]) })
  })
  await page.route('**/api/platform/logs?*', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(logs) })
  })

  await page.goto('/platform/logs')
  await expect(page.getByRole('heading', { name: 'سجل تشغيل المنصة' })).toBeVisible()
  await expect(page.getByText('ملفات يومية')).toBeVisible()
  await expect(page.getByText('تعذر الاتصال بقاعدة البيانات.')).toBeVisible()
  await expect(page.getByText('مشكلة', { exact: true }).first()).toBeVisible()

  await page.getByText('تعذر الاتصال بقاعدة البيانات.').click()
  await expect(page.getByRole('dialog')).toContainText('تفاصيل سجل التشغيل')
  await expect(page.getByRole('dialog')).toContainText('trace-2026-11-22-001')
  await page.getByRole('button', { name: 'إغلاق', exact: true }).click()
  await expect(page.getByRole('dialog')).not.toBeVisible()
})
