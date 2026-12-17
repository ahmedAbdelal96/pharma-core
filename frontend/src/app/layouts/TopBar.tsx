import { Activity } from 'lucide-react'
import { Link } from 'react-router-dom'
import { useCurrentUser } from '@/modules/identity/hooks/use-auth'
import { TopMegaNav } from './TopMegaNav'
import { UserProfileDropdown } from './UserProfileDropdown'

export interface TopBarProps {
  readonly pharmacyName?: string
  readonly branchName?: string
  readonly userName?: string
  readonly userRole?: string
  readonly permissions?: readonly string[]
}

/**
 * Clean Single-Row TopBar:
 * [Logo + TopMegaNav] on the right, and single [UserProfileDropdown] on the left.
 */
export function TopBar({
  pharmacyName,
  branchName,
  userName,
  userRole,
  permissions: propPermissions,
}: TopBarProps) {
  const { data: currentUser } = useCurrentUser({ enabled: !userName })
  const permissions =
    propPermissions ??
    currentUser?.permissions ??
    (userName ? ['inventory.stock.view', 'suppliers.view', 'purchases.view'] : [])

  return (
    <header className="sticky top-0 z-40 flex w-full flex-wrap items-center justify-between border-b border-border bg-white px-4 shadow-xs print:hidden dark:border-slate-800 dark:bg-slate-900 xl:h-14 xl:flex-nowrap sm:px-6 lg:px-8">
      {/* Right side (in RTL): Brand Logo + Top Navigation */}
      <div className="flex h-14 min-w-0 flex-1 items-center gap-4 sm:gap-6">
        <Link to="/" className="flex items-center gap-2 group shrink-0">
          <div className="flex size-8 items-center justify-center rounded-lg bg-primary text-primary-foreground shadow-2xs group-hover:bg-primary-hover transition-colors">
            <Activity className="size-4.5" />
          </div>
          <span className="text-sm font-extrabold tracking-tight text-foreground group-hover:text-primary transition-colors">
            PharmaCore
          </span>
        </Link>

        {/* The Single-Row Top Mega Navigation */}
        <div className="hidden h-full min-w-0 flex-1 items-center xl:flex">
          <TopMegaNav permissions={permissions} />
        </div>
      </div>

      {/* Left side (in RTL): Clean User Avatar & System Dropdown */}
      <div className="flex h-14 shrink-0 items-center">
        <UserProfileDropdown
          pharmacyName={pharmacyName}
          branchName={branchName}
          userName={userName}
          userRole={userRole}
        />
      </div>
      <div className="-mx-4 flex max-w-full items-center border-t border-border px-3 xl:hidden">
        <TopMegaNav permissions={permissions} />
      </div>
    </header>
  )
}
