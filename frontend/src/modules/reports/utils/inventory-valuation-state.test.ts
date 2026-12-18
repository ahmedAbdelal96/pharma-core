import { describe, expect, it } from 'vitest'
import type { InventoryValuation } from '../types/reports.types'
import { inventoryValuationSummary } from './inventory-valuation-state'

const valuation = (overrides: Partial<InventoryValuation>): InventoryValuation => ({
  asOfBusinessDate: '2026-12-18', isHistorical: true, historicalValuationAvailable: false,
  items: [], page: 1, pageSize: 25, totalCount: 0, knownValueText: '0',
  knownLayerCount: 0, unknownLayerCount: 0, historicalValuationStatus: 'غير متاح', ...overrides,
})

describe('inventory valuation snapshot availability', () => {
  it('does not present unavailable history as a zero valuation', () => {
    expect(inventoryValuationSummary(valuation({}))).toEqual({ available: false })
  })

  it('preserves a verified zero for an available historical snapshot', () => {
    expect(inventoryValuationSummary(valuation({ historicalValuationAvailable: true }))).toEqual({
      available: true, knownValueText: '0', knownLayerCount: 0, unknownLayerCount: 0,
    })
  })

  it('keeps current valuation available independently of historical tracking', () => {
    expect(inventoryValuationSummary(valuation({ isHistorical: false, historicalValuationAvailable: false }))).toEqual({
      available: true, knownValueText: '0', knownLayerCount: 0, unknownLayerCount: 0,
    })
  })
})
