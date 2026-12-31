import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ReportOutputMenu } from '../components/ReportOutputMenu'

let permissions: string[] = []
vi.mock('@/modules/identity', () => ({
  useCurrentUser: () => ({ data: { permissions } }),
}))

let root: Root | null = null
let host: HTMLDivElement | null = null
afterEach(() => { act(() => root?.unmount()); host?.remove(); root = null; host = null })

async function render(sensitive: boolean) {
  host = document.createElement('div')
  document.body.append(host)
  root = createRoot(host)
  await act(async () => {
    root!.render(<ReportOutputMenu sensitive={sensitive} onCsv={() => {}} onExcel={() => {}} onPdf={() => {}} onPrint={() => {}} />)
  })
  return host
}

describe('R17 report output menu gating', () => {
  it('hides sensitive output without reports.export.sensitive', async () => {
    permissions = ['reports.export.standard']
    const el = await render(true)
    expect(el.textContent).not.toContain('طباعة وتصدير')
  })

  it('shows sensitive output with both export permissions', async () => {
    permissions = ['reports.export.standard', 'reports.export.sensitive']
    const el = await render(true)
    expect(el.textContent).toContain('طباعة وتصدير')
  })

  it('shows standard output with standard permission only', async () => {
    permissions = ['reports.export.standard']
    const el = await render(false)
    expect(el.textContent).toContain('طباعة وتصدير')
  })

  it('hides all output without standard permission', async () => {
    permissions = ['reports.export.sensitive']
    const el = await render(false)
    expect(el.textContent).not.toContain('طباعة وتصدير')
  })
})
