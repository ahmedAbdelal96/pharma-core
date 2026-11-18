import { Activity, PanelLeftClose, PanelLeftOpen, ShieldCheck, Store, User } from 'lucide-react'
import { Link, useNavigate } from 'react-router-dom'
import { usePlatformStatus } from '@/modules/platform/hooks/usePlatformStatus'
import { ApiError } from '@/common/api/api-error'
import { cn } from '@/common/utils/cn'
import { useCurrentUser, useLogout } from '@/modules/identity/hooks/use-auth'
import { Button } from '@/common/components/ui/button'

export interface TopBarProps {
  readonly sidebarCollapsed: boolean
  readonly onToggleCollapse: () => void
  readonly onToggleMobileSidebar: () => void
  readonly pharmacyName?: string
  readonly branchName?: string
  readonly userName?: string
  readonly userRole?: string
}

/**
 * TopBar connected directly to backend platform status.
 * Reflects real system status and technical preview indicators.
 */
export function TopBar({
  sidebarCollapsed,
  onToggleCollapse,
  onToggleMobileSidebar,
  pharmacyName,
  branchName,
  userName,
  userRole,
}: TopBarProps) {
  const navigate = useNavigate()
  const { data: currentUser } = useCurrentUser({ enabled: !userName })
  const logout = useLogout()
  const { data: status, isSuccess, isError, isLoading, error } = usePlatformStatus()

  const isAuthRequired = isError && error instanceof ApiError && (error.status === 401 || error.status === 403)
  const isDbUnavailable = isError && error instanceof ApiError && error.status === 503

  const statusLabel = isSuccess
    ? 'الخادم متصل'
    : isLoading
    ? 'جاري التحقق...'
    : isAuthRequired
    ? 'يتطلب تسجيل الدخول'
    : isDbUnavailable
    ? 'قاعدة البيانات غير متاحة'
    : 'تعذر الاتصال بالخادم'

  return (
    <header className="sticky top-0 z-30 flex h-14 w-full items-center justify-between border-b border-border bg-card/95 px-3 backdrop-blur-md sm:px-4 shadow-2xs">
      {/* Right side (in RTL): Toggle Button + Brand Logo & Title */}
      <div className="flex items-center gap-2 sm:gap-3">
        {/* Mobile menu trigger */}
        <button
          type="button"
          onClick={onToggleMobileSidebar}
          className="inline-flex size-8 items-center justify-center rounded-lg border border-border text-muted-foreground hover:bg-muted lg:hidden"
          aria-label="فتح القائمة الرئيسية"
        >
          <Activity className="size-4.5" />
        </button>

        {/* Desktop Sidebar Collapse Toggle */}
        <button
          type="button"
          onClick={onToggleCollapse}
          className="hidden lg:inline-flex size-8 items-center justify-center rounded-lg border border-border text-muted-foreground hover:bg-muted hover:text-foreground transition-colors"
          title={sidebarCollapsed ? 'توسيع القائمة الجانبية' : 'طي القائمة الجانبية'}
          aria-label={sidebarCollapsed ? 'توسيع القائمة الجانبية' : 'طي القائمة الجانبية'}
        >
          {sidebarCollapsed ? (
            <PanelLeftOpen className="size-4.5" />
          ) : (
            <PanelLeftClose className="size-4.5" />
          )}
        </button>

        <Link to="/" className="flex items-center gap-2 group">
          <div className="flex size-8 items-center justify-center rounded-lg bg-primary text-primary-foreground shadow-2xs group-hover:bg-primary-hover transition-colors">
            <Activity className="size-4.5" />
          </div>
          <span className="text-sm font-extrabold tracking-tight text-foreground group-hover:text-primary transition-colors">
            PharmaCore
          </span>
        </Link>

        {pharmacyName && (
          <>
            <span className="hidden sm:inline-block h-4 w-px bg-border" aria-hidden="true" />
            <div className="hidden sm:flex items-center gap-1.5 rounded-md border border-border bg-muted/50 px-2 py-0.5 text-xs text-muted-foreground">
              <Store className="size-3 text-primary" />
              <span className="font-semibold text-foreground">{pharmacyName}</span>
              {branchName && (
                <>
                  <span className="text-muted-foreground/40">·</span>
                  <span>{branchName}</span>
                </>
              )}
            </div>
          </>
        )}

        {/* Technical Preview Pill if no branch specified */}
        {!pharmacyName && (
          <span className="hidden sm:inline-flex items-center gap-1 rounded-md border border-border bg-muted/60 px-2 py-0.5 text-[11px] font-medium text-muted-foreground">
            <ShieldCheck className="size-3 text-primary" />
            <span>معاينة فنية للمنصة</span>
          </span>
        )}
      </div>

      {/* Left side (in RTL): Real System Status Indicator & User/Preview badge */}
      <div className="flex items-center gap-3">
        <Link
          to="/platform"
          className="flex items-center gap-2 rounded-lg border border-border bg-card px-2.5 py-1 text-xs text-muted-foreground hover:bg-muted hover:text-foreground transition-colors shadow-2xs"
          title="معاينة تفاصيل اتصال المنصة وقاعدة البيانات"
        >
          <span
            className={cn(
              'size-2 rounded-full',
              isSuccess && 'bg-success',
              isLoading && 'bg-warning animate-pulse',
              isAuthRequired && 'bg-warning',
              (isDbUnavailable || (isError && !isAuthRequired)) && 'bg-destructive'
            )}
          />
          <span className="font-medium text-foreground">
            {statusLabel}
          </span>
          {isSuccess && status?.databaseProvider && (
            <span className="hidden md:inline-block text-[10px] text-muted-foreground font-mono">
              ({status.databaseProvider})
            </span>
          )}
        </Link>

        {(userName ?? currentUser?.displayName) && (
          <div className="hidden sm:flex items-center gap-2 rounded-lg border border-border bg-card px-2 py-1 text-xs text-muted-foreground">
            <div className="flex size-5 items-center justify-center rounded bg-primary-muted text-primary">
              <User className="size-3" />
            </div>
            <div className="text-start leading-none">
              <span className="font-semibold text-foreground">{userName ?? currentUser?.displayName}</span>
              {userRole && <span className="ms-1 text-[10px] text-muted-foreground">({userRole})</span>}
            </div>
          </div>
        )}
        <Button type="button" variant="outline" size="sm" disabled={logout.isPending} onClick={() => logout.mutate(undefined, { onSuccess: () => navigate('/login', { replace: true }) })}>خروج</Button>
      </div>
    </header>
  )
}
