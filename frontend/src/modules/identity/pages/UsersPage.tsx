import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Check, Copy, Eye, KeyRound, Plus, Shield, UserX } from 'lucide-react'
import { Badge, Button, Card, CardContent, ConfirmDialog, DataTable, DetailDrawer, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FilterBar, FormField, Input, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCreateUser, useResetPassword, useRoles, useUser, useUsers } from '../hooks/use-identity'
import { identityApi } from '../services/identity.api'
import type { CreateUserRequest, UserResponse } from '../types/identity.types'
import { PermissionStateEditor } from '../components/PermissionStateEditor'

export function UsersPage() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState<UserResponse>()
  const [createOpen, setCreateOpen] = useState(false)
  const [temporaryPassword, setTemporaryPassword] = useState<string>()
  const query = useUsers(search, page, 25)
  const create = useCreateUser()

  const columns: ColumnDef<UserResponse>[] = [
    { id: 'username', header: 'المستخدم', cell: ({ row }) => <div><p className="font-semibold">{row.displayName}</p><p className="font-mono text-xs text-muted-foreground" dir="ltr">{row.username}</p></div> },
    { id: 'status', header: 'الحالة', cell: ({ row }) => <Badge variant={row.status === 'Active' ? 'success' : 'warning'}>{statusLabel(row.status)}</Badge> },
    { id: 'roles', header: 'الأدوار', cell: ({ row }) => <span>{row.roles.map((role) => role.nameAr).join('، ') || 'بدون دور'}</span> },
    { id: 'actions', header: 'إجراءات', align: 'end', cell: ({ row }) => <Button size="sm" variant="outline" onClick={(event) => { event.stopPropagation(); setSelected(row) }}><Eye className="size-4" />عرض</Button> },
  ]

  return <div className="space-y-5">
    <PageHeader title="المستخدمون" subtitle="إدارة حسابات العاملين، الأدوار، والتفويضات المباشرة." primaryAction={{ label: 'مستخدم جديد', icon: <Plus className="size-4" />, onClick: () => setCreateOpen(true) }} />
    <FilterBar searchInput={<SearchField value={search} onChange={(value) => { setSearch(value); setPage(1) }} placeholder="ابحث باسم المستخدم أو الاسم الظاهر" />} activeFilterCount={search ? 1 : 0} onResetFilters={() => setSearch('')} />
    <DataTable columns={columns} data={query.data?.items ?? []} isLoading={query.isLoading} error={query.isError ? query.error : null} onRetry={() => void query.refetch()} isFiltered={Boolean(search)} emptyTitle="لا توجد حسابات" emptyDescription="أنشئ أول حساب بعد مراجعة الدور المطلوب." onRowClick={setSelected} />
    <Pagination pageIndex={page - 1} pageSize={25} totalCount={query.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} />
    {selected && <UserDrawer userId={selected.id} onClose={() => setSelected(undefined)} />}
    {createOpen && <CreateUserDialog open={createOpen} onClose={() => setCreateOpen(false)} isPending={create.isPending} error={create.isError} onCreate={(request) => create.mutate(request, { onSuccess: (result) => { setTemporaryPassword(result.temporaryPassword); setCreateOpen(false) } })} />}
    {temporaryPassword && <TemporaryPasswordDialog password={temporaryPassword} onClose={() => setTemporaryPassword(undefined)} />}
  </div>
}

function UserDrawer({ userId, onClose }: { readonly userId: string; readonly onClose: () => void }) {
  const [showPermissions, setShowPermissions] = useState(false)
  const [confirmAction, setConfirmAction] = useState<'reset' | 'disable' | 'reactivate'>()
  const [temporaryPassword, setTemporaryPassword] = useState<string>()
  const user = useUser(userId)
  const roles = useRoles()
  const queryClient = useQueryClient()
  const roleMutation = useMutation({ mutationFn: ({ roleId, assign }: { roleId: string; assign: boolean }) => assign ? identityApi.assignRole(userId, roleId) : identityApi.removeRole(userId, roleId), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['identity'] }) })
  const resetMutation = useResetPassword()
  const stateMutation = useMutation({ mutationFn: (action: 'disable' | 'reactivate') => action === 'disable' ? identityApi.disableUser(userId) : identityApi.reactivateUser(userId), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['identity'] }) })

  if (user.isLoading || !user.data) return <DetailDrawer open onOpenChange={(open) => !open && onClose()} title="تحميل الحساب"><p className="text-sm text-muted-foreground">جاري تحميل بيانات الحساب...</p></DetailDrawer>
  const currentUser = user.data
  const assigned = new Set(currentUser.roles.map((role) => role.id))
  const actionPending = resetMutation.isPending || stateMutation.isPending

  const confirm = () => {
    if (confirmAction === 'reset') resetMutation.mutate(userId, { onSuccess: (result) => { setTemporaryPassword(result.temporaryPassword); setConfirmAction(undefined) } })
    if (confirmAction === 'disable' || confirmAction === 'reactivate') stateMutation.mutate(confirmAction, { onSuccess: () => setConfirmAction(undefined) })
  }

  return <>
    <DetailDrawer open onOpenChange={(open) => !open && onClose()} title={currentUser.displayName} subtitle={`اسم المستخدم: ${currentUser.username}`} status={<Badge variant={currentUser.status === 'Active' ? 'success' : 'warning'}>{statusLabel(currentUser.status)}</Badge>}>
      <div className="space-y-4">
        <Card><CardContent className="space-y-2"><p className="text-sm">الأدوار: {currentUser.roles.map((role) => role.nameAr).join('، ') || 'بدون دور'}</p><p className="text-sm">الصلاحيات المباشرة: {currentUser.directPermissions.length}</p><p className="text-sm">آخر دخول: {currentUser.lastAuthenticatedAtUtc ? new Date(currentUser.lastAuthenticatedAtUtc).toLocaleString('ar-EG') : 'لم يسجل دخولًا بعد'}</p></CardContent></Card>
        <div><h3 className="mb-2 text-sm font-semibold">تعيين دور</h3><div className="flex flex-wrap gap-2">{(roles.data ?? []).map((role) => <Button key={role.id} size="sm" variant={assigned.has(role.id) ? 'default' : 'outline'} disabled={roleMutation.isPending} onClick={() => roleMutation.mutate({ roleId: role.id, assign: !assigned.has(role.id) })}>{assigned.has(role.id) ? `إزالة ${role.nameAr}` : `تعيين ${role.nameAr}`}</Button>)}</div>{roleMutation.isError && <p className="mt-2 text-sm text-destructive">تعذر حفظ تغيير الدور. راجع الصلاحيات وحاول مرة أخرى.</p>}</div>
        <Button variant="outline" onClick={() => setShowPermissions((value) => !value)}><Shield className="size-4" />{showPermissions ? 'إخفاء مصفوفة الصلاحيات' : 'فتح مصفوفة الصلاحيات'}</Button>
        {showPermissions && <PermissionStateEditor userId={currentUser.id} />}
        {resetMutation.isError && <p className="text-sm text-destructive">تعذر إصدار كلمة المرور المؤقتة. قد تكون حالة الحساب تغيرت؛ حدّث البيانات وحاول مرة أخرى.</p>}
        {stateMutation.isError && <p className="text-sm text-destructive">تعذر تغيير حالة الحساب. حدّث البيانات وحاول مرة أخرى.</p>}
        <div className="flex flex-wrap gap-2"><Button variant="outline" disabled={actionPending} onClick={() => setConfirmAction('reset')}><KeyRound className="size-4" />إصدار كلمة مرور مؤقتة</Button>{currentUser.status === 'Active' ? <Button variant="destructive" disabled={actionPending} onClick={() => setConfirmAction('disable')}><UserX className="size-4" />إيقاف الحساب</Button> : <Button variant="outline" disabled={actionPending} onClick={() => setConfirmAction('reactivate')}>إعادة تفعيل الحساب</Button>}</div>
      </div>
    </DetailDrawer>
    <ConfirmDialog open={Boolean(confirmAction)} onOpenChange={(open) => !open && setConfirmAction(undefined)} title={confirmTitle(confirmAction)} message={confirmMessage(confirmAction, currentUser.displayName)} onConfirm={confirm} confirmLabel={confirmAction === 'reset' ? 'إصدار كلمة المرور' : confirmAction === 'disable' ? 'إيقاف الحساب' : 'إعادة التفعيل'} variant={confirmAction === 'disable' ? 'danger' : 'primary'} isLoading={actionPending} />
    {temporaryPassword && <TemporaryPasswordDialog password={temporaryPassword} onClose={() => setTemporaryPassword(undefined)} />}
  </>
}

function CreateUserDialog({ open, onClose, onCreate, isPending, error }: { readonly open: boolean; readonly onClose: () => void; readonly onCreate: (request: CreateUserRequest) => void; readonly isPending: boolean; readonly error: boolean }) {
  const [username, setUsername] = useState(''); const [displayName, setDisplayName] = useState('')
  return <Dialog open={open} onOpenChange={onClose}><DialogHeader onClose={onClose}><DialogTitle>إنشاء مستخدم</DialogTitle><DialogDescription>سيتم إصدار كلمة مرور مؤقتة يجب تغييرها عند أول دخول.</DialogDescription></DialogHeader><DialogContent><div className="space-y-3"><FormField label="اسم المستخدم" required><Input value={username} onChange={(event) => setUsername(event.target.value)} autoComplete="off" /></FormField><FormField label="الاسم الظاهر" required><Input value={displayName} onChange={(event) => setDisplayName(event.target.value)} /></FormField>{error && <p className="text-sm text-destructive">تعذر إنشاء الحساب. راجع البيانات أو اسم المستخدم وحاول مرة أخرى.</p>}</div></DialogContent><DialogFooter><Button variant="outline" onClick={onClose}>إلغاء</Button><Button disabled={isPending || !username.trim() || !displayName.trim()} onClick={() => onCreate({ username, displayName })}>إنشاء</Button></DialogFooter></Dialog>
}

function TemporaryPasswordDialog({ password, onClose }: { readonly password: string; readonly onClose: () => void }) {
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
  return <Dialog open onOpenChange={onClose}><DialogHeader onClose={onClose}><DialogTitle>كلمة مرور مؤقتة</DialogTitle><DialogDescription>اعرضها للمستخدم عبر قناة آمنة. ستظهر الآن فقط ولن يتم حفظها في النظام أو المتصفح.</DialogDescription></DialogHeader><DialogContent><div className="space-y-3"><p className="rounded-lg bg-muted p-4 text-center font-mono text-lg" dir="ltr" aria-label="كلمة المرور المؤقتة">{password}</p><Button variant="outline" className="w-full" onClick={() => void copy()}><Copy className="size-4" />{copied ? <><Check className="size-4" />تم النسخ</> : 'نسخ مرة واحدة'}</Button>{copyError && <p className="text-sm text-destructive" role="alert">تعذر النسخ تلقائيًا. انسخها يدويًا عبر قناة آمنة ثم أغلق النافذة.</p>}</div></DialogContent><DialogFooter><Button onClick={onClose}>تم الحفظ بأمان</Button></DialogFooter></Dialog>
}

function statusLabel(status: string) { return status === 'Active' ? 'نشط' : status === 'Suspended' ? 'موقوف' : 'غير مفعل' }
function confirmTitle(action?: 'reset' | 'disable' | 'reactivate') { return action === 'reset' ? 'إصدار كلمة مرور جديدة؟' : action === 'disable' ? 'إيقاف الحساب؟' : 'إعادة تفعيل الحساب؟' }
function confirmMessage(action: 'reset' | 'disable' | 'reactivate' | undefined, displayName: string) { if (action === 'reset') return `سيتم إنهاء جلسات ${displayName} وإصدار كلمة مرور مؤقتة يجب تغييرها عند الدخول التالي.`; if (action === 'disable') return `لن يتمكن ${displayName} من الدخول، وسيتم إنهاء جلساته الحالية فورًا.`; return `سيتم السماح لـ ${displayName} بالدخول مرة أخرى باستخدام بياناته الحالية.` }
