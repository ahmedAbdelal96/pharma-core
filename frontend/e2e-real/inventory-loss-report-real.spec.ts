import { expect, test } from '@playwright/test'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('owner reviews classified inventory losses on desktop and phone and exports the filtered result', async ({ page, request }) => {
  test.setTimeout(90_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const evidence = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-18')
  await mkdir(evidence, { recursive: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  const resultPromise = page.waitForResponse(response => response.url().includes('/api/reports/inventory-losses?'))
  await page.goto('/reports/inventory-losses?from=2026-12-18&to=2026-12-18')
  const response = await resultPromise
  expect(response.ok(), await response.text()).toBeTruthy()
  const result = await response.json() as { items: { reason: string; productNameAr: string; quantityNumerator: string; quantityDenominator: string }[]; totalCount: number; knownCostCount: number; unknownCostCount: number }
  expect(result.totalCount).toBeGreaterThan(0)
  expect(result.totalCount).toBe(result.knownCostCount + result.unknownCostCount)
  expect(result.items.every(item => item.reason !== 'CountCorrection')).toBeTruthy()
  await expect(page.getByRole('heading', { name: 'هالك المخزون' })).toBeVisible()
  await page.screenshot({ path: path.join(evidence, 'inventory-losses-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText(result.items[0]!.productNameAr).last()).toBeVisible()
  await page.screenshot({ path: path.join(evidence, 'inventory-losses-390.png'), fullPage: true })
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const download = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await download).suggestedFilename()).toMatch(/^pharmacore-inventory-losses-\d{14}\.csv$/)
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const workbook = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  expect((await workbook).suggestedFilename()).toMatch(/^pharmacore-inventory-losses-\d{14}\.xlsx$/)
})
