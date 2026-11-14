import { act } from 'react'
import { createRoot } from 'react-dom/client'
import { describe, expect, it, vi } from 'vitest'
import App from './App'

vi.mock('@/modules/platform/components/PlatformStatusPanel', () => ({
  PlatformStatusPanel: () => <div>Platform status</div>,
}))

describe('App', () => {
  it('identifies the PharmaCore application', async () => {
    const host = document.createElement('div')
    document.body.append(host)
    await act(async () => {
      createRoot(host).render(<App />)
    })

    expect(host.textContent).toContain('PharmaCore')
  })
})
