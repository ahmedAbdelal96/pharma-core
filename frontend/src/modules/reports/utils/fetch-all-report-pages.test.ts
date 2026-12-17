import { describe, expect, it, vi } from 'vitest'
import { fetchAllReportPages } from './fetch-all-report-pages'

describe('fetchAllReportPages', () => {
  it('fetches every result page with a bounded page size', async () => {
    const fetchPage = vi.fn(async (page: number, pageSize: number) => ({
      items: Array.from({ length: page === 1 ? 100 : 37 }, (_, index) => (page - 1) * pageSize + index),
      totalCount: 137,
    }))

    const result = await fetchAllReportPages(fetchPage)

    expect(result).toHaveLength(137)
    expect(fetchPage).toHaveBeenNthCalledWith(1, 1, 100, expect.any(AbortSignal))
    expect(fetchPage).toHaveBeenNthCalledWith(2, 2, 100, expect.any(AbortSignal))
  })

  it('rejects an oversized filtered result before returning a partial print job', async () => {
    const fetchPage = vi.fn(async () => ({ items: [{ id: 1 }], totalCount: 10_001 }))

    await expect(fetchAllReportPages(fetchPage)).rejects.toThrow('10,000')
    expect(fetchPage).toHaveBeenCalledTimes(1)
  })

  it('supports grouped result totals and terminates on an empty page', async () => {
    const fetchPage = vi.fn(async (page: number) => page === 1
      ? { items: [{ id: 1 }], totalGroupCount: 2 }
      : { items: [], totalGroupCount: 2 })

    await expect(fetchAllReportPages(fetchPage)).resolves.toEqual([{ id: 1 }])
    expect(fetchPage).toHaveBeenCalledTimes(2)
  })
})
