import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { CheckSquare, ChartNoAxesCombined, Plus, Settings, Users, Wallet } from 'lucide-react'
import { Link } from 'react-router-dom'
import { Badge, Button, Card, DataTable, PageHeader, Pagination, SearchField } from '@/common/components'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/common/components/ui/dialog'
import { Input } from '@/common/components/ui/input'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePosContext } from '@/modules/sales/public'
import { useCustomers } from '../hooks/use-customers'
import { CustomerPickerDialog } from '../components/CustomerPickerDialog'
import { CustomerEditDialog } from '../components/CustomerEditDialog'
import { CustomerReceivablesDialog } from '../components/CustomerReceivablesDialog'
import { customersApi } from '../services/customers.api'
import type { Customer } from '../types/customers.types'

export function CustomersPage() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [pickerOpen, setPickerOpen] = useState(false)
  const [editingCustomer, setEditingCustomer] = useState<Customer | null>(null)
  const [receivablesCustomer, setReceivablesCustomer] = useState<Customer | null>(null)
  const [selectedIds, setSelectedIds] = useState<string[]>([])
  const [lifecycleDialog, setLifecycleDialog] = useState(false)
  const [lifecycleTarget, setLifecycleTarget] = useState(true)
  const [lifecycleReason, setLifecycleReason] = useState('')
  const queryClient = useQueryClient()
  const lifecycleMutation = useMutation({
    mutationFn: () => customersApi.bulkLifecycle({ customerIds: selectedIds, isActive: lifecycleTarget, reason: lifecycleReason.trim() }),
    onSuccess: async () => { await queryClient.invalidateQueries({ queryKey: ['customers'] }); setSelectedIds([]); setLifecycleDialog(false); setLifecycleReason('') },
  })

  const user = useCurrentUser()
  const posContext = usePosContext()
  const permissions = new Set(user.data?.permissions ?? [])
  const canCreate = permissions.has('customers.create')
  const canEdit = permissions.has('customers.edit')
  const canViewFinancial = permissions.has('customers.financial.view')
  const canCollect = permissions.has('cash.payment.record')
  const canViewCustomerSales = permissions.has('reports.operational.view') && permissions.has('customers.view')

  const query = useCustomers({ page, pageSize: 25, search, includeInactive: true })

  const columns: ColumnDef<Customer>[] = [
    ...(canEdit ? [{ id: 'select', header: 'تحديد', cell: ({ row }: { row: Customer }) => <input aria-label={`تحديد ${row.nameAr}`} type="checkbox" checked={selectedIds.includes(row.id)} onChange={(event) => setSelectedIds((ids) => event.target.checked ? [...ids, row.id] : ids.filter((id) => id !== row.id))} /> }] : []),
    {
      id: 'name',
      header: 'العميل',
      cell: ({ row }) => (
        <div>
          <p className="font-bold text-sm text-slate-900 dark:text-white">{row.nameAr}</p>
          <p className="text-xs text-muted-foreground font-mono">
            {row.code} {row.phone ? `· ${row.phone}` : ''}
          </p>
          {row.legacySourceId && <p className="text-[11px] text-muted-foreground">مصدر قديم #{row.legacySourceId}{row.legacyLifecycleReviewRequired ? ' · يحتاج مراجعة الحالة' : ''}</p>}
          {row.nameEn && <p className="text-xs text-muted-foreground" dir="ltr">{row.nameEn}</p>}
          {(row.mobile || row.telephone) && <p className="text-[11px] text-muted-foreground" dir="ltr">{[row.mobile, row.telephone].filter(Boolean).join(' · ')}</p>}
        </div>
      ),
    },
    {
      id: 'credit',
      header: 'الآجل والحد',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5">
          <Badge variant={row.creditEligible ? 'info' : 'secondary'}>
            {row.creditEligible ? 'ياخد آجل' : 'نقدي فقط'}
          </Badge>
          {row.creditEligible && (
            <span className="text-[11px] font-mono text-muted-foreground">
              {row.creditLimitText ? `(أقصى مبلغ عليه: ${row.creditLimitText} ج.م)` : '(بدون حد)'}
            </span>
          )}
        </div>
      ),
    },
    {
      id: 'status',
      header: 'الحالة',
      cell: ({ row }) => (
        <Badge variant={row.isActive ? 'success' : 'secondary'}>
          {row.isActive ? 'نشط' : 'غير نشط'}
        </Badge>
      ),
    },
    {
      id: 'actions',
      header: 'الإجراءات',
      align: 'end',
      cell: ({ row }) => (
        <div className="flex items-center justify-end gap-1.5">
          {canViewCustomerSales && (
            <Button asChild type="button" variant="outline" size="sm" className="gap-1.5 text-xs font-bold">
              <Link to={{ pathname: '/reports/sales', search: new URLSearchParams({ customerId: row.id }).toString() }} aria-label={`تحليل مبيعات ${row.nameAr}`}>
                <ChartNoAxesCombined className="size-3.5" />
                <span>مبيعات العميل</span>
              </Link>
            </Button>
          )}
          {canViewFinancial && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setReceivablesCustomer(row)}
              className="gap-1.5 text-xs font-bold"
            >
              <Wallet className="size-3.5" />
              <span>حساب العميل</span>
            </Button>
          )}
          {canEdit && (
            <Button
              type="button"
              variant="ghost"
              size="sm"
              onClick={() => setEditingCustomer(row)}
              className="gap-1 text-xs"
              aria-label="تعديل بيانات العميل"
            >
              <Settings className="size-3.5" />
              <span>تعديل</span>
            </Button>
          )}
        </div>
      ),
    },
  ]

  return (
    <div className="space-y-5" dir="rtl">
      <PageHeader
        title="دليل العملاء"
        subtitle="بيانات العملاء وأرقام التواصل وحساب كل عميل: عليه ولا له ولا خالص."
        primaryAction={
          canCreate
            ? {
                label: 'عميل جديد',
                icon: <Plus className="size-4" />,
                onClick: () => setPickerOpen(true),
              }
            : undefined
        }
      />

      <Card className="p-4">
        {canEdit && <div className="mb-3 flex flex-wrap items-center gap-2">
          <span className="text-xs text-muted-foreground">المحدد: {selectedIds.length}</span>
          <Button type="button" size="sm" variant="outline" disabled={!selectedIds.length} onClick={() => { setLifecycleTarget(true); setLifecycleDialog(true) }}>تفعيل المحدد</Button>
          <Button type="button" size="sm" variant="outline" disabled={!selectedIds.length} onClick={() => { setLifecycleTarget(false); setLifecycleDialog(true) }}>إيقاف المحدد</Button>
        </div>}
        <SearchField
          value={search}
          onChange={(value) => {
            setSearch(value)
            setPage(1)
          }}
          placeholder="ابحث باسم العميل أو الكود أو رقم الهاتف..."
        />
      </Card>

      <DataTable
        columns={columns}
        data={query.data?.items ?? []}
        isLoading={query.isLoading}
        error={query.isError ? 'تعذر تحميل قائمة العملاء.' : null}
        onRetry={() => void query.refetch()}
        emptyTitle="لا يوجد عملاء"
        emptyDescription="لم يتم العثور على عملاء مطابقين للبحث."
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={query.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      <div className="text-xs text-muted-foreground">
        <Users className="me-1 inline size-3.5" />
        تسجيل العميل اختياري في البيع النقدي؛ بيبقى مهم لما ياخد آجل أو يورد فلوس في حسابه.
      </div>

      <CustomerPickerDialog
        open={pickerOpen}
        onOpenChange={setPickerOpen}
        onSelect={() => void query.refetch()}
        canCreate={canCreate}
      />

      <CustomerEditDialog
        customer={editingCustomer}
        onOpenChange={(open) => !open && setEditingCustomer(null)}
      />

      <CustomerReceivablesDialog
        open={Boolean(receivablesCustomer)}
        customer={receivablesCustomer ?? undefined}
        storeId={posContext.data?.storeLocationId ?? ''}
        onOpenChange={(open) => !open && setReceivablesCustomer(null)}
        canCollect={canCollect && Boolean(posContext.data?.storeLocationId)}
      />
      <Dialog open={lifecycleDialog} onOpenChange={setLifecycleDialog} size="md">
        <DialogHeader><DialogTitle>{lifecycleTarget ? 'تفعيل العملاء المحددين' : 'إيقاف العملاء المحددين'}</DialogTitle></DialogHeader>
        <DialogContent>
          <p className="text-sm text-muted-foreground">سيتم تغيير حالة {selectedIds.length} عميل فقط. أهلية البيع الآجل لا تتغير.</p>
          <label className="space-y-1 text-sm font-medium">سبب التعديل<Input value={lifecycleReason} onChange={(event) => setLifecycleReason(event.target.value)} maxLength={500} /></label>
          {lifecycleMutation.isError && <p role="alert" className="text-sm text-destructive">تعذر حفظ تغيير الحالة. راجع البيانات والصلاحية ثم أعد المحاولة.</p>}
        </DialogContent>
        <DialogFooter showCancel><Button type="button" disabled={!lifecycleReason.trim() || lifecycleMutation.isPending} onClick={() => lifecycleMutation.mutate()}><CheckSquare className="size-4" /> اعتماد التغيير</Button></DialogFooter>
      </Dialog>
    </div>
  )
}
