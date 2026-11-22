import { useQuery } from '@tanstack/react-query'
import { inventoryApi } from '../services/inventory.api'

export const inventoryKeys = {
  all: ['inventory'] as const,
  stock: (params: Record<string, unknown>) => ['inventory', 'stock', params] as const,
}

export function useInventoryStock(params: { page: number; pageSize: number; search: string; lifecycle?: string }) {
  return useQuery({ queryKey: inventoryKeys.stock(params), queryFn: () => inventoryApi.stock(params) })
}

export function useInventoryStockDetail(productId?: string) {
  return useQuery({ queryKey: ['inventory', 'stock-detail', productId], queryFn: () => inventoryApi.stockDetail(productId!), enabled: Boolean(productId) })
}
