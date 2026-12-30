import { useState } from 'react'
import { Banknote, CreditCard, History, Landmark, Plus, Settings, Vault, WalletCards } from 'lucide-react'
import {
  Badge,
  Button,
  Card,
  CardContent,
  DataTable,
  MoneyDisplay,
  PageHeader,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useInventoryStores } from '@/modules/inventory'
import { useFinancialAccounts } from '../hooks/use-cash-financial'
import { CreateAccountDialog } from '../components/CreateAccountDialog'
import { EditAccountDialog } from '../components/EditAccountDialog'
import { AccountMovementsDialog } from '../components/AccountMovementsDialog'
import type { FinancialAccount } from '../types/cash-financial.types'

const typeBadges = {
  CashDrawer: { label: 'درج الشغل', icon: Banknote, variant: 'default' as const },
  Safe: { label: 'الخزنة', icon: Vault, variant: 'success' as const },
  InstaPay: { label: 'إنستاباي', icon: CreditCard, variant: 'info' as const },
  VodafoneCash: { label: 'فودافون كاش', icon: WalletCards, variant: 'secondary' as const },
  Wallet: { label: 'محفظة ذكية', icon: WalletCards, variant: 'secondary' as const },
  BankAccount: { label: 'حساب بنكي', icon: Landmark, variant: 'info' as const },
  CardSettlement: { label: 'تسوية بطاقات', icon: CreditCard, variant: 'secondary' as const },
  Other: { label: 'حساب آخر', icon: WalletCards, variant: 'default' as const },
}

export function FinancialAccountsPage() {
  const [page, setPage] = useState(1)
  const [createOpen, setCreateOpen] = useState(false)
  const [editingAccount, setEditingAccount] = useState<FinancialAccount | null>(null)
  const [movementsAccount, setMovementsAccount] = useState<FinancialAccount | null>(null)

  const user = useCurrentUser()
  const permissions = new Set(user.data?.permissions ?? [])
  const canManage = permissions.has('cash.account.manage')
  const canViewMovements = permissions.has('cash.summary.view')
  const canExportStatements = permissions.has('reports.export.standard')

  const accounts = useFinancialAccounts({ page, pageSize: 20 })
  const stores = useInventoryStores({ page: 1, pageSize: 100, lifecycle: 'Active' })

  const columns: ColumnDef<FinancialAccount>[] = [
    {
      id: 'name',
      header: 'الاسم',
      cell: ({ row }) => {
        const typeInfo = typeBadges[row.type] ?? { label: 'حساب آخر', icon: Banknote, variant: 'default' as const }
        const Icon = typeInfo.icon
        return (
          <div className="flex items-center gap-3">
            <div className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-slate-100 dark:bg-slate-800 text-slate-700 dark:text-slate-200">
              <Icon className="size-4.5" />
            </div>
            <div>
              <div className="flex items-center gap-2">
                <span className="font-extrabold text-sm text-slate-900 dark:text-white">{row.name}</span>
                {row.isDefault && <Badge variant="success">افتراضي</Badge>}
              </div>
              {row.externalReferenceMasked && (
                <p className="text-xs text-muted-foreground font-mono mt-0.5">{row.externalReferenceMasked}</p>
              )}
            </div>
          </div>
        )
      },
    },
    {
      id: 'type',
      header: 'النوع',
      cell: ({ row }) => {
        const typeInfo = typeBadges[row.type] ?? { label: 'حساب آخر', variant: 'default' as const }
        return <Badge variant={typeInfo.variant}>{typeInfo.label}</Badge>
      },
    },
    {
      id: 'status',
      header: 'الحالة',
      cell: ({ row }) => (
        <Badge variant={row.isActive ? 'success' : 'secondary'}>
          {row.isActive ? 'نشط' : 'معطل'}
        </Badge>
      ),
    },
    {
      id: 'balance',
      header: 'الرصيد',
      align: 'end',
      cell: ({ row }) => (
        <MoneyDisplay value={row.balanceText} currency={row.currency} size="sm" />
      ),
    },
    {
      id: 'actions',
      header: 'الإجراءات',
      align: 'end',
      cell: ({ row }) => (
        <div className="flex items-center justify-end gap-1.5">
          {canViewMovements && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setMovementsAccount(row)}
              className="gap-1.5 text-xs font-bold"
            >
              <History className="size-3.5" />
              <span>الحركات</span>
            </Button>
          )}
          {canManage && (
            <Button
              type="button"
              variant="ghost"
              size="sm"
              onClick={() => setEditingAccount(row)}
              className="gap-1 text-xs"
              aria-label="تعديل الحساب"
            >
              <Settings className="size-3.5" />
              <span>تعديل</span>
            </Button>
          )}
        </div>
      ),
    },
  ]

  const firstStoreId = accounts.data?.items[0]?.storeLocationId ?? stores.data?.items.find((store) => store.isPrimary)?.id ?? ''

  return (
    <div className="space-y-5" dir="rtl">
      <PageHeader
        title="درج الشغل والخزنة والحسابات"
        subtitle="درج الشغل والخزنة وإنستاباي وفودافون كاش، ورصيد كل واحد فيهم."
        primaryAction={
          canManage && firstStoreId
            ? {
                label: 'إضافة حساب جديد',
                icon: <Plus className="size-4" />,
                onClick: () => setCreateOpen(true),
              }
            : undefined
        }
      />

      <Card>
        <CardContent className="p-0">
          <DataTable
            columns={columns}
            data={accounts.data?.items ?? []}
            isLoading={accounts.isLoading}
            error={accounts.isError ? 'تعذر تحميل الحسابات المالية.' : null}
            onRetry={() => void accounts.refetch()}
            emptyTitle="لا توجد حسابات مالية معرفة"
        emptyDescription="ضيف درج الشغل أو الخزنة أو حساب إنستاباي أو فودافون كاش."
          />
        </CardContent>
      </Card>

      <Pagination
        pageIndex={page - 1}
        pageSize={20}
        totalCount={accounts.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      {firstStoreId && (
        <CreateAccountDialog
          open={createOpen}
          storeLocationId={firstStoreId}
          onOpenChange={setCreateOpen}
        />
      )}

      <EditAccountDialog
        account={editingAccount}
        onOpenChange={(open) => !open && setEditingAccount(null)}
      />

      <AccountMovementsDialog
        account={movementsAccount}
        canExport={canExportStatements}
        onOpenChange={(open) => !open && setMovementsAccount(null)}
      />
    </div>
  )
}
