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
          'flex items-center gap-2.5 rounded-full p-1 pe-3 transition-all cursor-pointer border select-none',
          isOpen
            ? 'border-primary bg-primary-muted/60 ring-2 ring-primary/20 shadow-xs'
            : 'border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-800 hover:bg-slate-50 dark:hover:bg-slate-700/60 hover:border-slate-300 shadow-2xs'
        )}
        aria-expanded={isOpen}
        aria-haspopup="true"
        aria-label="قائمة المستخدم والنظام"
      >
        {/* Avatar circle with online status dot */}
        <div className="relative flex size-8.5 shrink-0 items-center justify-center rounded-full bg-gradient-to-tr from-primary to-teal-600 text-white font-black text-xs shadow-xs ring-1 ring-white/50">
          {initials && initials !== 'U' ? (
            <span aria-hidden="true">{initials}</span>
          ) : (
            <User className="size-4.5 text-white" aria-hidden="true" />
          )}
          {/* Status Indicator Dot on Avatar */}
          <span
            className={cn(
              'absolute bottom-0 end-0 size-2.5 rounded-full ring-2 ring-white dark:ring-slate-900',
              isSuccess && 'bg-emerald-500',
              isLoading && 'bg-amber-400 animate-pulse',
              (isDbUnavailable || isError) && 'bg-rose-500'
            )}
            title={statusLabel}
          />
        </div>

        {/* User name snippet for desktop */}
        <div className="hidden sm:flex flex-col text-start leading-tight">
          <span className="text-xs font-black text-slate-900 dark:text-slate-100 max-w-[130px] truncate">
            {displayName}
          </span>
          <span className="text-[10px] text-slate-500 dark:text-slate-400 font-semibold truncate max-w-[130px]">
            {roleName}
          </span>
        </div>

        <ChevronDown
          className={cn(
            'size-3.5 text-slate-500 transition-transform duration-200',
            isOpen && 'rotate-180 text-primary'
          )}
        />
      </button>

      {/* Dropdown Menu */}
      {isOpen && (
        <div
          className="absolute top-[calc(100%+8px)] end-0 z-50 w-76 rounded-2xl border-2 border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-900 p-2.5 shadow-2xl animate-in fade-in slide-in-from-top-2 duration-150 ring-1 ring-black/5"
          role="menu"
        >
          {/* User Info Header */}
          <div className="flex items-center gap-3 border-b border-slate-100 dark:border-slate-800 p-3 mb-1.5">
            <div className="flex size-11 shrink-0 items-center justify-center rounded-full bg-gradient-to-tr from-primary to-teal-600 text-white font-black text-sm shadow-xs ring-2 ring-primary/20">
              {initials && initials !== 'U' ? initials : <User className="size-5.5 text-white" />}
            </div>
            <div className="min-w-0 flex-1">
              <h4 className="text-sm font-black text-slate-900 dark:text-white truncate">{displayName}</h4>
              <p className="text-xs text-slate-500 dark:text-slate-400 font-medium truncate">
                {username ? `@${username}` : roleName}
              </p>
            </div>
          </div>

          {/* System & Context Status Info */}
          <div className="p-2 space-y-1.5 border-b border-slate-100 dark:border-slate-800 mb-1 text-xs">
            {/* Pharmacy & Branch */}
            <div className="flex items-center justify-between text-slate-600 dark:text-slate-300 py-1.5 px-2 rounded-lg bg-slate-50 dark:bg-slate-800/60 border border-slate-150 dark:border-slate-700/60">
              <span className="flex items-center gap-1.5 font-medium">
                <Store className="size-3.5 text-primary" />
                <span>الفرع:</span>
              </span>
              <span className="font-bold text-slate-900 dark:text-white truncate max-w-[140px]">
                {pharmacyName ? `${pharmacyName}${branchName ? ` · ${branchName}` : ''}` : 'الفرع الرئيسي'}
              </span>
            </div>

            {/* Platform / Database Status */}
            <Link
              to="/platform"
              onClick={() => setIsOpen(false)}
              className="flex items-center justify-between py-1.5 px-2 rounded-lg text-slate-600 dark:text-slate-300 hover:bg-slate-100 dark:hover:bg-slate-800 transition-colors group"
            >
              <span className="flex items-center gap-1.5 font-medium">
                <Server className="size-3.5 text-primary group-hover:text-primary-hover" />
                <span>حالة الخادم:</span>
              </span>
              <span className="flex items-center gap-1.5 font-bold text-slate-900 dark:text-white">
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
            <div className="flex items-center justify-between py-1.5 px-2 text-slate-600 dark:text-slate-400">
              <span className="flex items-center gap-1.5 font-medium">
                <ShieldCheck className="size-3.5 text-primary" />
                <span>الإصدار:</span>
              </span>
              <span className="font-mono text-[11px] font-bold text-slate-700 dark:text-slate-300 bg-slate-100 dark:bg-slate-800 px-2 py-0.5 rounded-md border border-slate-200 dark:border-slate-700">
                PharmaCore 2.0
              </span>
            </div>
          </div>

          {/* Action Links */}
          <div className="space-y-0.5">
            <Link
              to="/identity/me"
              onClick={() => setIsOpen(false)}
              className="flex items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-bold text-slate-800 dark:text-slate-200 hover:bg-slate-100 dark:hover:bg-slate-800 hover:text-primary transition-colors"
              role="menuitem"
            >
              <User className="size-4 text-slate-500" />
              <span>الملف الشخصي وحسابي</span>
            </Link>

            <Link
              to="/identity/me"
              onClick={() => setIsOpen(false)}
              className="flex items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-bold text-slate-800 dark:text-slate-200 hover:bg-slate-100 dark:hover:bg-slate-800 hover:text-primary transition-colors"
              role="menuitem"
            >
              <KeyRound className="size-4 text-slate-500" />
              <span>تغيير كلمة المرور</span>
            </Link>
          </div>

          {/* Logout Action */}
          <div className="border-t border-slate-100 dark:border-slate-800 mt-1.5 pt-1.5">
            <button
              type="button"
              disabled={logout.isPending}
              onClick={() => {
                setIsOpen(false)
                logout.mutate(undefined, { onSuccess: () => navigate('/login', { replace: true }) })
              }}
              className="flex w-full items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-black text-rose-600 hover:bg-rose-50 dark:hover:bg-rose-950/40 transition-colors cursor-pointer"
              role="menuitem"
            >
              <LogOut className="size-4 text-rose-600" />
              <span>{logout.isPending ? 'جاري الخروج...' : 'تسجيل الخروج'}</span>
            </button>
          </div>
        </div>
      )}
    </div>
  )
}
