import { act } from 'react'
import { createRoot } from 'react-dom/client'
import { describe, expect, it, vi, beforeEach, afterEach } from 'vitest'
import App from './App'

vi.mock('@/modules/platform/components/PlatformStatusPanel', () => ({
  PlatformStatusPanel: () => <div>Platform status</div>,
}))

describe('App', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        headers: new Headers(),
        json: async () => ({
          productName: 'PharmaCore',
          databaseProvider: 'PostgreSQL',
          environment: 'Development',
          databaseConnected: true,
          checkedAtUtc: '2026-11-15T12:00:00Z',
        }),
      })
    )
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('identifies the PharmaCore application', async () => {
    const host = document.createElement('div')
    document.body.append(host)
    await act(async () => {
      createRoot(host).render(<App />)
    })

    expect(host.textContent).toContain('PharmaCore')
  })
})
