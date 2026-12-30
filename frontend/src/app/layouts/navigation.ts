import type { LucideIcon } from 'lucide-react'
import {
  Activity,
  LayoutDashboard,
} from 'lucide-react'
import { IDENTITY_NAVIGATION } from '@/modules/identity/navigation'
import { EMPLOYEES_NAVIGATION } from '@/modules/employees/navigation'
import { SYSTEM_SETTINGS_NAVIGATION } from '@/modules/system-settings/navigation'
import { PRODUCTS_NAVIGATION } from '@/modules/products-catalog/navigation'
import { INVENTORY_NAVIGATION } from '@/modules/inventory/navigation'
import { LEGACY_IMPORT_NAVIGATION } from '@/modules/legacy-import/navigation'

export interface NavBadge {
  readonly text: string
  readonly variant: 'warning' | 'danger' | 'info' | 'neutral'
}

export interface NavItem {
  readonly id: string
  readonly title: string
  readonly path: string
  readonly icon: LucideIcon
  readonly badge?: NavBadge
  readonly hotkey?: string
  readonly permission?: string
}

export interface NavGroup {
  readonly id: string
  readonly label: string
  readonly items: readonly NavItem[]
}

/**
 * Platform Navigation Groups
 * Only routes and modules that actually exist in the platform are registered here.
 * Business modules register navigation only after their route and permission contract exists.
 */
export const PHARMACY_NAVIGATION_GROUPS: readonly NavGroup[] = [
  {
    id: 'platform-foundation',
    label: 'المنصة والنظام',
    items: [
      {
        id: 'platform-logs',
        title: 'سجل تشغيل المنصة',
        path: '/platform/logs',
        icon: Activity,
        permission: 'identity.audit.view',
      },
      // Dev-only component showcase (demo data); never in production nav.
      ...(import.meta.env.DEV
        ? [{
            id: 'template',
            title: 'معاينة المكونات الأساسية',
            path: '/template',
            icon: LayoutDashboard,
            permission: 'settings.admin.manage',
          }]
        : []),
      ...LEGACY_IMPORT_NAVIGATION,
    ],
  },
  {
    id: 'identity-access',
    label: 'الهوية والوصول',
    items: IDENTITY_NAVIGATION,
  },
  {
    id: 'employees',
    label: 'الموارد البشرية',
    items: EMPLOYEES_NAVIGATION,
  },
  {
    id: 'products-catalog',
    label: 'الكتالوج',
    items: PRODUCTS_NAVIGATION,
  },
  {
    id: 'inventory',
    label: 'المخزون',
    items: INVENTORY_NAVIGATION,
  },
  {
    id: 'system-settings',
    label: 'الإعدادات',
    items: SYSTEM_SETTINGS_NAVIGATION,
  },
]
