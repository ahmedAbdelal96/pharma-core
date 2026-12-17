export interface ReportPage<T> { items: T[]; totalCount?: number; totalGroupCount?: number }

export async function fetchAllReportPages<T>(fetchPage: (page: number, pageSize: number, signal: AbortSignal) => Promise<ReportPage<T>>, limit = 10_000): Promise<T[]> {
  const controller = new AbortController()
  const result: T[] = []
  try {
    for (let page = 1; ; page++) {
      const value = await fetchPage(page, 100, controller.signal)
      const totalCount = value.totalCount ?? value.totalGroupCount ?? 0
      if (totalCount > limit) throw new Error(`النتيجة أكبر من الحد الآمن للطباعة (${limit.toLocaleString('ar-EG-u-nu-latn')} سجل). ضيّق الفلاتر.`)
      result.push(...value.items)
      if (result.length >= totalCount || value.items.length === 0) return result
    }
  } catch (error) {
    controller.abort()
    throw error
  }
}
