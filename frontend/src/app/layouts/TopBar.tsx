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
    <header className="sticky top-0 z-40 flex h-14 w-full items-center justify-between border-b border-slate-200/90 dark:border-slate-800 bg-white/95 dark:bg-slate-900/95 backdrop-blur-md px-4 sm:px-6 lg:px-8 shadow-xs">
      {/* Right side (in RTL): Brand Logo + Top Navigation */}
      <div className="flex items-center gap-4 sm:gap-6 h-full">
        <Link to="/" className="flex items-center gap-2 group shrink-0">
          <div className="flex size-8 items-center justify-center rounded-lg bg-primary text-primary-foreground shadow-2xs group-hover:bg-primary-hover transition-colors">
            <Activity className="size-4.5" />
          </div>
          <span className="text-sm font-extrabold tracking-tight text-foreground group-hover:text-primary transition-colors">
            PharmaCore
          </span>
        </Link>

        {/* The Single-Row Top Mega Navigation */}
        <div className="hidden md:flex items-center h-full">
          <TopMegaNav permissions={permissions} />
        </div>
      </div>

      {/* Left side (in RTL): Clean User Avatar & System Dropdown */}
      <div className="flex items-center shrink-0">
        <UserProfileDropdown
          pharmacyName={pharmacyName}
          branchName={branchName}
          userName={userName}
          userRole={userRole}
        />
      </div>
    </header>
  )
}
