import type { LucideIcon } from 'lucide-react'
import {
  Activity,
  LayoutDashboard,
} from 'lucide-react'
import { IDENTITY_NAVIGATION } from '@/modules/identity/navigation'
import { EMPLOYEES_NAVIGATION } from '@/modules/employees/navigation'
import { SYSTEM_SETTINGS_NAVIGATION } from '@/modules/system-settings/navigation'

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
 * Future pharmacy business modules (Products, Inventory, Sales, Purchases) will register
 * their navigation dynamically when implemented.
 */
export const PHARMACY_NAVIGATION_GROUPS: readonly NavGroup[] = [
  {
    id: 'platform-foundation',
    label: 'المنصة والنظام',
    items: [
      {
        id: 'platform',
        title: 'حالة المنصة',
        path: '/platform',
        icon: Activity,
      },
      {
        id: 'template',
        title: 'معاينة المكونات الأساسية',
        path: '/template',
        icon: LayoutDashboard,
      },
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
    id: 'system-settings',
    label: 'الإعدادات',
    items: SYSTEM_SETTINGS_NAVIGATION,
  },
]
