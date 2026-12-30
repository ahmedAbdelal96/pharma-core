import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { ArrowRight, BadgePercent, Check, Copy, KeyRound, Shield, ShieldCheck, UserCheck, UserX } from 'lucide-react'
import {
  Badge,
  BidiText,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  ConfirmDialog,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  ErrorState,
  PageHeader,
} from '@/common/components'
import { useResetPassword, useRoles, useUser } from '../hooks/use-identity'
import { identityApi } from '../services/identity.api'
import { PermissionStateEditor } from '../components/PermissionStateEditor'
import { DiscountLimitsForm, discountLimitsSummary, type DiscountLimits } from '../components/DiscountLimitsForm'

function statusLabel(status: string) {
  return status === 'Active' ? 'نشط' : status === 'Suspended' ? 'موقوف' : 'غير مفعل'
}

function confirmTitle(action?: 'reset' | 'disable' | 'reactivate') {
  return action === 'reset'
    ? 'إصدار كلمة مرور جديدة؟'
    : action === 'disable'
    ? 'إيقاف الحساب؟'
    : 'إعادة تفعيل الحساب؟'
}

function confirmMessage(action: 'reset' | 'disable' | 'reactivate' | undefined, displayName: string) {
  if (action === 'reset') {
    return `سيتم إنهاء كافة جلسات ${displayName} وإصدار كلمة مرور مؤقتة يجب تغييرها عند الدخول التالي.`
  }
  if (action === 'disable') {
    return `لن يتمكن ${displayName} من تسجيل الدخول للنظام، وسيتم إنهاء كافة جلساته الحالية فورًا.`
  }
  return `سيتم السماح لـ ${displayName} بتسجيل الدخول مرة أخرى باستخدام بياناته الحالية.`
}

export function UserDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  const [activeTab, setActiveTab] = useState<'roles' | 'permissions' | 'discount' | 'security'>('roles')
  const [discountMessage, setDiscountMessage] = useState('')
  const [confirmAction, setConfirmAction] = useState<'reset' | 'disable' | 'reactivate'>()
  const [temporaryPassword, setTemporaryPassword] = useState<string>()

  const userQuery = useUser(id)
  const rolesQuery = useRoles()

  const roleMutation = useMutation({
    mutationFn: ({ roleId, assign }: { roleId: string; assign: boolean }) =>
      assign
        ? identityApi.assignRole(id!, roleId)
        : identityApi.removeRole(id!, roleId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['identity'] }),
  })

  const discountMutation = useMutation({
    mutationFn: (limits: DiscountLimits) =>
      identityApi.updateUser(id!, {
        displayName: userQuery.data!.displayName,
        employeeId: userQuery.data!.employeeId,
        maxSalesDiscountPercent: limits.maxSalesDiscountPercent,
        maxSalesDiscountAmount: limits.maxSalesDiscountAmount,
      }),
    onSuccess: async () => {
      setDiscountMessage('اتحفظت حدود خصم البيع في ملف المستخدم.')
      await queryClient.invalidateQueries({ queryKey: ['identity'] })
    },
    onError: () => setDiscountMessage('تعذر حفظ حدود الخصم. راجع الأرقام والصلاحية وحاول تاني.'),
  })
  const resetMutation = useResetPassword()
  const stateMutation = useMutation({
    mutationFn: (action: 'disable' | 'reactivate') =>
      action === 'disable' ? identityApi.disableUser(id!) : identityApi.reactivateUser(id!),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['identity'] }),
  })

  if (userQuery.isLoading) {
    return (
      <div className="flex min-h-64 items-center justify-center">
        <div className="flex items-center gap-3 text-sm text-slate-500">
          <span className="size-4 animate-spin rounded-full border-2 border-emerald-600 border-t-transparent" />
          جاري تحميل بيانات المستخدم...
        </div>
      </div>
    )
  }

  if (userQuery.isError || !userQuery.data) {
    return <ErrorState onRetry={() => void userQuery.refetch()} />
  }

  const user = userQuery.data
  const assignedRoles = new Set(user.roles.map((r) => r.id))
  const actionPending = resetMutation.isPending || stateMutation.isPending

  const handleConfirm = () => {
    if (confirmAction === 'reset') {
      resetMutation.mutate(user.id, {
        onSuccess: (result) => {
          setTemporaryPassword(result.temporaryPassword)
          setConfirmAction(undefined)
        },
      })
    }
    if (confirmAction === 'disable' || confirmAction === 'reactivate') {
      stateMutation.mutate(confirmAction, {
        onSuccess: () => setConfirmAction(undefined),
      })
    }
  }

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      {/* Return to Users List */}
      <div>
        <Button
          variant="ghost"
          size="sm"
          className="gap-2 text-slate-600 hover:text-slate-900"
          onClick={() => navigate('/identity/users')}
        >
          <ArrowRight className="size-4" />
          العودة لقائمة المستخدمين
        </Button>
      </div>

      {/* Page Header */}
      <PageHeader
        title={user.displayName}
        subtitle={
          <span>
            اسم المستخدم:{' '}
            <span className="font-mono" dir="ltr">
              <BidiText>{user.username}</BidiText>
            </span>
            {' · حدود خصم البيع: '}
            {discountLimitsSummary(user)}
          </span>
        }
        primaryAction={{
          label: 'إصدار كلمة مرور مؤقتة',
          icon: <KeyRound className="size-4" />,
          onClick: () => setConfirmAction('reset'),
        }}
      />

      {/* KPI Cards */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {/* Status Card */}
        <Card className="border border-slate-200/80 bg-white p-4 shadow-xs">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-slate-50 text-slate-700">
              <UserCheck className="size-5" />
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-500">حالة الحساب</p>
              <div className="mt-0.5">
                <Badge variant={user.status === 'Active' ? 'success' : 'warning'}>
                  <span className="me-1.5 size-1.5 rounded-full bg-current" />
                  {statusLabel(user.status)}
                </Badge>
              </div>
            </div>
          </div>
        </Card>

        {/* Roles Count */}
        <Card className="border border-slate-200/80 bg-white p-4 shadow-xs">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-emerald-50 text-emerald-700">
              <Shield className="size-5" />
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-500">الأدوار الممنوحة</p>
              <p className="text-sm font-bold text-slate-900">
                {user.roles.length > 0 ? user.roles.map((r) => r.nameAr).join('، ') : 'بدون دور'}
              </p>
            </div>
          </div>
        </Card>

        {/* Direct Permissions */}
        <Card className="border border-slate-200/80 bg-white p-4 shadow-xs">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-teal-50 text-teal-700">
              <ShieldCheck className="size-5" />
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-500">صلاحيات مباشرة</p>
              <p className="text-sm font-bold text-slate-900 font-mono">
                {user.directPermissions.length} صلاحية
              </p>
            </div>
          </div>
        </Card>

        {/* Last Login */}
        <Card className="border border-slate-200/80 bg-white p-4 shadow-xs">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-amber-50 text-amber-700">
              <KeyRound className="size-5" />
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-500">آخر تسجيل دخول</p>
              <p className="text-xs font-bold text-slate-900 font-mono" dir="ltr">
                {user.lastAuthenticatedAtUtc
                  ? formatFullDateTime(user.lastAuthenticatedAtUtc)
                  : 'لم يسجل دخولًا بعد'}
              </p>
            </div>
          </div>
        </Card>
      </div>

      {/* Navigation Tabs */}
      <div className="flex border-b border-slate-200 gap-2">
        <button
          type="button"
          onClick={() => setActiveTab('roles')}
          className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors ${
            activeTab === 'roles'
              ? 'border-emerald-600 text-emerald-700'
              : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
          }`}
        >
          <Shield className="size-4" />
          إدارة الأدوار الوظيفية
        </button>
        <button
          type="button"
          onClick={() => setActiveTab('permissions')}
          className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors ${
            activeTab === 'permissions'
              ? 'border-emerald-600 text-emerald-700'
              : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
          }`}
        >
          <ShieldCheck className="size-4" />
          مصفوفة الصلاحيات المباشرة
        </button>
        <button
          type="button"
          onClick={() => setActiveTab('discount')}
          className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors ${
            activeTab === 'discount'
              ? 'border-emerald-600 text-emerald-700'
              : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
          }`}
        >
          <BadgePercent className="size-4" />
          حدود خصم البيع
        </button>
        <button
          type="button"
          onClick={() => setActiveTab('security')}
          className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors ${
            activeTab === 'security'
              ? 'border-emerald-600 text-emerald-700'
              : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
          }`}
        >
          <UserX className="size-4" />
          حالة الحساب والأمان
        </button>
      </div>

      {/* Tab 1: Roles */}
      {activeTab === 'roles' && (
        <Card className="border border-slate-200/80 bg-white shadow-xs">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
            <CardTitle className="text-base font-bold text-slate-900">
              الأدوار المعتمدة للمستخدم
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4 pt-5">
            <p className="text-xs text-slate-600 leading-relaxed">
              يرث المستخدم تلقائيًا كافة الصلاحيات المندرجة تحت أدواره المحددة. اضغط على الدور لتعيينه أو إزالته فورًا.
            </p>
            <div className="flex flex-wrap gap-2.5">
              {(rolesQuery.data ?? []).map((role) => {
                const isAssigned = assignedRoles.has(role.id)
                return (
                  <Button
                    key={role.id}
                    size="sm"
                    variant={isAssigned ? 'default' : 'outline'}
                    disabled={roleMutation.isPending}
                    onClick={() =>
                      roleMutation.mutate({ roleId: role.id, assign: !isAssigned })
                    }
                    className={
                      isAssigned
                        ? 'bg-emerald-600 hover:bg-emerald-700 text-white gap-1.5'
                        : 'border-slate-200 text-slate-700 hover:bg-slate-50 gap-1.5'
                    }
                  >
                    <Shield className="size-3.5" />
                    {isAssigned ? `إزالة ${role.nameAr}` : `تعيين ${role.nameAr}`}
                  </Button>
                )
              })}
            </div>
            {roleMutation.isError && (
              <p className="text-xs text-destructive">
                تعذر حفظ تغيير الدور. راجع الصلاحيات وحاول مرة أخرى.
              </p>
            )}
          </CardContent>
        </Card>
      )}

      {/* Tab 2: Direct Permissions */}
      {activeTab === 'permissions' && (
        <Card className="border border-slate-200/80 bg-white shadow-xs">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
            <CardTitle className="text-base font-bold text-slate-900">
              مصفوفة التفويض المباشر (تجاوز الأدوار)
            </CardTitle>
          </CardHeader>
          <CardContent className="pt-5">
            <PermissionStateEditor userId={user.id} />
          </CardContent>
        </Card>
      )}

      {activeTab === 'discount' && (
        <div className="space-y-3">
          {discountMessage && (
            <p role="status" className="rounded-lg border p-3 text-sm font-bold">{discountMessage}</p>
          )}
          <DiscountLimitsForm
            key={`${user.id}-${user.maxSalesDiscountPercent ?? ''}-${user.maxSalesDiscountAmount ?? ''}`}
            initial={{ maxSalesDiscountPercent: user.maxSalesDiscountPercent, maxSalesDiscountAmount: user.maxSalesDiscountAmount }}
            pending={discountMutation.isPending}
            onSave={(limits) => discountMutation.mutate(limits)}
          />
        </div>
      )}

      {/* Tab 3: Security & Lifecycle */}
      {activeTab === 'security' && (
        <Card className="border border-slate-200/80 bg-white shadow-xs">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
            <CardTitle className="text-base font-bold text-slate-900">
              إجراءات الأمان وحالة الحساب
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-6 pt-5 max-w-xl">
            <div className="space-y-2 rounded-xl border border-slate-200 bg-slate-50 p-4">
              <h4 className="text-sm font-bold text-slate-900">إعادة تعيين كلمة المرور</h4>
              <p className="text-xs text-slate-600 leading-relaxed">
                يؤدي إصدار كلمة مرور مؤقتة إلى إنهاء جميع جلسات المستخدم النشطة فورًا، وإلزامه بتغيير كلمة المرور عند أول دخول.
              </p>
              <Button
                variant="outline"
                size="sm"
                disabled={actionPending}
                onClick={() => setConfirmAction('reset')}
                className="gap-2 border-slate-200 mt-2"
              >
                <KeyRound className="size-4 text-amber-600" />
                إصدار كلمة مرور مؤقتة
              </Button>
            </div>

            <div className="space-y-2 rounded-xl border border-rose-100 bg-rose-50/30 p-4">
              <h4 className="text-sm font-bold text-slate-900">تغيير حالة التفعيل</h4>
              <p className="text-xs text-slate-600 leading-relaxed">
                {user.status === 'Active'
                  ? 'إيقاف الحساب يمنع المستخدم من الدخول للنظام فورًا مع الحفاظ على كافة سجلاته.'
                  : 'إعادة التفعيل تسمح للمستخدم بمعاودة الدخول للنظام.'}
              </p>
              {user.status === 'Active' ? (
                <Button
                  variant="destructive"
                  size="sm"
                  disabled={actionPending}
                  onClick={() => setConfirmAction('disable')}
                  className="gap-2 mt-2"
                >
                  <UserX className="size-4" />
                  إيقاف الحساب
                </Button>
              ) : (
                <Button
                  variant="outline"
                  size="sm"
                  disabled={actionPending}
                  onClick={() => setConfirmAction('reactivate')}
                  className="gap-2 mt-2 border-emerald-300 text-emerald-800 hover:bg-emerald-50"
                >
                  <UserCheck className="size-4" />
                  إعادة تفعيل الحساب
                </Button>
              )}
            </div>

            {resetMutation.isError && (
              <p className="text-xs text-destructive">
                تعذر إصدار كلمة المرور المؤقتة. قد تكون حالة الحساب تغيرت؛ حدّث البيانات وحاول مجددًا.
              </p>
            )}
            {stateMutation.isError && (
              <p className="text-xs text-destructive">
                تعذر تغيير حالة الحساب. حدّث البيانات وحاول مرة أخرى.
              </p>
            )}
          </CardContent>
        </Card>
      )}

      {/* Confirmation Dialog */}
      <ConfirmDialog
        open={Boolean(confirmAction)}
        onOpenChange={(open) => !open && setConfirmAction(undefined)}
        title={confirmTitle(confirmAction)}
        message={confirmMessage(confirmAction, user.displayName)}
        onConfirm={handleConfirm}
        confirmLabel={
          confirmAction === 'reset'
            ? 'إصدار كلمة المرور'
            : confirmAction === 'disable'
            ? 'إيقاف الحساب'
            : 'إعادة التفعيل'
        }
        variant={confirmAction === 'disable' ? 'danger' : 'primary'}
        isLoading={actionPending}
      />

      {/* Transient Temporary Password Dialog */}
      {temporaryPassword && (
        <TemporaryPasswordDialog
          password={temporaryPassword}
          onClose={() => setTemporaryPassword(undefined)}
        />
      )}
    </div>
  )
}

function TemporaryPasswordDialog({
  password,
  onClose,
}: {
  readonly password: string
  readonly onClose: () => void
}) {
  const [copied, setCopied] = useState(false)
  const [copyError, setCopyError] = useState(false)
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(password)
      setCopied(true)
      setCopyError(false)
    } catch {
      setCopyError(true)
    }
  }
  return (
    <Dialog open onOpenChange={onClose} size="md">
      <DialogHeader onClose={onClose}>
        <DialogTitle>كلمة المرور المؤقتة</DialogTitle>
        <DialogDescription>
          اعرضها للمستخدم عبر قناة آمنة. ستظهر الآن فقط ولن يتم حفظها في النظام أو المتصفح.
        </DialogDescription>
      </DialogHeader>
      <DialogContent>
        <div className="space-y-3">
          <p
            className="rounded-xl border border-slate-200 bg-slate-50 p-4 text-center font-mono text-lg font-bold text-slate-900 select-all"
            dir="ltr"
            aria-label="كلمة المرور المؤقتة"
          >
            {password}
          </p>
          <Button
            variant="outline"
            className="w-full gap-2 border-slate-200"
            onClick={() => void copy()}
          >
            <Copy className="size-4" />
            {copied ? (
              <>
                <Check className="size-4 text-emerald-600" />
                تم النسخ بنجاح
              </>
            ) : (
              'نسخ كلمة المرور'
            )}
          </Button>
          {copyError && (
            <p className="text-xs text-destructive" role="alert">
              تعذر النسخ تلقائيًا. انسخها يدويًا عبر قناة آمنة ثم أغلق النافذة.
            </p>
          )}
        </div>
      </DialogContent>
      <DialogFooter>
        <DialogCancelButton onClick={onClose}>
          إغلاق
        </DialogCancelButton>
        <Button onClick={onClose} className="bg-emerald-600 hover:bg-emerald-700">
          تم الحفظ بأمان
        </Button>
      </DialogFooter>
    </Dialog>
  )
}
