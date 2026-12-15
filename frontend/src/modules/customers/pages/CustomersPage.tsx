import { useState } from 'react'
import { Plus, Settings, Users, Wallet } from 'lucide-react'
import { Badge, Button, Card, DataTable, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePosContext } from '@/modules/sales/public'
import { useCustomers } from '../hooks/use-customers'
import { CustomerPickerDialog } from '../components/CustomerPickerDialog'
import { CustomerEditDialog } from '../components/CustomerEditDialog'
import { CustomerReceivablesDialog } from '../components/CustomerReceivablesDialog'
import type { Customer } from '../types/customers.types'

export function CustomersPage() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [pickerOpen, setPickerOpen] = useState(false)
  const [editingCustomer, setEditingCustomer] = useState<Customer | null>(null)
  const [receivablesCustomer, setReceivablesCustomer] = useState<Customer | null>(null)

  const user = useCurrentUser()
  const posContext = usePosContext()
  const permissions = new Set(user.data?.permissions ?? [])
  const canCreate = permissions.has('customers.create')
  const canEdit = permissions.has('customers.edit')
  const canViewFinancial = permissions.has('customers.financial.view')
  const canCollect = permissions.has('cash.payment.record')

  const query = useCustomers({ page, pageSize: 25, search, includeInactive: true })

  const columns: ColumnDef<Customer>[] = [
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
      header: 'الأهلية للآجل',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5">
          <Badge variant={row.creditEligible ? 'info' : 'secondary'}>
            {row.creditEligible ? 'مؤهل للآجل' : 'نقدي فقط'}
          </Badge>
          {row.creditEligible && row.creditLimitText && (
            <span className="text-[11px] font-mono text-muted-foreground">
              (الحد: {row.creditLimitText} ج.م)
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
          {canViewFinancial && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setReceivablesCustomer(row)}
              className="gap-1.5 text-xs font-bold"
            >
              <Wallet className="size-3.5" />
              <span>الحساب الآجل</span>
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
        subtitle="إدارة بيانات العملاء، أرقام التواصل، وحدود البيع الآجل المعتمدة."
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
        تسجيل العميل اختياري للبيع العادي؛ مطلوب فقط في عمليات البيع والتحصيل الآجل.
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
    </div>
  )
}
