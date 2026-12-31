import { describe, it, expect, vi, afterEach } from 'vitest'
import { createRoot } from 'react-dom/client'
import { act } from 'react'
import { Combobox, type ComboboxOption } from './combobox'

const testOptions: ComboboxOption[] = [
  { value: 'tab', label: 'أقراص (Tablets)', description: 'عن طريق الفم' },
  { value: 'syr', label: 'شراب (Syrup)', description: 'سوائل فموية' },
  { value: 'inj', label: 'حقن (Injection)', description: 'عضلي / وريدي' },
]

describe('Combobox Foundation', () => {
  afterEach(() => {
    document.body.innerHTML = ''
  })
  it('renders closed by default with placeholder and accessibility attributes', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    await act(async () => {
      createRoot(host).render(
        <Combobox
          options={testOptions}
          value={null}
          onChange={() => {}}
          placeholder="اختر الشكل الدوائي"
        />
      )
    })

    const trigger = host.querySelector('button[role="combobox"]')
    expect(trigger).toBeTruthy()
    expect(trigger?.getAttribute('aria-expanded')).toBe('false')
    expect(trigger?.getAttribute('aria-haspopup')).toBe('listbox')
    expect(host.textContent).toContain('اختر الشكل الدوائي')
  })

  it('opens on click, renders options with role="option", and selects item', async () => {
    const host = document.createElement('div')
    document.body.append(host)
    const handleChange = vi.fn()

    await act(async () => {
      createRoot(host).render(
        <Combobox
          options={testOptions}
          value={null}
          onChange={handleChange}
        />
      )
    })

    const trigger = host.querySelector('button[role="combobox"]')
    await act(async () => {
      trigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    expect(trigger?.getAttribute('aria-expanded')).toBe('true')
    const listbox = document.body.querySelector('ul[role="listbox"]')
    expect(listbox).toBeTruthy()
    expect(host.querySelector('ul[role="listbox"]')).toBeNull()

    const options = document.body.querySelectorAll('li[role="option"]')
    expect(options.length).toBe(3)

    // Click second option (شراب)
    await act(async () => {
      options[1].dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    expect(handleChange).toHaveBeenCalledWith('syr')
  })

  it('supports keyboard navigation: ArrowDown, Enter, and Escape', async () => {
    const host = document.createElement('div')
    document.body.append(host)
    const handleChange = vi.fn()

    await act(async () => {
      createRoot(host).render(
        <Combobox
          options={testOptions}
          value={null}
          onChange={handleChange}
        />
      )
    })

    const trigger = host.querySelector('button[role="combobox"]')
    // Open via Enter key
    await act(async () => {
      trigger?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }))
    })
    expect(trigger?.getAttribute('aria-expanded')).toBe('true')

    const input = document.body.querySelector('input[type="text"]')
    expect(input).toBeTruthy()

    // Move to next item via ArrowDown
    await act(async () => {
      input?.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }))
    })

    // Select via Enter
    await act(async () => {
      input?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }))
    })
    expect(handleChange).toHaveBeenCalledWith('syr')
  })

  it('supports async server search with debouncing', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    const asyncSearchMock = vi.fn().mockResolvedValue([
      { value: 'panadol', label: 'بانادول إكسترا' },
    ])

    await act(async () => {
      createRoot(host).render(
        <Combobox
          asyncSearch={asyncSearchMock}
          onChange={() => {}}
          debounceMs={50}
        />
      )
    })

    const trigger = host.querySelector('button[role="combobox"]')
    await act(async () => {
      trigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    const searchInput = document.body.querySelector('input[type="text"]') as HTMLInputElement
    expect(searchInput).toBeTruthy()

    const nativeInputValueSetter = Object.getOwnPropertyDescriptor(
      window.HTMLInputElement.prototype,
      'value'
    )?.set

    await act(async () => {
      nativeInputValueSetter?.call(searchInput, 'بانا')
      searchInput.dispatchEvent(new Event('input', { bubbles: true }))
    })

    // Wait for debounced execution
    await act(async () => {
      await new Promise((r) => setTimeout(r, 100))
    })

    expect(asyncSearchMock).toHaveBeenCalledWith('بانا')
  })

  it('allows clearing selected option', async () => {
    const host = document.createElement('div')
    document.body.append(host)
    const handleChange = vi.fn()

    await act(async () => {
      createRoot(host).render(
        <Combobox
          options={testOptions}
          value="tab"
          onChange={handleChange}
          clearable={true}
        />
      )
    })

    const clearBtn = host.querySelector('[aria-label="مسح الاختيار"]')
    expect(clearBtn).toBeTruthy()

    await act(async () => {
      clearBtn?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    expect(handleChange).toHaveBeenCalledWith(null)
  })

  it('portals dropdown outside overflow containers and supports searchable={false}', async () => {
    const host = document.createElement('div')
    host.style.overflow = 'hidden'
    document.body.append(host)
    const handleChange = vi.fn()

    await act(async () => {
      createRoot(host).render(
        <Combobox
          options={testOptions}
          value="tab"
          onChange={handleChange}
          searchable={false}
          clearable={false}
        />
      )
    })

    const trigger = host.querySelector('button[role="combobox"]') as HTMLButtonElement
    await act(async () => {
      trigger.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    expect(host.querySelector('ul[role="listbox"]')).toBeNull()
    const portaledListbox = document.body.querySelector('ul[role="listbox"]')
    expect(portaledListbox).toBeTruthy()
    expect(document.body.querySelector('input[role="searchbox"]')).toBeNull()

    await act(async () => {
      trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }))
    })
    await act(async () => {
      trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }))
    })

    expect(handleChange).toHaveBeenCalledWith('syr')
  })
})
