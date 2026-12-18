import type { InventoryValuation } from '../types/reports.types'

export type InventoryValuationSummary =
  | { available: false }
  | { available: true; knownValueText: string; knownLayerCount: number; unknownLayerCount: number }

export function inventoryValuationSummary(data?: InventoryValuation): InventoryValuationSummary | null {
  if (!data) return null
  if (data.isHistorical && !data.historicalValuationAvailable) return { available: false }
  return {
    available: true,
    knownValueText: data.knownValueText,
    knownLayerCount: data.knownLayerCount,
    unknownLayerCount: data.unknownLayerCount,
  }
}
