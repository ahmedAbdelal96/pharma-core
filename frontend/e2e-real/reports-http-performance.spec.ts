import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

function summarize(values: number[]) {
  const ordered = [...values].sort((left, right) => left - right)
  return {
    p50: ordered[Math.ceil(ordered.length * 0.50) - 1],
    p95: ordered[Math.ceil(ordered.length * 0.95) - 1],
    max: ordered.at(-1)!,
  }
}

test('authenticated reporting HTTP latency against populated isolated PostgreSQL data', async ({ page, request }) => {
  test.setTimeout(90_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const origin = new URL(page.url()).origin
  const apiRequest = page.context().request
  const queries = {
    sales: '/api/reports/sales-analysis?from=2026-11-18&to=2026-12-17&page=1&pageSize=25&sortBy=postedAtUtc&sortDirection=desc&groupBy=week',
    stock: '/api/reports/stock-availability?page=1&pageSize=25&sortBy=product&sortDirection=asc',
    history: '/api/reports/historical-sales?insertedFrom=2026-11-12&insertedTo=2026-11-14&page=1&pageSize=25&sortBy=insertedAt&sortDirection=desc',
  }
  for (const [name, path] of Object.entries(queries)) {
    const timings: number[] = []
    let coldMs = 0
    for (let sample = 0; sample < 31; sample++) {
      const started = performance.now()
      const response = await apiRequest.get(`${origin}${path}`)
      const elapsed = performance.now() - started
      expect(response.ok(), `${name} request ${sample + 1} failed: ${response.status()}`).toBeTruthy()
      const payload = await response.json() as { totalCount?: number; items?: unknown[] }
      if (sample === 0) console.log(`REPORT_DATA report=${name} matchingRows=${payload.totalCount ?? 'n/a'} firstPageRows=${payload.items?.length ?? 'n/a'}`)
      if (sample === 0) coldMs = elapsed
      else timings.push(elapsed)
    }
    const result = summarize(timings)
    console.log(`REPORT_HTTP report=${name} database=pharmacore_test_reports_20261216 rows=fixture-populated coldMs=${coldMs.toFixed(1)} warmSamples=${timings.length} warmP50Ms=${result.p50.toFixed(1)} warmP95Ms=${result.p95.toFixed(1)} warmMaxMs=${result.max.toFixed(1)} concurrency=1`)
  }

  const concurrentPath = `${origin}${queries.sales}`
  const concurrentStarted = performance.now()
  const concurrentResponses = await Promise.all(Array.from({ length: 8 }, () => apiRequest.get(concurrentPath)))
  const concurrentElapsed = performance.now() - concurrentStarted
  expect(concurrentResponses.every(response => response.ok())).toBeTruthy()
  console.log(`REPORT_HTTP_CONCURRENT report=sales-analysis concurrentRequests=8 totalMs=${concurrentElapsed.toFixed(1)} averageMs=${(concurrentElapsed / 8).toFixed(1)} dataset=isolated-fixture`)

  const exportStarted = performance.now()
  const exportResponse = await apiRequest.get(`${origin}/api/reports/sales-analysis/export.xlsx?from=2026-11-18&to=2026-12-17&page=1&pageSize=100&groupBy=week`)
  const exportBytes = await exportResponse.body()
  const exportMs = performance.now() - exportStarted
  expect(exportResponse.ok()).toBeTruthy()
  expect(exportBytes.subarray(0, 2).toString()).toBe('PK')
  console.log(`REPORT_EXPORT format=xlsx rows=full-filtered-result bytes=${exportBytes.length} durationMs=${exportMs.toFixed(1)} database=pharmacore_test_reports_20261216`)
})
