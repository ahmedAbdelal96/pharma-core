import { useEffect, useState } from 'react'
import { Eye, Link2, Pencil, Plus, UserRoundX } from 'lucide-react'
import { Badge, BidiText, Button, Card, CardContent, Combobox, DataTable, DetailDrawer, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FilterBar, FormField, Input, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useChangeEmployeeStatus, useCreateEmployee, useEmployee, useEmployeeAccounts, useEmployeeHistory, useEmployeeJobs, useEmployees, useLinkEmployeeAccount, useUnlinkEmployeeAccount, useUpdateEmployee } from '../hooks/use-employees'
import type { EmploymentStatus, EmployeeListResponse, EmployeeRequest, EmployeeResponse, JobResponse } from '../types/employees.types'

const statusLabels: Record<EmploymentStatus, string> = { Active: 'على رأس العمل', Suspended: 'موقوف مؤقتًا', Retired: 'منتهية خدمته', Deactivated: 'غير مفعل' }
const statusVariants: Record<EmploymentStatus, 'success' | 'warning' | 'destructive' | 'secondary'> = { Active: 'success', Suspended: 'warning', Retired: 'destructive', Deactivated: 'secondary' }

export function EmployeesPage() {
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState<EmploymentStatus | null>(null)
  const [jobId, setJobId] = useState<string | null>(null)
  const [page, setPage] = useState(1)
  const [selectedId, setSelectedId] = useState<string>()
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<EmployeeResponse>()
  const currentUser = useCurrentUser()
  const [userInitiatedQuery, setUserInitiatedQuery] = useState(false)
  const query = useEmployees({ page, pageSize: 25, search, status: status ?? undefined, jobId: jobId ?? undefined }, userInitiatedQuery ? 'user' : 'background')
  useEffect(() => { if (userInitiatedQuery && query.isFetched) setUserInitiatedQuery(false) }, [query.isFetched, userInitiatedQuery])
  const jobs = useEmployeeJobs()
  const create = useCreateEmployee()
  const update = useUpdateEmployee()

  const reset = () => { setUserInitiatedQuery(true); setSearch(''); setStatus(null); setJobId(null); setPage(1) }
  const openCreate = () => { setEditing(undefined); setFormOpen(true) }
  const save = (request: EmployeeRequest) => {
    if (editing) update.mutate({ id: editing.id, request: { ...request, concurrencyToken: editing.concurrencyToken } }, { onSuccess: () => setFormOpen(false) })
    else create.mutate(request, { onSuccess: () => setFormOpen(false) })
  }
  const columns: ColumnDef<EmployeeListResponse>[] = [
    { id: 'employee', header: 'الموظف', cell: ({ row }) => <div><p className="font-semibold">{row.nameAr}</p><p className="text-xs text-muted-foreground" dir="ltr"><BidiText>{row.employeeCode ?? 'بدون كود'}</BidiText></p></div>, sortable: true },
    { id: 'job', header: 'الوظيفة', cell: ({ row }) => row.job?.nameAr ?? row.job?.code ?? 'غير محددة' },
    { id: 'status', header: 'الحالة', cell: ({ row }) => <Badge variant={statusVariants[row.status]}>{statusLabels[row.status]}</Badge> },
    { id: 'account', header: 'الحساب', cell: ({ row }) => row.account ? <span className="text-sm">{row.account.displayName}</span> : <span className="text-muted-foreground">بدون حساب</span> },
    { id: 'actions', header: 'إجراءات', align: 'end', cell: ({ row }) => <Button size="sm" variant="outline" onClick={(event) => { event.stopPropagation(); setSelectedId(row.id) }}><Eye className="size-4" />عرض</Button> },
  ]
  return <div className="space-y-5">
    <PageHeader title="الموظفون" subtitle="بيانات الموظفين وحالتهم الوظيفية وربطهم بحسابات الدخول، مع الحفاظ على مرجع بيانات النظام القديم." primaryAction={currentUser.data?.permissions.includes('employees.create') ? { label: 'إضافة موظف', icon: <Plus className="size-4" />, onClick: openCreate } : undefined} />
    <FilterBar searchInput={<SearchField value={search} onChange={(value) => { setUserInitiatedQuery(true); setSearch(value); setPage(1) }} placeholder="ابحث باسم الموظف أو الكود أو الرقم القديم" />} activeFilterCount={(search ? 1 : 0) + (status ? 1 : 0) + (jobId ? 1 : 0)} onResetFilters={reset}>
      <Combobox className="max-w-52" value={status} onChange={(value) => { setUserInitiatedQuery(true); setStatus(value as EmploymentStatus | null); setPage(1) }} options={Object.entries(statusLabels).map(([value, label]) => ({ value, label }))} placeholder="كل الحالات" searchPlaceholder="ابحث في الحالات" />
      <Combobox className="max-w-64" value={jobId} onChange={(value) => { setUserInitiatedQuery(true); setJobId(value); setPage(1) }} options={(jobs.data ?? []).map((job) => ({ value: job.id, label: job.nameAr ?? job.code, description: job.nameAr ? job.code : undefined }))} placeholder="كل الوظائف" searchPlaceholder="ابحث في الوظائف" />
    </FilterBar>
    <DataTable columns={columns} data={query.data?.items ?? []} isLoading={query.isLoading} error={query.isError ? query.error : null} onRetry={() => void query.refetch()} isFiltered={Boolean(search || status || jobId)} onResetFilters={reset} emptyTitle="لا يوجد موظفون" emptyDescription="أضف الموظف الأول أو راجع بيانات الاستيراد المرحلي." onRowClick={(row) => setSelectedId(row.id)} />
    <Pagination pageIndex={page - 1} pageSize={25} totalCount={query.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} />
    {selectedId && <EmployeeDetails employeeId={selectedId} onClose={() => setSelectedId(undefined)} onEdit={(employee) => { setEditing(employee); setFormOpen(true); setSelectedId(undefined) }} />}
    <EmployeeFormDialog key={`${editing?.id ?? 'new'}-${formOpen}`} open={formOpen} employee={editing} jobs={jobs.data ?? []} isPending={create.isPending || update.isPending} hasError={create.isError || update.isError} onClose={() => setFormOpen(false)} onSave={save} />
  </div>
}

function EmployeeDetails({ employeeId, onClose, onEdit }: { readonly employeeId: string; readonly onClose: () => void; readonly onEdit: (employee: EmployeeResponse) => void }) {
  const employee = useEmployee(employeeId)
  const currentUser = useCurrentUser()
  const history = useEmployeeHistory(employeeId, currentUser.data?.permissions.includes('identity.audit.view') ?? false)
  const changeStatus = useChangeEmployeeStatus()
  const link = useLinkEmployeeAccount()
  const unlink = useUnlinkEmployeeAccount()
  const canEdit = currentUser.data?.permissions.includes('employees.edit') ?? false
  const accounts = useEmployeeAccounts(canEdit)
  const [accountId, setAccountId] = useState<string | null>(null)
  const [reason, setReason] = useState('')
  if (employee.isLoading || !employee.data) return <DetailDrawer open onOpenChange={(open) => !open && onClose()} title="بيانات الموظف"><p className="text-sm text-muted-foreground">جاري تحميل بيانات الموظف...</p></DetailDrawer>
  const item = employee.data
  const submitStatus = (next: EmploymentStatus) => changeStatus.mutate({ id: item.id, request: { status: next, concurrencyToken: item.concurrencyToken, reason: reason.trim() || 'تحديث حالة الموظف من شاشة الموظفين' } })
  return <DetailDrawer open onOpenChange={(open) => !open && onClose()} title={item.nameAr} subtitle={item.employeeCode ? `كود الموظف: ${item.employeeCode}` : 'بدون كود موظف'} status={<Badge variant={statusVariants[item.status]}>{statusLabels[item.status]}</Badge>} actions={canEdit ? <Button variant="outline" onClick={() => onEdit(item)}><Pencil className="size-4" />تعديل البيانات</Button> : undefined}>
    <div className="space-y-4">
      <Card><CardContent className="grid gap-3 text-sm sm:grid-cols-2"><Info label="الاسم بالإنجليزية" value={item.nameEn ?? 'غير مسجل'} /><Info label="تاريخ التعيين" value={item.hiredOn ?? 'غير مسجل'} bidi /><Info label="الوظيفة" value={item.job?.nameAr ?? item.job?.code ?? 'غير محددة'} /><Info label="رقم الموظف القديم" value={item.legacyEmployeeId?.toString() ?? 'غير مسجل'} bidi /><Info label="رقم الهاتف" value={item.phoneNumber ?? 'غير متاح بهذه الصلاحية'} bidi /><Info label="حالة الحساب" value={item.account ? `${item.account.displayName} (${item.account.status})` : 'بدون حساب دخول'} /></CardContent></Card>
      {currentUser.data?.permissions.includes('employees.edit') && <section className="space-y-2"><h3 className="font-semibold">ربط حساب دخول</h3>{accounts.isError ? <p className="text-sm text-muted-foreground">لا تملك صلاحية إدارة ربط الحسابات.</p> : <><div className="flex gap-2"><Combobox value={accountId} onChange={setAccountId} options={(accounts.data?.items ?? []).filter((account) => account.id === item.account?.id || account.status === 'Active').map((account) => ({ value: account.id, label: account.displayName, description: account.username }))} placeholder={item.account ? item.account.displayName : 'اختر حسابًا'} /><Button disabled={!accountId || !reason.trim() || link.isPending} onClick={() => accountId && reason.trim() && link.mutate({ id: item.id, userAccountId: accountId, reason: reason.trim() })}><Link2 className="size-4" />ربط</Button></div>{item.account && <Button variant="outline" disabled={!reason.trim() || unlink.isPending} onClick={() => reason.trim() && unlink.mutate({ id: item.id, reason: reason.trim() })}><UserRoundX className="size-4" />فك ربط الحساب</Button>}</>}</section>}
      {currentUser.data?.permissions.includes('employees.retire') && <section className="space-y-2"><h3 className="font-semibold">تغيير الحالة</h3><Input value={reason} onChange={(event) => setReason(event.target.value)} placeholder="سبب التغيير (مطلوب)" required /><div className="flex flex-wrap gap-2">{(['Active', 'Suspended', 'Retired', 'Deactivated'] as EmploymentStatus[]).filter((value) => value !== item.status).map((value) => <Button key={value} variant={value === 'Retired' || value === 'Deactivated' ? 'destructive' : 'outline'} disabled={!reason.trim() || changeStatus.isPending} onClick={() => submitStatus(value)}>{statusLabels[value]}</Button>)}</div>{(changeStatus.isError || link.isError || unlink.isError) && <p className="text-sm text-destructive" role="alert">تعذر حفظ التغيير. قد تكون البيانات تغيرت؛ حدّث اللوحة وحاول مرة أخرى.</p>}</section>}
      <section className="space-y-2"><h3 className="font-semibold">آخر سجل تدقيق</h3>{history.isLoading ? <p className="text-sm text-muted-foreground">جاري تحميل السجل...</p> : history.data?.items.length ? history.data.items.slice(0, 8).map((event) => <div key={event.id} className="rounded-lg border border-border p-3 text-xs"><div className="flex justify-between gap-3"><span className="font-semibold">{event.eventType}</span><span className="text-muted-foreground" dir="ltr">{new Date(event.occurredAtUtc).toLocaleString('ar-EG')}</span></div><p className="mt-1 text-muted-foreground">{event.reason ?? 'بدون سبب مسجل'}</p></div>) : <p className="text-sm text-muted-foreground">لا توجد أحداث تدقيق لهذا الموظف.</p>}</section>
    </div>
  </DetailDrawer>
}

function EmployeeFormDialog({ open, employee, jobs, isPending, hasError, onClose, onSave }: { readonly open: boolean; readonly employee?: EmployeeResponse; readonly jobs: JobResponse[]; readonly isPending: boolean; readonly hasError: boolean; readonly onClose: () => void; readonly onSave: (request: EmployeeRequest) => void }) {
  const [nameAr, setNameAr] = useState(employee?.nameAr ?? '')
  const [code, setCode] = useState(employee?.employeeCode ?? '')
  const [nameEn, setNameEn] = useState(employee?.nameEn ?? '')
  const [phoneNumber, setPhoneNumber] = useState(employee?.phoneNumber ?? '')
  const [hiredOn, setHiredOn] = useState(employee?.hiredOn ?? '')
  const [jobId, setJobId] = useState<string | null>(employee?.job?.id ?? null)
  const save = () => onSave({ nameAr, employeeCode: code, nameEn: nameEn || null, phoneNumber: employee?.phoneNumber !== undefined ? phoneNumber : undefined, hiredOn: hiredOn || null, jobId })
  return <Dialog open={open} onOpenChange={onClose}><DialogHeader onClose={onClose}><DialogTitle>{employee ? 'تعديل بيانات الموظف' : 'إضافة موظف'}</DialogTitle><DialogDescription>لا يتم إنشاء حساب دخول تلقائيًا؛ الربط بالحساب خطوة مستقلة.</DialogDescription></DialogHeader><DialogContent><div className="space-y-3"><FormField label="الاسم بالعربية" required><Input value={nameAr} onChange={(event) => setNameAr(event.target.value)} /></FormField><FormField label="كود الموظف" required><Input value={code} onChange={(event) => setCode(event.target.value)} dir="ltr" /></FormField><FormField label="الاسم بالإنجليزية"><Input value={nameEn} onChange={(event) => setNameEn(event.target.value)} dir="ltr" /></FormField>{employee?.phoneNumber !== undefined && <FormField label="رقم الهاتف"><Input value={phoneNumber} onChange={(event) => setPhoneNumber(event.target.value)} dir="ltr" /></FormField>}<FormField label="تاريخ التعيين"><Input type="date" value={hiredOn} onChange={(event) => setHiredOn(event.target.value)} dir="ltr" /></FormField><FormField label="الوظيفة"><Combobox value={jobId} onChange={setJobId} options={jobs.map((job) => ({ value: job.id, label: job.nameAr ?? job.code, description: job.nameAr ? job.code : undefined }))} placeholder="اختر الوظيفة إن كانت معروفة" /></FormField>{hasError && <p className="text-sm text-destructive" role="alert">تعذر حفظ الموظف. راجع الكود والصلاحيات ثم حاول مرة أخرى.</p>}</div></DialogContent><DialogFooter><Button variant="outline" onClick={onClose}>إلغاء</Button><Button disabled={isPending || !nameAr.trim() || !code.trim()} onClick={save}>{isPending ? 'جاري الحفظ...' : 'حفظ الموظف'}</Button></DialogFooter></Dialog>
}

function Info({ label, value, bidi = false }: { readonly label: string; readonly value: string; readonly bidi?: boolean }) { return <div><p className="text-xs text-muted-foreground">{label}</p><p className="mt-1 font-medium">{bidi ? <BidiText>{value}</BidiText> : value}</p></div> }
