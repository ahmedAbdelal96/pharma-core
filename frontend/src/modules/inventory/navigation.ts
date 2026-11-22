import { Boxes } from 'lucide-react'

export const INVENTORY_NAVIGATION = [{ id: 'inventory-stock', title: 'الرصيد والمخزون', path: '/inventory/stock', icon: Boxes, permission: 'inventory.stock.view' }] as const
