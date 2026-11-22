import { apiClient } from '@/common/api/api-client'
import type { InventoryStockDetail, InventoryStockPage } from '../types/inventory.types'

const queryString = (params: Record<string, string | number | undefined>) => new URLSearchParams(Object.entries(params).filter(([, value]) => value !== undefined && value !== '').map(([key, value]) => [key, String(value)])).toString()

export const inventoryApi = {
  stock: (params: { page: number; pageSize: number; search?: string; lifecycle?: string }) => apiClient.get<InventoryStockPage>(`/inventory/stock?${queryString(params)}`, { activity: 'background' }),
  stockDetail: (productId: string) => apiClient.get<InventoryStockDetail>(`/inventory/stock/${productId}`, { activity: 'background' }),
}
