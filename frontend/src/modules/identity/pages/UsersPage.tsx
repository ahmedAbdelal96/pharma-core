import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Check, Copy, Eye, Plus } from 'lucide-react'
import {
  Badge,
  BidiText,
  Button,
  DataTable,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  FilterBar,
  FormField,
  Input,
  PageHeader,
  Pagination,
  SearchField,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCreateUser, useUsers } from '../hooks/use-identity'
import type { CreateUserRequest, UserResponse } from '../types/identity.types'
import { discountLimitsSummary, validateDiscountLimits } from '../components/DiscountLimitsForm'

function statusLabel(status: string) {
  return status === 'Active' ? 'نشط' : status === 'Suspended' ? 'موقوف' : 'غير مفعل'
}

export function UsersPage() {
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [createOpen, setCreateOpen] = useState(false)
  const [temporaryPassword, setTemporaryPassword] = useState<string>()
  const query = useUsers(search, page, 25)
  const create = useCreateUser()

  const columns: ColumnDef<UserResponse>[] = [
    {
      id: 'username',
      header: 'المستخدم',
      cell: ({ row }) => (
        <div>
          <p className="font-semibold text-slate-900">{row.displayName}</p>
          <p className="font-mono text-xs text-muted-foreground" dir="ltr">
            <BidiText>{row.username}</BidiText>
          </p>
        </div>
      ),
    },
    {
      id: 'status',
      header: 'الحالة',
      cell: ({ row }) => (
        <Badge variant={row.status === 'Active' ? 'success' : 'warning'}>
          <span className="me-1.5 size-1.5 rounded-full bg-current" />
          {statusLabel(row.status)}
        </Badge>
      ),
    },
    {
      id: 'roles',
      header: 'الأدوار',
      cell: ({ row }) => (
        <span className="text-xs font-medium text-slate-700">
          {row.roles.map((role) => role.nameAr).join('، ') || 'بدون دور'}
        </span>
      ),
    },
    {
      id: 'discountLimits',
      header: 'حدود خصم البيع',
      cell: ({ row }) => (
        <span className="text-xs font-medium text-slate-700">{discountLimitsSummary(row)}</span>
      ),
    },
    {
      id: 'actions',
      header: 'إجراءات',
      align: 'end',
      cell: ({ row }) => (
        <Button
          size="sm"
          variant="outline"
          className="gap-1.5 border-slate-200 text-slate-700 hover:bg-slate-50"
          onClick={(event) => {
            event.stopPropagation()
            navigate(`/identity/users/${row.id}`)
          }}
        >
          <Eye className="size-4 text-emerald-600" />
          عرض الملف
        </Button>
      ),
    },
  ]

  return (
    <div className="space-y-5">
      <PageHeader
        title="المستخدمون"
        subtitle="حسابات العاملين وأدوارهم وحدود خصم البيع لكل واحد فيهم."
        primaryAction={{
          label: 'مستخدم جديد',
          icon: <Plus className="size-4" />,
          onClick: () => setCreateOpen(true),
        }}
      />
      <FilterBar
        searchInput={
          <SearchField
            value={search}
            onChange={(value) => {
              setSearch(value)
              setPage(1)
            }}
            placeholder="ابحث باسم المستخدم أو الاسم الظاهر"
          />
        }
        activeFilterCount={search ? 1 : 0}
        onResetFilters={() => setSearch('')}
      />
      <DataTable
        columns={columns}
        data={query.data?.items ?? []}
        isLoading={query.isLoading}
        error={query.isError ? query.error : null}
        onRetry={() => void query.refetch()}
        isFiltered={Boolean(search)}
        emptyTitle="لا توجد حسابات"
        emptyDescription="أنشئ أول حساب بعد مراجعة الدور المطلوب."
        onRowClick={(row) => navigate(`/identity/users/${row.id}`)}
      />
      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={query.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      {createOpen && (
        <CreateUserDialog
          open={createOpen}
          onClose={() => setCreateOpen(false)}
          isPending={create.isPending}
          error={create.isError}
          onCreate={(request) =>
            create.mutate(request, {
              onSuccess: (result) => {
                setTemporaryPassword(result.temporaryPassword)
                setCreateOpen(false)
              },
            })
          }
        />
      )}
      {temporaryPassword && (
        <TemporaryPasswordDialog
          password={temporaryPassword}
          onClose={() => setTemporaryPassword(undefined)}
        />
      )}
    </div>
  )
}

function CreateUserDialog({
  open,
  onClose,
  onCreate,
  isPending,
  error,
}: {
  readonly open: boolean
  readonly onClose: () => void
  readonly onCreate: (request: CreateUserRequest) => void
  readonly isPending: boolean
  readonly error: boolean
}) {
  const [username, setUsername] = useState('')
  const [displayName, setDisplayName] = useState('')
  const [maxDiscountPercent, setMaxDiscountPercent] = useState('')
  const [maxDiscountAmount, setMaxDiscountAmount] = useState('')
  const discountError = validateDiscountLimits(maxDiscountPercent, maxDiscountAmount)
  return (
    <Dialog open={open} onOpenChange={onClose} size="md">
      <DialogHeader onClose={onClose}>
        <DialogTitle>إنشاء مستخدم جديد</DialogTitle>
        <DialogDescription>
          سيتم إصدار كلمة مرور مؤقتة للمستخدم يجب عليه تغييرها عند أول تسجيل دخول.
        </DialogDescription>
      </DialogHeader>
      <DialogContent>
        <div className="space-y-3">
          <FormField label="اسم المستخدم" required>
            <Input
              value={username}
              onChange={(event) => setUsername(event.target.value)}
              autoComplete="off"
              dir="ltr"
              placeholder="مثال: ahmed_admin"
            />
          </FormField>
          <FormField label="الاسم الظاهر" required>
            <Input
              value={displayName}
              onChange={(event) => setDisplayName(event.target.value)}
              placeholder="مثال: د. أحمد محمد"
            />
          </FormField>
          <div className="grid gap-3 sm:grid-cols-2">
            <FormField label="أقصى خصم بالنسبة % (اختياري)">
              <Input value={maxDiscountPercent} onChange={(event) => setMaxDiscountPercent(event.target.value)} placeholder="مثال: 10" inputMode="decimal" dir="ltr" />
            </FormField>
            <FormField label="أقصى خصم بالجنيه (اختياري)">
              <Input value={maxDiscountAmount} onChange={(event) => setMaxDiscountAmount(event.target.value)} placeholder="مثال: 50" inputMode="decimal" dir="ltr" />
            </FormField>
          </div>
          <p className="text-[11px] text-muted-foreground">سيب خانات الخصم فاضية لو مش عايز تحدد حد دلوقتي؛ تقدر تحددها بعدين من ملف المستخدم.</p>
          {discountError && <p role="alert" className="text-xs font-bold text-destructive">{discountError}</p>}
          {error && (
            <p className="text-xs text-destructive">
              تعذر إنشاء الحساب. راجع البيانات أو اسم المستخدم وحاول مرة أخرى.
            </p>
          )}
        </div>
      </DialogContent>
      <DialogFooter>
        <DialogCancelButton onClick={onClose}>
          إلغاء
        </DialogCancelButton>
        <Button
          disabled={isPending || !username.trim() || !displayName.trim() || Boolean(discountError)}
          onClick={() => onCreate({ username, displayName, maxSalesDiscountPercent: maxDiscountPercent.trim() || null, maxSalesDiscountAmount: maxDiscountAmount.trim() || null })}
          className="bg-emerald-600 hover:bg-emerald-700"
        >
          {isPending ? 'جاري الإنشاء...' : 'إنشاء الحساب'}
        </Button>
      </DialogFooter>
    </Dialog>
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
