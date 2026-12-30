import { act, useState, type ReactElement } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { afterEach, describe, expect, it, vi } from 'vitest'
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
