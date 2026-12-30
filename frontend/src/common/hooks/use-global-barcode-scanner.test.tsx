import { act, useState, type ReactElement } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { GlobalBarcodeScannerCapture } from '@/common/components/pharmacy/global-barcode-scanner-capture'

let root: Root | undefined
let host: HTMLElement | undefined

function render(ui: ReactElement) {
  host = document.createElement('div')
  document.body.append(host)
  root = createRoot(host)
  act(() => root?.render(ui))
  return host
}

afterEach(() => {
  act(() => root?.unmount())
  host?.remove()
  document.body.innerHTML = ''
  root = undefined
  host = undefined
})

function dispatchKey(target: Element, keyValue: string, timeStamp: number, code?: string) {
  const event = new KeyboardEvent('keydown', {
    key: keyValue,
    code: code ?? (/^[0-9]$/.test(keyValue) ? `Digit${keyValue}` : undefined),
    bubbles: true,
    cancelable: true,
  })
  Object.defineProperty(event, 'timeStamp', { value: timeStamp })
  act(() => {
    target.dispatchEvent(event)
  })
  return event
}

/** Simulates a keyboard-wedge scanner, including browser insertion of the first chars. */
function scan(target: Element, value: string, start = 1000, interval = 10) {
  ;[...value].forEach((char, index) => {
    const event = dispatchKey(target, char, start + index * interval)
    if (!event.defaultPrevented && target instanceof HTMLInputElement) {
      target.value += char
      target.dispatchEvent(new Event('input', { bubbles: true }))
    }
  })
  return dispatchKey(target, 'Enter', start + value.length * interval)
}

/** Scanner with NO Enter/Tab suffix configured: burst, then silence. */
function scanNoSuffix(target: Element, value: string, start = 1000, interval = 10) {
  ;[...value].forEach((char, index) => {
    const event = dispatchKey(target, char, start + index * interval)
    if (!event.defaultPrevented && target instanceof HTMLInputElement) {
      target.value += char
      target.dispatchEvent(new Event('input', { bubbles: true }))
    }
  })
  return start + (value.length - 1) * interval // last char timestamp
}

describe('GlobalBarcodeScannerCapture (reusable hidden capture)', () => {
  it('captures a scan while focus is on a button, no combobox click needed', async () => {
    const onScan = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <button type="button">حفظ</button>
      </div>,
    )
    const button = el.querySelector('button')!
    button.focus()
    scan(button, '6221234567891')
    await act(async () => {})
    expect(onScan).toHaveBeenCalledTimes(1)
    expect(onScan).toHaveBeenCalledWith('6221234567891')
  })

  it('restores a quantity field untouched when scanning from inside it', async () => {
    const onScan = vi.fn()
    function Screen() {
      const [quantity, setQuantity] = useState('2')
      return (
        <div>
          <GlobalBarcodeScannerCapture onScan={onScan} />
          <input aria-label="الكمية" value={quantity} onChange={(e) => setQuantity(e.target.value)} />
        </div>
      )
    }
    const el = render(<Screen />)
    const input = el.querySelector('input')!
    input.focus()
    input.setSelectionRange(1, 1)
    scan(input, '6221234567891')
    await act(async () => {})
    expect(onScan).toHaveBeenCalledWith('6221234567891')
    expect(input.value).toBe('2')
  })

  it('does not steal slow manual typing', async () => {
    const onScan = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <input aria-label="بحث" defaultValue="" />
      </div>,
    )
    const input = el.querySelector('input')!
    input.focus()
    scan(input, 'paracetamol', 1000, 150)
    await act(async () => {})
    expect(onScan).not.toHaveBeenCalled()
    expect(input.value).toBe('paracetamol')
  })

  it('handles a focused scanner combobox exactly once (no double add)', async () => {
    const onScan = vi.fn()
    const comboboxEnter = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <input
          aria-label="بحث الصنف"
          data-barcode-scan-clear="true"
          defaultValue=""
          onKeyDown={(e) => {
            if (e.key === 'Enter') comboboxEnter()
          }}
        />
      </div>,
    )
    const input = el.querySelector('input')!
    input.focus()
    scan(input, '6221234567891')
    await act(async () => {})
    expect(onScan).toHaveBeenCalledTimes(1)
    expect(comboboxEnter).not.toHaveBeenCalled()
    expect(input.value).toBe('')
  })

  it('ignores scans behind an open modal dialog', async () => {
    const onScan = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <div role="dialog" aria-modal="true">
          <button type="button">تأكيد</button>
        </div>
      </div>,
    )
    scan(el.querySelector('button')!, '6221234567891')
    await act(async () => {})
    expect(onScan).not.toHaveBeenCalled()
  })

  it('queues rapid repeated scans in order without loss', async () => {
    const order: string[] = []
    const onScan = vi.fn(async (barcode: string) => {
      await new Promise((resolve) => setTimeout(resolve, barcode.endsWith('1') ? 30 : 0))
      order.push(barcode)
    })
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <button type="button">بيع</button>
      </div>,
    )
    const button = el.querySelector('button')!
    scan(button, '11111111', 1000)
    scan(button, '22222222', 1200)
    await act(async () => {
      await new Promise((resolve) => setTimeout(resolve, 80))
    })
    expect(order).toEqual(['11111111', '22222222'])
  })

  it('is reusable in a second, different screen context', async () => {
    const onScan = vi.fn()
    const el = render(
      <section>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <select aria-label="المخزن" defaultValue="a">
          <option value="a">الرئيسي</option>
          <option value="b">الفرعي</option>
        </select>
      </section>,
    )
    const select = el.querySelector('select')!
    select.focus()
    scan(select, '6221234567891')
    await act(async () => {})
    expect(onScan).toHaveBeenCalledWith('6221234567891')
    expect(select.value).toBe('a')
  })
})

describe('GlobalBarcodeScannerCapture (no Enter/Tab suffix required)', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => vi.useRealTimers())

  const advance = async (ms: number) => {
    await act(async () => {
      vi.advanceTimersByTime(ms)
    })
  }

  it('completes a no-suffix EAN scan from a button after idle silence', async () => {
    const onScan = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <button type="button">حفظ</button>
      </div>,
    )
    const button = el.querySelector('button')!
    button.focus()
    scanNoSuffix(button, '6221234567891')
    await advance(79)
    expect(onScan).not.toHaveBeenCalled()
    await advance(1)
    expect(onScan).toHaveBeenCalledTimes(1)
    expect(onScan).toHaveBeenCalledWith('6221234567891')
  })

  it('completes a no-suffix CODE128 scan and restores the quantity field', async () => {
    const onScan = vi.fn()
    function Screen() {
      const [quantity, setQuantity] = useState('2')
      return (
        <div>
          <GlobalBarcodeScannerCapture onScan={onScan} />
          <input aria-label="الكمية" value={quantity} onChange={(e) => setQuantity(e.target.value)} />
        </div>
      )
    }
    const el = render(<Screen />)
    const input = el.querySelector('input')!
    input.focus()
    input.setSelectionRange(1, 1)
    scanNoSuffix(input, 'PHARMA-TEST-001')
    await advance(100)
    expect(onScan).toHaveBeenCalledWith('PHARMA-TEST-001')
    expect(input.value).toBe('2')
  })

  it('still completes immediately on Enter and on Tab suffixes', async () => {
    const onScan = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <button type="button">بيع</button>
      </div>,
    )
    const button = el.querySelector('button')!
    scan(button, '6221234567891', 1000)
    await act(async () => {})
    expect(onScan).toHaveBeenCalledTimes(1)
    scanNoSuffix(button, '6221234567892', 2000)
    dispatchKey(button, 'Tab', 2000 + 13 * 10)
    await act(async () => {})
    expect(onScan).toHaveBeenCalledTimes(2)
    await advance(500)
    expect(onScan).toHaveBeenCalledTimes(2)
  })

  it('does not double-count a terminator arriving just after idle completion', async () => {
    const onScan = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <button type="button">حفظ</button>
      </div>,
    )
    const button = el.querySelector('button')!
    const last = scanNoSuffix(button, '6221234567891', 1000)
    await advance(100)
    expect(onScan).toHaveBeenCalledTimes(1)
    const enter = dispatchKey(button, 'Enter', last + 110)
    await advance(500)
    expect(onScan).toHaveBeenCalledTimes(1)
    expect(enter.defaultPrevented).toBe(true)
  })

  it('queues rapid repeated no-suffix scans in order', async () => {
    const order: string[] = []
    const onScan = vi.fn(async (barcode: string) => {
      order.push(barcode)
    })
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <button type="button">بيع</button>
      </div>,
    )
    const button = el.querySelector('button')!
    scanNoSuffix(button, '11111111', 1000)
    await advance(100)
    scanNoSuffix(button, '22222222', 1300)
    await advance(100)
    expect(order).toEqual(['11111111', '22222222'])
  })

  it('does not steal a fast burst followed by slower manual typing', async () => {
    const onScan = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <input aria-label="بحث" defaultValue="" />
      </div>,
    )
    const input = el.querySelector('input')!
    input.focus()
    const last = scanNoSuffix(input, '6221234567891', 1000)
    // Human continues 60ms later at manual pace, then stops.
    const extra = dispatchKey(input, 'x', last + 60, 'KeyX')
    if (!extra.defaultPrevented) {
      input.value += 'x'
      input.dispatchEvent(new Event('input', { bubbles: true }))
    }
    await advance(500)
    expect(onScan).not.toHaveBeenCalled()
    expect(input.value).toBe('6221234567891x')
  })

  it('ignores a no-suffix scan behind an open modal dialog', async () => {
    const onScan = vi.fn()
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <div role="dialog" aria-modal="true">
          <button type="button">تأكيد</button>
        </div>
      </div>,
    )
    scanNoSuffix(el.querySelector('button')!, '6221234567891')
    await advance(500)
    expect(onScan).not.toHaveBeenCalled()
  })
})

describe('GlobalBarcodeScannerCapture (back-to-back boxes, no wait)', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => vi.useRealTimers())
  const advance = async (ms: number) => {
    await act(async () => {
      vi.advanceTimersByTime(ms)
    })
  }
  const screen = (onScan: (barcode: string) => void | Promise<void>) => {
    const el = render(
      <div>
        <GlobalBarcodeScannerCapture onScan={onScan} />
        <button type="button">بيع</button>
      </div>,
    )
    return el.querySelector('button')!
  }

  it('adds three no-suffix boxes back-to-back with tight gaps, never merging', async () => {
    const order: string[] = []
    const button = screen((barcode) => { order.push(barcode) })
    scanNoSuffix(button, '1111111111111', 1000) // last char 1120
    scanNoSuffix(button, '2222222222222', 1180) // 60ms gap: before idle fires
    scanNoSuffix(button, '3333333333333', 1360) // 60ms gap again
    await advance(80)
    expect(order).toEqual(['1111111111111', '2222222222222', '3333333333333'])
  })

  it('adds the same item repeatedly (quantity), never deduping', async () => {
    const order: string[] = []
    const button = screen((barcode) => { order.push(barcode) })
    scanNoSuffix(button, '6221234567891', 1000)
    scanNoSuffix(button, '6221234567891', 1180)
    scanNoSuffix(button, '6221234567891', 1600) // realistic 300ms box gap
    await advance(80)
    expect(order).toEqual(['6221234567891', '6221234567891', '6221234567891'])
  })

  it('mixes suffix and no-suffix scans in order', async () => {
    const order: string[] = []
    const button = screen((barcode) => { order.push(barcode) })
    scan(button, '1111111111111', 1000) // Enter suffix
    scanNoSuffix(button, '2222222222222', 1200) // no suffix
    scanNoSuffix(button, '3333333333333', 1380) // tight gap, then Tab
    dispatchKey(button, 'Tab', 1380 + 13 * 10)
    await advance(500)
    expect(order).toEqual(['1111111111111', '2222222222222', '3333333333333'])
  })

  it('preserves order when the handler is slower than the scans', async () => {
    const order: string[] = []
    const button = screen(async (barcode) => {
      await new Promise((resolve) => setTimeout(resolve, 250))
      order.push(barcode)
    })
    scanNoSuffix(button, '1111111111111', 1000)
    scanNoSuffix(button, '2222222222222', 1180)
    scanNoSuffix(button, '3333333333333', 1360)
    await advance(80)
    expect(order).toEqual([])
    await act(async () => {
      await vi.advanceTimersByTimeAsync(750)
    })
    expect(order).toEqual(['1111111111111', '2222222222222', '3333333333333'])
  })
})
