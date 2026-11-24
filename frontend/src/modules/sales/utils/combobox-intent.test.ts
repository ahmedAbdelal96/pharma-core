import { describe, expect, it } from 'vitest'
import { resolveEnterIntent } from './combobox-intent'

describe('POS combobox Enter intent', () => {
  const items = [{ primaryIdentifier: 'SEARCH-1' }, { primaryIdentifier: '1234567890123' }]

  it('uses the exact identifier instead of a stale highlighted row', () => {
    expect(resolveEnterIntent('1234567890123', items, 0, false)).toEqual({ kind: 'select', index: 1 })
  })

  it('sends an unmatched scanner code to the authoritative resolver', () => {
    expect(resolveEnterIntent('9999999999999', items, 0, false)).toEqual({ kind: 'barcode', value: '9999999999999' })
  })

  it('requires deliberate keyboard movement before selecting a highlighted search row', () => {
    expect(resolveEnterIntent('paracetamol', items, 0, false)).toEqual({ kind: 'barcode', value: 'paracetamol' })
    expect(resolveEnterIntent('paracetamol', items, 0, true)).toEqual({ kind: 'select', index: 0 })
  })

  it('selects the only normal search result', () => {
    expect(resolveEnterIntent('paracetamol', [{ primaryIdentifier: null }], 0, false)).toEqual({ kind: 'select', index: 0 })
  })
})
