import { useState, useRef, useEffect } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import {
  ChevronDown,
  KeyRound,
  LogOut,
  Server,
  ShieldCheck,
  Store,
  User,
} from 'lucide-react'
import { cn } from '@/common/utils/cn'
import { useCurrentUser, useLogout } from '@/modules/identity/hooks/use-auth'
import { usePlatformStatus } from '@/modules/platform/hooks/usePlatformStatus'
import { ApiError } from '@/common/api/api-error'

export interface UserProfileDropdownProps {
  readonly pharmacyName?: string
  readonly branchName?: string
  readonly userName?: string
  readonly userRole?: string
}

export function UserProfileDropdown({
  pharmacyName,
  branchName,
  userName,
  userRole,
}: UserProfileDropdownProps) {
  const [isOpen, setIsOpen] = useState(false)
  const dropdownRef = useRef<HTMLDivElement>(null)
  const navigate = useNavigate()
  const logout = useLogout()

  const { data: currentUser } = useCurrentUser({ enabled: !userName })
  const { isSuccess, isError, isLoading, error } = usePlatformStatus()

  // Close dropdown on outside click
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (dropdownRef.current && !dropdownRef.current.contains(event.target as Node)) {
        setIsOpen(false)
      }
    }
    document.addEventListener('mousedown', handleClickOutside)
    return () => document.removeEventListener('mousedown', handleClickOutside)
  }, [])

  const displayName = userName ?? currentUser?.displayName ?? 'المستخدم'
  const username = currentUser?.username
  const roleName = userRole ?? (currentUser?.roles && currentUser.roles.length > 0 ? currentUser.roles[0].nameAr : 'صلاحية النظام')

  const isAuthRequired = isError && error instanceof ApiError && (error.status === 401 || error.status === 403)
  const isDbUnavailable = isError && error instanceof ApiError && error.status === 503

  const statusLabel = isSuccess
    ? 'الخادم متصل'
    : isLoading
    ? 'جاري التحقق...'
    : isAuthRequired
    ? 'تسجيل الدخول مطلوب'
    : isDbUnavailable
    ? 'قاعدة البيانات غير متاحة'
    : 'تعذر الاتصال بالخادم'

  // Get initial letters for fallback avatar
  const initials = displayName
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0])
    .join('') || 'U'

  return (
    <div ref={dropdownRef} className="relative select-none">
      {/* Trigger: User Avatar Button */}
      <button
        type="button"
        onClick={() => setIsOpen(!isOpen)}
        className={cn(
          'flex items-center gap-2.5 rounded-full p-1 pe-2.5 transition-all cursor-pointer border',
          isOpen
            ? 'border-primary/40 bg-muted/80 ring-2 ring-primary/20'
            : 'border-border/80 bg-card hover:bg-muted/70 hover:border-border'
        )}
        aria-expanded={isOpen}
        aria-haspopup="true"
        aria-label="قائمة المستخدم والنظام"
      >
        {/* Avatar circle with online status dot */}
        <div className="relative flex size-8 shrink-0 items-center justify-center rounded-full bg-primary/10 text-primary border border-primary/20 font-bold text-xs shadow-2xs">
          <span aria-hidden="true">{initials}</span>
          {/* Status Indicator Dot on Avatar */}
          <span
            className={cn(
              'absolute bottom-0 end-0 size-2.5 rounded-full ring-2 ring-white dark:ring-card',
              isSuccess && 'bg-emerald-500',
              isLoading && 'bg-amber-400 animate-pulse',
              (isDbUnavailable || isError) && 'bg-rose-500'
            )}
            title={statusLabel}
          />
        </div>

        {/* User name snippet for desktop */}
        <div className="hidden sm:flex flex-col text-start leading-tight">
          <span className="text-xs font-bold text-foreground max-w-[120px] truncate">
            {displayName}
          </span>
          <span className="text-[10px] text-muted-foreground font-medium truncate max-w-[120px]">
            {roleName}
          </span>
        </div>

        <ChevronDown
          className={cn(
            'size-3.5 text-muted-foreground transition-transform duration-200',
            isOpen && 'rotate-180 text-foreground'
          )}
        />
      </button>

      {/* Dropdown Menu */}
      {isOpen && (
        <div
          className="absolute top-[calc(100%+8px)] end-0 z-50 w-72 rounded-2xl border border-border bg-white dark:bg-card p-2 shadow-2xl animate-in fade-in slide-in-from-top-2 duration-150"
          role="menu"
        >
          {/* User Info Header */}
          <div className="flex items-center gap-3 border-b border-border/70 p-3 mb-1">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-full bg-primary text-primary-foreground font-extrabold text-sm shadow-xs">
              {initials}
            </div>
            <div className="min-w-0 flex-1">
              <h4 className="text-sm font-bold text-foreground truncate">{displayName}</h4>
              <p className="text-xs text-muted-foreground font-mono truncate">
                {username ? `@${username}` : roleName}
              </p>
            </div>
          </div>

          {/* System & Context Status Info */}
          <div className="p-2 space-y-1.5 border-b border-border/70 mb-1 text-xs">
            {/* Pharmacy & Branch */}
            <div className="flex items-center justify-between text-muted-foreground py-1 px-1.5 rounded-md bg-muted/40">
              <span className="flex items-center gap-1.5">
                <Store className="size-3.5 text-primary" />
                <span>الفرع:</span>
              </span>
              <span className="font-semibold text-foreground truncate max-w-[140px]">
                {pharmacyName ? `${pharmacyName}${branchName ? ` · ${branchName}` : ''}` : 'الفرع الرئيسي'}
              </span>
            </div>

            {/* Platform / Database Status */}
            <Link
              to="/platform"
              onClick={() => setIsOpen(false)}
              className="flex items-center justify-between py-1 px-1.5 rounded-md text-muted-foreground hover:bg-muted transition-colors group"
            >
              <span className="flex items-center gap-1.5">
                <Server className="size-3.5 text-primary group-hover:text-primary-hover" />
                <span>حالة الخادم:</span>
              </span>
              <span className="flex items-center gap-1.5 font-medium text-foreground">
                <span
                  className={cn(
                    'size-2 rounded-full',
                    isSuccess && 'bg-emerald-500',
                    isLoading && 'bg-amber-400 animate-pulse',
                    (isDbUnavailable || isError) && 'bg-rose-500'
                  )}
                />
                <span>{statusLabel}</span>
              </span>
            </Link>

            {/* Technical Preview Badge */}
            <div className="flex items-center justify-between py-1 px-1.5 text-muted-foreground">
              <span className="flex items-center gap-1.5">
                <ShieldCheck className="size-3.5 text-primary" />
                <span>الإصدار:</span>
              </span>
              <span className="font-mono text-[11px] text-muted-foreground bg-muted px-1.5 py-0.2 rounded border border-border/60">
                PharmaCore 2.0
              </span>
            </div>
          </div>

          {/* Action Links */}
          <div className="space-y-0.5">
            <Link
              to="/identity/me"
              onClick={() => setIsOpen(false)}
              className="flex items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-semibold text-foreground hover:bg-muted transition-colors"
              role="menuitem"
            >
              <User className="size-4 text-muted-foreground" />
              <span>الملف الشخصي وحسابي</span>
            </Link>

            <Link
              to="/identity/me"
              onClick={() => setIsOpen(false)}
              className="flex items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-semibold text-foreground hover:bg-muted transition-colors"
              role="menuitem"
            >
              <KeyRound className="size-4 text-muted-foreground" />
              <span>تغيير كلمة المرور</span>
            </Link>
          </div>

          {/* Logout Action */}
          <div className="border-t border-border/70 mt-1 pt-1">
            <button
              type="button"
              disabled={logout.isPending}
              onClick={() => {
                setIsOpen(false)
                logout.mutate(undefined, { onSuccess: () => navigate('/login', { replace: true }) })
              }}
              className="flex w-full items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-bold text-destructive hover:bg-destructive/10 transition-colors cursor-pointer"
              role="menuitem"
            >
              <LogOut className="size-4 text-destructive" />
              <span>{logout.isPending ? 'جاري الخروج...' : 'تسجيل الخروج'}</span>
            </button>
          </div>
        </div>
      )}
    </div>
  )
}
