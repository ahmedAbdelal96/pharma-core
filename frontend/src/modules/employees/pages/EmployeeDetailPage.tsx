import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useEffect, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { ArrowRight, Briefcase, Calendar, History, KeyRound, Link2, Pencil, Phone, ShieldCheck, UserCheck, UserRoundX } from 'lucide-react'
import { Badge, BidiText, Button, Card, CardContent, CardHeader, CardTitle, Combobox, ErrorState, FormField, Input, PageHeader } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import {
  useChangeEmployeeStatus,
  useEmployee,
  useEmployeeAccounts,
  useEmployeeHistory,
  useEmployeeJobs,
  useLinkEmployeeAccount,
  useUnlinkEmployeeAccount,
  useUpdateEmployee,
  useSetMonthlySalary,
} from '../hooks/use-employees'
import type { EmployeeRequest, EmploymentStatus } from '../types/employees.types'
import { EmployeeFormDialog } from '../components/EmployeeFormDialog'

const statusLabels: Record<EmploymentStatus, string> = {
  Active: 'على رأس العمل',
  Suspended: 'موقوف مؤقتًا',
  Retired: 'منتهية خدمته',
  Deactivated: 'غير مفعل',
}

const statusVariants: Record<EmploymentStatus, 'success' | 'warning' | 'destructive' | 'secondary'> = {
  Active: 'success',
  Suspended: 'warning',
  Retired: 'destructive',
  Deactivated: 'secondary',
}

export function EmployeeDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const currentUser = useCurrentUser()

  const [activeTab, setActiveTab] = useState<'profile' | 'account' | 'status' | 'audit'>('profile')
  const [formOpen, setFormOpen] = useState(false)
  const [accountId, setAccountId] = useState<string | null>(null)
  const [linkReason, setLinkReason] = useState('')
  const [unlinkReason, setUnlinkReason] = useState('')
  const [statusReason, setStatusReason] = useState('')
  const [monthlySalaryText, setMonthlySalaryText] = useState('')
  const [salaryReason, setSalaryReason] = useState('')

  const canEdit = currentUser.data?.permissions.includes('employees.edit') ?? false
  const canRetire = currentUser.data?.permissions.includes('employees.retire') ?? false
  const canViewAudit = currentUser.data?.permissions.includes('identity.audit.view') ?? false

  const employeeQuery = useEmployee(id)
  const jobsQuery = useEmployeeJobs()
  const accountsQuery = useEmployeeAccounts(canEdit)
  const historyQuery = useEmployeeHistory(id, canViewAudit)

  const updateMutation = useUpdateEmployee()
  const changeStatusMutation = useChangeEmployeeStatus()
  const linkMutation = useLinkEmployeeAccount()
  const unlinkMutation = useUnlinkEmployeeAccount()
  const salaryMutation = useSetMonthlySalary()
  useEffect(() => setMonthlySalaryText(employeeQuery.data?.monthlySalaryText ?? ''), [employeeQuery.data?.id, employeeQuery.data?.monthlySalaryText])

  if (employeeQuery.isLoading) {
    return (
      <div className="flex min-h-64 items-center justify-center">
        <div className="flex items-center gap-3 text-sm text-slate-500">
          <span className="size-4 animate-spin rounded-full border-2 border-emerald-600 border-t-transparent" />
          جاري تحميل بيانات الموظف...
        </div>
      </div>
    )
  }

  if (employeeQuery.isError || !employeeQuery.data) {
    return <ErrorState onRetry={() => void employeeQuery.refetch()} />
  }

  const employee = employeeQuery.data

  const handleSave = (request: EmployeeRequest) => {
    updateMutation.mutate(
      { id: employee.id, request: { ...request, concurrencyToken: employee.concurrencyToken } },
      { onSuccess: () => setFormOpen(false) }
    )
  }

  const handleLink = () => {
    if (!accountId || !linkReason.trim()) return
    linkMutation.mutate(
      { id: employee.id, userAccountId: accountId, reason: linkReason.trim() },
      {
        onSuccess: () => {
          setAccountId(null)
          setLinkReason('')
        },
      }
    )
  }

  const handleUnlink = () => {
    if (!unlinkReason.trim()) return
    unlinkMutation.mutate(
      { id: employee.id, reason: unlinkReason.trim() },
      { onSuccess: () => setUnlinkReason('') }
    )
  }

  const handleStatusChange = (nextStatus: EmploymentStatus) => {
    if (!statusReason.trim()) return
    changeStatusMutation.mutate(
      {
        id: employee.id,
        request: {
          status: nextStatus,
          concurrencyToken: employee.concurrencyToken,
          reason: statusReason.trim(),
        },
      },
      { onSuccess: () => setStatusReason('') }
    )
  }

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      {/* Top Breadcrumb / Return */}
      <div className="flex items-center justify-between">
        <Button
          variant="ghost"
          size="sm"
          className="gap-2 text-slate-600 hover:text-slate-900"
          onClick={() => navigate('/employees')}
        >
          <ArrowRight className="size-4" />
          العودة لقائمة الموظفين
        </Button>
      </div>

      {/* Main Header */}
      <PageHeader
        title={employee.nameAr}
        subtitle={
          employee.employeeCode
            ? `كود الموظف: ${employee.employeeCode} | النظام المصدر: ${employee.statusSource}`
            : 'بدون كود مسجل'
        }
        primaryAction={
          canEdit
            ? {
                label: 'تعديل البيانات',
                icon: <Pencil className="size-4" />,
                onClick: () => setFormOpen(true),
              }
            : undefined
        }
      />

      {(currentUser.data?.permissions.includes('employees.salary.view') || currentUser.data?.permissions.includes('employees.salary.manage')) && (
        <Card className="border border-slate-200/80 bg-white shadow-xs">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3"><CardTitle className="text-base font-bold text-slate-900">الراتب الشهري</CardTitle></CardHeader>
          <CardContent className="flex flex-wrap items-end gap-3 pt-4">
            <div className="min-w-44 flex-1"><FormField label="المبلغ المتفق عليه"><Input value={monthlySalaryText} disabled={!currentUser.data?.permissions.includes('employees.salary.manage')} onChange={(event) => setMonthlySalaryText(event.target.value)} inputMode="decimal" dir="ltr" placeholder="غير محدد" /></FormField></div>
            {currentUser.data?.permissions.includes('employees.salary.manage') && <>
              <div className="min-w-56 flex-1"><FormField label="سبب التعديل" required><Input value={salaryReason} onChange={(event) => setSalaryReason(event.target.value)} placeholder="سبب واضح للتعديل" /></FormField></div>
              <Button disabled={salaryMutation.isPending || !salaryReason.trim()} onClick={() => salaryMutation.mutate({ id: employee.id, amountText: monthlySalaryText.trim() || null, concurrencyToken: employee.concurrencyToken, reason: salaryReason.trim() }, { onSuccess: () => setSalaryReason('') })}>{salaryMutation.isPending ? 'جاري الحفظ...' : 'حفظ الراتب'}</Button>
            </>}
            {salaryMutation.isError && <p role="alert" className="w-full text-sm text-destructive">تعذر حفظ الراتب. قد تكون البيانات تغيرت؛ حدّث الصفحة وحاول مرة أخرى.</p>}
          </CardContent>
        </Card>
      )}

      {/* Quick KPI Executive Cards */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {/* Job Card */}
        <Card className="border border-slate-200/80 bg-white p-4 shadow-xs">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-emerald-50 text-emerald-700">
              <Briefcase className="size-5" />
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-500">الوظيفة</p>
              <p className="truncate text-sm font-bold text-slate-900">
                {employee.job?.nameAr ?? employee.job?.code ?? 'غير محددة'}
              </p>
            </div>
          </div>
        </Card>

        {/* Status Card */}
        <Card className="border border-slate-200/80 bg-white p-4 shadow-xs">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-slate-50 text-slate-700">
              <UserCheck className="size-5" />
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-500">الحالة الوظيفية</p>
              <div className="mt-0.5">
                <Badge variant={statusVariants[employee.status]}>
                  {statusLabels[employee.status]}
                </Badge>
              </div>
            </div>
          </div>
        </Card>

        {/* Linked User Account */}
        <Card className="border border-slate-200/80 bg-white p-4 shadow-xs">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-teal-50 text-teal-700">
              <KeyRound className="size-5" />
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-500">حساب الدخول</p>
              <p className="truncate text-sm font-bold text-slate-900">
                {employee.account ? employee.account.displayName : 'بدون حساب'}
              </p>
            </div>
          </div>
        </Card>

        {/* Hired On Date */}
        <Card className="border border-slate-200/80 bg-white p-4 shadow-xs">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-amber-50 text-amber-700">
              <Calendar className="size-5" />
            </div>
            <div className="min-w-0 flex-1">
              <p className="text-xs font-semibold text-slate-500">تاريخ التعيين</p>
              <p className="text-sm font-bold text-slate-900" dir="ltr">
                <BidiText>{employee.hiredOn ?? 'غير مسجل'}</BidiText>
              </p>
            </div>
          </div>
        </Card>
      </div>

      {/* Navigation Tabs */}
      <div className="flex border-b border-slate-200 gap-2">
        <button
          type="button"
          onClick={() => setActiveTab('profile')}
          className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors ${
            activeTab === 'profile'
              ? 'border-emerald-600 text-emerald-700'
              : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
          }`}
        >
          <Briefcase className="size-4" />
          البيانات الأساسية والوظيفية
        </button>
        <button
          type="button"
          onClick={() => setActiveTab('account')}
          className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors ${
            activeTab === 'account'
              ? 'border-emerald-600 text-emerald-700'
              : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
          }`}
        >
          <Link2 className="size-4" />
          ربط حساب الدخول
        </button>
        <button
          type="button"
          onClick={() => setActiveTab('status')}
          className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors ${
            activeTab === 'status'
              ? 'border-emerald-600 text-emerald-700'
              : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
          }`}
        >
          <ShieldCheck className="size-4" />
          دورة الحالة الوظيفية
        </button>
        <button
          type="button"
          onClick={() => setActiveTab('audit')}
          className={`flex items-center gap-2 border-b-2 px-4 py-2.5 text-sm font-semibold transition-colors ${
            activeTab === 'audit'
              ? 'border-emerald-600 text-emerald-700'
              : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
          }`}
        >
          <History className="size-4" />
          سجل التدقيق والحركات
        </button>
      </div>

      {/* Tab 1: Profile & Job Details */}
      {activeTab === 'profile' && (
        <Card className="border border-slate-200/80 bg-white shadow-xs">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
            <CardTitle className="text-base font-bold text-slate-900">
              بطاقة الموظف الشاملة
            </CardTitle>
          </CardHeader>
          <CardContent className="pt-5">
            <div className="grid gap-6 sm:grid-cols-2 md:grid-cols-3">
              <InfoItem label="الاسم بالعربية" value={employee.nameAr} />
              <InfoItem label="الاسم بالإنجليزية" value={employee.nameEn ?? 'غير مسجل'} bidi />
              <InfoItem label="كود الموظف" value={employee.employeeCode ?? 'بدون كود'} bidi />
              <InfoItem
                label="الوظيفة المعتمدة"
                value={employee.job?.nameAr ?? employee.job?.code ?? 'غير محددة'}
              />
              <InfoItem
                label="رقم الهاتف"
                value={employee.phoneNumber ?? 'غير مسجل / غير متاح'}
                icon={<Phone className="size-3.5 text-slate-400" />}
                bidi
              />
              <InfoItem
                label="تاريخ التعيين"
                value={employee.hiredOn ?? 'غير مسجل'}
                icon={<Calendar className="size-3.5 text-slate-400" />}
                bidi
              />
              <InfoItem
                label="رقم الموظف في النظام القديم"
                value={employee.legacyEmployeeId ? String(employee.legacyEmployeeId) : 'غير مسجل'}
                bidi
              />
              <InfoItem
                label="تاريخ الإنشاء في النظام"
                value={formatFullDateTime(employee.createdAtUtc)}
                bidi
              />
              <InfoItem
                label="آخر تحديث"
                value={formatFullDateTime(employee.updatedAtUtc)}
                bidi
              />
            </div>
          </CardContent>
        </Card>
      )}

      {/* Tab 2: Account Linking */}
      {activeTab === 'account' && (
        <Card className="border border-slate-200/80 bg-white shadow-xs">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
            <CardTitle className="text-base font-bold text-slate-900">
              ربط الموظف بحساب دخول للنظام
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-6 pt-5">
            <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 text-xs leading-relaxed text-slate-600">
              مبدأ الفصل الأمني: حساب الدخول والصلاحيات يُدار في موديول الهوية بشكل مستقل. وظيفة
              الموظف لا تمنح صلاحيات النظام تلقائيًا، وإنما يُربط الموظف بحساب مستخدم مسجل عبر سبب
              موثق ومسجل في سجل التدقيق.
            </div>

            {employee.account ? (
              <div className="space-y-4">
                <div className="flex items-center justify-between rounded-xl border border-emerald-200 bg-emerald-50/40 p-4">
                  <div className="flex items-center gap-3">
                    <div className="flex size-10 items-center justify-center rounded-xl bg-emerald-600 text-white">
                      <UserCheck className="size-5" />
                    </div>
                    <div>
                      <p className="font-bold text-slate-900">{employee.account.displayName}</p>
                      <p className="font-mono text-xs text-slate-600" dir="ltr">
                        <BidiText>{employee.account.username}</BidiText>
                      </p>
                    </div>
                  </div>
                  <Badge variant="success">مرتبط حاليًا</Badge>
                </div>

                {canEdit && (
                  <div className="space-y-3 rounded-xl border border-rose-200 bg-rose-50/20 p-4">
                    <h4 className="text-sm font-bold text-rose-900">فك ربط الحساب</h4>
                    <p className="text-xs text-rose-700">
                      سيؤدي فك الربط إلى فصل الموظف عن حسابه المسجل مع الحفاظ على الحساب دون حذفه.
                    </p>
                    <div className="flex flex-col gap-3 sm:flex-row">
                      <Input
                        value={unlinkReason}
                        onChange={(e) => setUnlinkReason(e.target.value)}
                        placeholder="سبب فك الربط (مطلوب للتدقيق)"
                        className="flex-1 bg-white"
                      />
                      <Button
                        variant="destructive"
                        disabled={!unlinkReason.trim() || unlinkMutation.isPending}
                        onClick={handleUnlink}
                        className="gap-2"
                      >
                        <UserRoundX className="size-4" />
                        {unlinkMutation.isPending ? 'جاري الفك...' : 'تأكيد فك الربط'}
                      </Button>
                    </div>
                    {unlinkMutation.isError && (
                      <p className="text-xs text-destructive">
                        تعذر فك ربط الحساب. يرجى مراجعة الصلاحيات والمحاولة مجددًا.
                      </p>
                    )}
                  </div>
                )}
              </div>
            ) : (
              <div className="space-y-4">
                <p className="text-sm text-slate-600">
                  هذا الموظف غير مرتبط بأي حساب دخول حاليًا. يمكنك اختيار حساب مستخدم نشط لربطه.
                </p>

                {canEdit ? (
                  <div className="space-y-3 max-w-xl">
                    <Combobox
                      value={accountId}
                      onChange={setAccountId}
                      options={(accountsQuery.data?.items ?? [])
                        .filter((account) => account.status === 'Active')
                        .map((account) => ({
                          value: account.id,
                          label: account.displayName,
                          description: account.username,
                        }))}
                      placeholder="اختر حساب الدخول المطلوب ربطه"
                    />
                    <Input
                      value={linkReason}
                      onChange={(e) => setLinkReason(e.target.value)}
                      placeholder="سبب ربط الحساب (مطلوب للتدقيق)"
                    />
                    <Button
                      disabled={!accountId || !linkReason.trim() || linkMutation.isPending}
                      onClick={handleLink}
                      className="gap-2 bg-emerald-600 hover:bg-emerald-700"
                    >
                      <Link2 className="size-4" />
                      {linkMutation.isPending ? 'جاري الربط...' : 'ربط الحساب بالمكتب'}
                    </Button>
                    {linkMutation.isError && (
                      <p className="text-xs text-destructive">
                        تعذر ربط الحساب. تأكد من أن الحساب غير مرتبط بموظف آخر وحاول مجددًا.
                      </p>
                    )}
                  </div>
                ) : (
                  <p className="text-xs text-muted-foreground">
                    لا تملك صلاحية إدارة ربط حسابات الموظفين (`employees.edit`).
                  </p>
                )}
              </div>
            )}
          </CardContent>
        </Card>
      )}

      {/* Tab 3: Employment Status Lifecycle */}
      {activeTab === 'status' && (
        <Card className="border border-slate-200/80 bg-white shadow-xs">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
            <CardTitle className="text-base font-bold text-slate-900">
              إدارة الحالة الوظيفية للموظف
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-6 pt-5">
            <div className="flex items-center gap-3">
              <span className="text-sm font-semibold text-slate-600">الحالة الراهنة:</span>
              <Badge variant={statusVariants[employee.status]} className="text-sm">
                {statusLabels[employee.status]}
              </Badge>
            </div>

            {canRetire ? (
              <div className="space-y-4 max-w-2xl">
                <div className="space-y-1.5">
                  <label className="text-xs font-semibold text-slate-700">
                    سبب تغيير الحالة (إلزامي للرقابة والتدقيق) *
                  </label>
                  <Input
                    value={statusReason}
                    onChange={(e) => setStatusReason(e.target.value)}
                    placeholder="اكتب سبب تغيير الحالة الوظيفية بدقة..."
                  />
                </div>

                <div className="space-y-2">
                  <span className="text-xs font-semibold text-slate-500">اختر الحالة الجديدة:</span>
                  <div className="flex flex-wrap gap-2">
                    {(['Active', 'Suspended', 'Retired', 'Deactivated'] as EmploymentStatus[])
                      .filter((s) => s !== employee.status)
                      .map((statusOption) => (
                        <Button
                          key={statusOption}
                          variant={
                            statusOption === 'Retired' || statusOption === 'Deactivated'
                              ? 'destructive'
                              : 'outline'
                          }
                          disabled={!statusReason.trim() || changeStatusMutation.isPending}
                          onClick={() => handleStatusChange(statusOption)}
                        >
                          {statusOption === 'Active' && 'إعادة للعمل'}
                          {statusOption === 'Suspended' && 'إيقاف مؤقت'}
                          {statusOption === 'Retired' && 'إنهاء الخدمة'}
                          {statusOption === 'Deactivated' && 'تعطيل السجل'}
                        </Button>
                      ))}
                  </div>
                </div>

                {changeStatusMutation.isError && (
                  <p className="text-xs text-destructive">
                    تعذر تحديث حالة الموظف. قد تكون البيانات تغيرت من مستخدم آخر؛ أعد المحاولة.
                  </p>
                )}
              </div>
            ) : (
              <p className="text-xs text-muted-foreground">
                لا تملك صلاحية تغيير الحالة الوظيفية أو إنهاء الخدمة (`employees.retire`).
              </p>
            )}
          </CardContent>
        </Card>
      )}

      {/* Tab 4: Audit History */}
      {activeTab === 'audit' && (
        <Card className="border border-slate-200/80 bg-white shadow-xs">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
            <CardTitle className="text-base font-bold text-slate-900">
              سجل التدقيق والعمليات الخاصة بالموظف
            </CardTitle>
          </CardHeader>
          <CardContent className="pt-4">
            {historyQuery.isLoading ? (
              <div className="py-8 text-center text-sm text-slate-500">
                جاري تحميل سجل التدقيق...
              </div>
            ) : historyQuery.data?.items && historyQuery.data.items.length > 0 ? (
              <div className="divide-y divide-slate-100">
                {historyQuery.data.items.map((event) => (
                  <div key={event.id} className="py-3 flex items-start justify-between gap-4">
                    <div className="space-y-1">
                      <div className="flex items-center gap-2">
                        <span className="font-semibold text-sm text-slate-900">
                          {event.eventType}
                        </span>
                        <Badge variant="outline" className="text-[11px] font-mono">
                          {event.action}
                        </Badge>
                      </div>
                      <p className="text-xs text-slate-500">
                        {event.reason ?? 'بدون سبب مسجل'}
                      </p>
                    </div>
                    <div className="text-end">
                      <span className="font-mono text-xs text-slate-400" dir="ltr">
                        {formatFullDateTime(event.occurredAtUtc)}
                      </span>
                    </div>
                  </div>
                ))}
              </div>
            ) : (
              <div className="py-8 text-center text-sm text-slate-400">
                لا توجد أحداث تدقيق مسجلة لهذا الموظف حتى الآن.
              </div>
            )}
          </CardContent>
        </Card>
      )}

      {/* Edit Form Dialog */}
      <EmployeeFormDialog
        key={`edit-${formOpen}`}
        open={formOpen}
        employee={employee}
        jobs={jobsQuery.data ?? []}
        isPending={updateMutation.isPending}
        hasError={updateMutation.isError}
        onClose={() => setFormOpen(false)}
        onSave={handleSave}
      />
    </div>
  )
}

function InfoItem({
  label,
  value,
  bidi = false,
  icon,
}: {
  readonly label: string
  readonly value: string
  readonly bidi?: boolean
  readonly icon?: React.ReactNode
}) {
  return (
    <div className="space-y-1">
      <div className="flex items-center gap-1.5 text-xs font-semibold text-slate-500">
        {icon}
        {label}
      </div>
      <p className="font-medium text-sm text-slate-900">
        {bidi ? <BidiText>{value}</BidiText> : value}
      </p>
    </div>
  )
}
