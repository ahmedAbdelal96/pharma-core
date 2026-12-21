import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('financial activity and category reports render isolated Arabic A4 PDFs', async ({ page, request }, testInfo) => {
  test.setTimeout(90_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.addInitScript(() => { window.print = () => undefined })

  const documents = [
    { path: '/reports/financial-activity', title: 'حركة الحسابات المالية', file: 'r2-financial-activity.pdf' },
    { path: '/reports/financial-categories', title: 'المصروفات والإيرادات حسب التصنيف', file: 'r2-financial-categories.pdf' },
  ]
  for (const report of documents) {
    await page.goto(report.path)
    await expect(page.getByRole('heading', { name: report.title })).toBeVisible()
    await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
    await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
    const printDocument = page.locator('.report-print-document')
    await expect(printDocument).toBeAttached()
    await page.emulateMedia({ media: 'print' })
    await expect(printDocument).toBeVisible()
    await expect(printDocument.getByRole('heading', { name: report.title })).toBeVisible()
    const path = testInfo.outputPath(report.file)
    await page.pdf({ path, format: 'A4', printBackground: true, preferCSSPageSize: true })
    const pdf = await readFile(path)
    expect(pdf.subarray(0, 5).toString()).toBe('%PDF-')
    expect(pdf.length).toBeGreaterThan(2_000)
    expect(pdf.toString('latin1')).toContain('/MediaBox')
    await page.emulateMedia({ media: 'screen' })
  }
})
