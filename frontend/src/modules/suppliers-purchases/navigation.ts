import { Building2, FileText, ShoppingCart } from 'lucide-react'

export const PURCHASES_NAVIGATION = [
  {
    id: 'purchases-list',
    title: 'فواتير المشتريات',
    path: '/purchases',
    icon: FileText,
    permission: 'purchases.view',
  },
  {
    id: 'purchases-new',
    title: 'فاتورة شراء جديدة',
    path: '/purchases/new',
    icon: ShoppingCart,
    permission: 'purchases.create',
  },
  {
    id: 'suppliers-list',
    title: 'شركات التوزيع والموردين',
    path: '/suppliers',
    icon: Building2,
    permission: 'suppliers.view',
  },
]
