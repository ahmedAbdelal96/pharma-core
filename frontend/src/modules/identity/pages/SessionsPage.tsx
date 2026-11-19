import { useState, useMemo } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import {
  Button,
  ConfirmDialog,
  DataTable,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  ErrorState,
  PageHeader,
  SearchField,
  BidiText,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '../hooks/use-auth'
import { useSessions } from '../hooks/use-identity'
import { identityApi } from '../services/identity.api'
import type { SessionResponse } from '../types/identity.types'
import {
  Clock,
  Globe,
  Info,
  Laptop,
  LogOut,
  Monitor,
  Radio,
  Shield,
  ShieldAlert,
  Smartphone,
} from 'lucide-react'

export function SessionsPage() {
  const user = useCurrentUser()
  const sessions = useSessions(user.data?.userId)
  const [selectedSessionToRevoke, setSelectedSessionToRevoke] = useState<SessionResponse>()
  const [selectedSessionDetails, setSelectedSessionDetails] = useState<SessionResponse>()
  const [searchQuery, setSearchQuery] = useState('')

  const queryClient = useQueryClient()
  const revoke = useMutation({
    mutationFn: (sessionId: string) => identityApi.revokeSession(sessionId),
    onSuccess: () => {
      setSelectedSessionToRevoke(undefined)
      setSelectedSessionDetails(undefined)
      queryClient.invalidateQueries({ queryKey: ['identity', 'sessions'] })
    },
  })

  // Filter sessions by search query
  const filteredSessions = useMemo(() => {
    return (sessions.data ?? []).filter((s) => {
      if (!searchQuery) return true
      const q = searchQuery.toLowerCase()
      return (
        (s.workstationName ?? '').toLowerCase().includes(q) ||
        (s.ipAddress ?? '').toLowerCase().includes(q)
      )
    })
  }, [sessions.data, searchQuery])

  // Count active vs current sessions
  const activeCount = useMemo(() => {
    return (sessions.data ?? []).filter((s) => !s.isRevoked).length
  }, [sessions.data])

  const columns: ColumnDef<SessionResponse>[] = [
    {
      id: 'workstation',
      header: 'جهاز العمل / نقطة البيع',
      cell: ({ row }) => (
        <div className="flex items-center gap-2.5">
          <div
            className={`flex size-7 items-center justify-center rounded-lg border ${
              row.isCurrent
                ? 'bg-emerald-50 text-emerald-700 border-emerald-200'
                : 'bg-slate-50 text-slate-600 border-slate-200'
            }`}
          >
            {row.workstationName?.toLowerCase().includes('mobile') ? (
              <Smartphone className="size-3.5" />
            ) : row.workstationName?.toLowerCase().includes('pos') ? (
              <Monitor className="size-3.5" />
            ) : (
              <Laptop className="size-3.5" />
            )}
          </div>
          <div>
            <div className="flex items-center gap-2">
              <span className="font-bold text-slate-900 text-xs sm:text-sm">
                {row.workstationName || 'جهاز غير مسمى'}
              </span>
              {row.isCurrent && (
                <span className="inline-flex items-center gap-1 rounded-full bg-emerald-100 px-2 py-0.2 text-[10px] font-bold text-emerald-800">
                  <span className="size-1.5 rounded-full bg-emerald-600 animate-pulse" />
                  الجلسة الحالية
                </span>
              )}
            </div>
          </div>
        </div>
      ),
    },
    {
      id: 'ipAddress',
      header: 'عنوان الشبكة (IP)',
      cell: ({ row }) => (
        <div className="flex items-center gap-1 text-xs font-mono text-slate-600" dir="ltr">
          <Globe className="size-3 text-slate-400" />
          <BidiText>{row.ipAddress || '127.0.0.1'}</BidiText>
        </div>
      ),
    },
    {
      id: 'lastSeen',
      header: 'آخر نشاط',
      cell: ({ row }) => {
        const date = new Date(row.lastSeenAtUtc)
        return (
          <div className="flex items-center gap-1.5 text-xs text-slate-700 whitespace-nowrap">
            <Clock className="size-3 text-slate-400 shrink-0" />
            <span className="font-semibold">
              {date.toLocaleTimeString('ar-EG', { hour: '2-digit', minute: '2-digit' })}
            </span>
            <span className="text-[11px] text-slate-400 font-mono ms-1">
              {date.toLocaleDateString('ar-EG')}
            </span>
          </div>
        )
      },
    },
    {
      id: 'status',
      header: 'حالة الجلسة',
      cell: ({ row }) => {
        if (row.isRevoked) {
          return (
            <span className="inline-flex items-center gap-1.5 rounded-full border border-slate-200 bg-slate-100 px-2.5 py-0.5 text-[11px] font-semibold text-slate-600">
              <span className="size-1.5 rounded-full bg-slate-400" />
              منتهية / ملغاة
            </span>
          )
        }
        if (row.isCurrent) {
          return (
            <span className="inline-flex items-center gap-1.5 rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700">
              <span className="size-1.5 rounded-full bg-emerald-500" />
              نشطة (هذا الجهاز)
            </span>
          )
        }
        return (
          <span className="inline-flex items-center gap-1.5 rounded-full border border-blue-200 bg-blue-50 px-2.5 py-0.5 text-[11px] font-semibold text-blue-700">
            <span className="size-1.5 rounded-full bg-blue-500" />
            نشطة (عن بُعد)
          </span>
        )
      },
    },
    {
      id: 'actions',
      header: 'الإجراءات',
      align: 'end',
      cell: ({ row }) => (
        <div className="flex items-center justify-end gap-1.5">
          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={() => setSelectedSessionDetails(row)}
            className="h-7 text-xs text-slate-600 hover:text-slate-900"
            title="عرض تفاصيل الجلسة"
          >
            <Info className="size-3.5" />
            <span className="hidden sm:inline">تفاصيل</span>
          </Button>

          {!row.isCurrent && !row.isRevoked && (
            <Button
              type="button"
              variant="destructive"
              size="sm"
              onClick={() => setSelectedSessionToRevoke(row)}
              className="h-7 text-xs gap-1"
              title="إنهاء الجلسة فوراً"
            >
              <LogOut className="size-3" />
              <span>إلغاء</span>
            </Button>
          )}
        </div>
      ),
    },
  ]

  if (user.isError || !user.data) {
    return <ErrorState onRetry={() => void user.refetch()} />
  }

  return (
    <div className="space-y-6">
      {/* 1. Header */}
      <PageHeader
        title="جلسات الدخول والأجهزة"
        subtitle="متابعة الأجهزة ونقاط البيع المتصلة بحسابك، والتحكم الفوري في إنهاء أي جلسة غير معروفة."
      />

      {/* 2. Top Metric Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
        <div className="rounded-xl border border-emerald-200 bg-white p-4 shadow-xs">
          <div className="flex items-center justify-between">
            <span className="text-xs font-bold text-slate-500">الجلسات النشطة الآن</span>
            <div className="flex size-8 items-center justify-center rounded-lg bg-emerald-50 text-emerald-700">
              <Radio className="size-4 animate-pulse" />
            </div>
          </div>
          <p className="mt-2 text-2xl font-black text-slate-900">{activeCount}</p>
          <p className="mt-0.5 text-xs text-slate-400">تشمل نقاط البيع والأجهزة المتصلة</p>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-xs">
          <div className="flex items-center justify-between">
            <span className="text-xs font-bold text-slate-500">إجمالي الجلسات المسجلة</span>
            <div className="flex size-8 items-center justify-center rounded-lg bg-slate-100 text-slate-700">
              <Monitor className="size-4" />
            </div>
          </div>
          <p className="mt-2 text-2xl font-black text-slate-900">
            {sessions.data?.length ?? 0}
          </p>
          <p className="mt-0.5 text-xs text-slate-400">سجل الاتصال بالمنظومة</p>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-xs">
          <div className="flex items-center justify-between">
            <span className="text-xs font-bold text-slate-500">أمان الحساب الحالي</span>
            <div className="flex size-8 items-center justify-center rounded-lg bg-blue-50 text-blue-700">
              <Shield className="size-4" />
            </div>
          </div>
          <p className="mt-2 text-sm font-bold text-slate-900">مشفر ومحمي بـ Cookies</p>
          <p className="mt-0.5 text-xs text-slate-400">انتهاء الجلسة التلقائي مفعل</p>
        </div>
      </div>

      {/* 3. Filter Bar & Search */}
      <div className="flex items-center justify-between gap-3">
        <div className="w-full sm:max-w-sm">
          <SearchField
            value={searchQuery}
            onChange={setSearchQuery}
            placeholder="ابحث باسم الجهاز أو عنوان الـ IP..."
          />
        </div>
        <span className="text-xs text-slate-500 hidden sm:inline">
          عرض {filteredSessions.length} من أصل {sessions.data?.length ?? 0} جلسة
        </span>
      </div>

      {/* 4. High-Density DataTable */}
      <DataTable
        columns={columns}
        data={filteredSessions}
        isLoading={sessions.isLoading}
        error={sessions.isError ? sessions.error : null}
        onRetry={() => void sessions.refetch()}
        emptyTitle="لا توجد جلسات مسجلة"
        emptyDescription="لم يتم العثور على أي جلسات دخول نشطة لحسابك."
      />

      {/* 5. Error banner if revoke failed */}
      {revoke.isError && (
        <div className="rounded-lg border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800 flex items-center gap-2">
          <ShieldAlert className="size-4 text-rose-600 shrink-0" />
          <span>تعذر إلغاء الجلسة المحددة. حدّث القائمة وحاول مرة أخرى.</span>
        </div>
      )}

      {/* 6. Confirm Dialog for Revocation */}
      <ConfirmDialog
        open={Boolean(selectedSessionToRevoke)}
        onOpenChange={(open) => !open && setSelectedSessionToRevoke(undefined)}
        title="إنهاء جلسة الدخول عن بُعد؟"
        message={`هل أنت متأكد من رغبتك في إنهاء جلسة الجهاز "${
          selectedSessionToRevoke?.workstationName || 'جهاز غير مسمى'
        }"؟ سيتم تسجيل خروج ذلك الجهاز فوراً ولن يتمكن من الوصول للمنظومة.`}
        confirmLabel="إنهاء الجلسة فوراً"
        cancelLabel="إلغاء"
        variant="danger"
        onConfirm={() => selectedSessionToRevoke && revoke.mutate(selectedSessionToRevoke.id)}
        isLoading={revoke.isPending}
      />

      {/* 7. Modal Dialog for Simple Session Details */}
      {selectedSessionDetails && (
        <Dialog
          open
          onOpenChange={(open) => !open && setSelectedSessionDetails(undefined)}
        >
          <DialogHeader onClose={() => setSelectedSessionDetails(undefined)}>
            <div className="flex items-center gap-2">
              <Laptop className="size-5 text-emerald-600" />
              <DialogTitle>تفاصيل جلسة الاتصال</DialogTitle>
            </div>
            <DialogDescription>
              معرف الجلسة والبيانات التقنية لمحطة العمل المتصلة
            </DialogDescription>
          </DialogHeader>

          <DialogContent>
            <div className="space-y-3 text-xs">
              <div className="grid grid-cols-2 gap-3 rounded-xl border border-slate-200 bg-slate-50/50 p-3.5">
                <div>
                  <span className="text-slate-400 block text-[11px]">اسم جهاز العمل</span>
                  <span className="font-bold text-slate-900 mt-0.5 block">
                    {selectedSessionDetails.workstationName || 'جهاز غير مسمى'}
                  </span>
                </div>
                <div>
                  <span className="text-slate-400 block text-[11px]">عنوان IP</span>
                  <span className="font-mono text-[11px] text-slate-900 mt-0.5 block" dir="ltr">
                    <BidiText>{selectedSessionDetails.ipAddress || '127.0.0.1'}</BidiText>
                  </span>
                </div>
                <div>
                  <span className="text-slate-400 block text-[11px]">تاريخ تسجيل الدخول</span>
                  <span className="text-slate-700 mt-0.5 block">
                    {new Date(selectedSessionDetails.createdAtUtc).toLocaleString('ar-EG')}
                  </span>
                </div>
                <div>
                  <span className="text-slate-400 block text-[11px]">آخر نشاط مسجل</span>
                  <span className="text-slate-700 mt-0.5 block">
                    {new Date(selectedSessionDetails.lastSeenAtUtc).toLocaleString('ar-EG')}
                  </span>
                </div>
                <div>
                  <span className="text-slate-400 block text-[11px]">انتهاء الصلاحية المتوقع</span>
                  <span className="text-slate-700 mt-0.5 block">
                    {new Date(selectedSessionDetails.expiresAtUtc).toLocaleString('ar-EG')}
                  </span>
                </div>
                <div>
                  <span className="text-slate-400 block text-[11px]">نوع الجلسة</span>
                  <span className="font-semibold text-emerald-700 mt-0.5 block">
                    {selectedSessionDetails.isCurrent
                      ? 'الجلسة الحالية (هذا الجهاز)'
                      : selectedSessionDetails.isRevoked
                      ? 'ملغاة'
                      : 'نشطة عن بُعد'}
                  </span>
                </div>
              </div>

              <div>
                <span className="text-slate-400 block text-[11px]">معرف الجلسة (Session ID)</span>
                <span className="font-mono text-[11px] text-slate-500 mt-0.5 block" dir="ltr">
                  <BidiText>{selectedSessionDetails.id}</BidiText>
                </span>
              </div>
            </div>
          </DialogContent>

          <DialogFooter>
            <Button
              type="button"
              variant="secondary"
              onClick={() => setSelectedSessionDetails(undefined)}
            >
              إغلاق
            </Button>
          </DialogFooter>
        </Dialog>
      )}
    </div>
  )
}
