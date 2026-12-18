import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

function summarize(values: number[]) {
  const ordered = [...values].sort((left, right) => left - right)
  return {
    p50: ordered[Math.ceil(ordered.length * 0.50) - 1],
    p95: ordered[Math.ceil(ordered.length * 0.95) - 1],
    p99: ordered[Math.ceil(ordered.length * 0.99) - 1],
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
    let firstRequestMs = 0
    let errors = 0
    for (let sample = 0; sample < 31; sample++) {
      const started = performance.now()
      const response = await apiRequest.get(`${origin}${path}`)
      const elapsed = performance.now() - started
      if (!response.ok()) errors++
      expect(response.ok(), `${name} request ${sample + 1} failed: ${response.status()}`).toBeTruthy()
      const payload = await response.json() as { totalCount?: number; items?: unknown[] }
      if (sample === 0) console.log(`REPORT_DATA report=${name} matchingRows=${payload.totalCount ?? 'n/a'} firstPageRows=${payload.items?.length ?? 'n/a'}`)
      if (sample === 0) firstRequestMs = elapsed
      else timings.push(elapsed)
    }
    const result = summarize(timings)
    const throughput = timings.length / (timings.reduce((total, value) => total + value, 0) / 1000)
    console.log(`REPORT_HTTP report=${name} database=${process.env.PHARMACORE_E2E_DATABASE_LABEL ?? 'isolated-pharmacore_test'} firstRequestMs=${firstRequestMs.toFixed(1)} warmSamples=${timings.length} p50Ms=${result.p50.toFixed(1)} p95Ms=${result.p95.toFixed(1)} p99Ms=${result.p99.toFixed(1)} maxMs=${result.max.toFixed(1)} throughputPerSecond=${throughput.toFixed(1)} errors=${errors} concurrency=1`)
  }

  const concurrentPath = `${origin}${queries.sales}`
  for (const concurrency of [1, 2, 4, 8]) {
    const samples = 8 * concurrency
    const timings: number[] = []
    let errors = 0
    const started = performance.now()
    for (let offset = 0; offset < samples; offset += concurrency) {
      const wave = await Promise.all(Array.from({ length: concurrency }, async () => {
        const requestStarted = performance.now()
        const response = await apiRequest.get(concurrentPath)
        const elapsed = performance.now() - requestStarted
        if (!response.ok()) errors++
        expect(response.ok(), `concurrent sales request failed: ${response.status()}`).toBeTruthy()
        return elapsed
      }))
      timings.push(...wave)
    }
    const elapsed = performance.now() - started
    const result = summarize(timings)
    const throughput = samples / (elapsed / 1000)
    console.log(`REPORT_HTTP_CONCURRENT report=sales-analysis concurrency=${concurrency} samples=${samples} p50Ms=${result.p50.toFixed(1)} p95Ms=${result.p95.toFixed(1)} p99Ms=${result.p99.toFixed(1)} maxMs=${result.max.toFixed(1)} throughputPerSecond=${throughput.toFixed(1)} errors=${errors} elapsedMs=${elapsed.toFixed(1)} database=${process.env.PHARMACORE_E2E_DATABASE_LABEL ?? 'isolated-pharmacore_test'}`)
  }

  const exportStarted = performance.now()
  const exportResponse = await apiRequest.get(`${origin}/api/reports/sales-analysis/export.xlsx?from=2026-11-18&to=2026-12-17&page=1&pageSize=100&groupBy=week`)
  const exportBytes = await exportResponse.body()
  const exportMs = performance.now() - exportStarted
  expect(exportResponse.ok()).toBeTruthy()
  expect(exportBytes.subarray(0, 2).toString()).toBe('PK')
  console.log(`REPORT_EXPORT format=xlsx rows=full-filtered-result bytes=${exportBytes.length} durationMs=${exportMs.toFixed(1)} database=${process.env.PHARMACORE_E2E_DATABASE_LABEL ?? 'isolated-pharmacore_test'}`)
})
