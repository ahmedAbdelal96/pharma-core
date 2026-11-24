import { useState } from 'react'
import {
  BidiText,
  DataTable,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  MoneyDisplay,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useAccountMovements } from '../hooks/use-cash-financial'
import type { AccountMovement, FinancialAccount } from '../types/cash-financial.types'

interface AccountMovementsDialogProps {
  readonly account?: FinancialAccount | null
  readonly onOpenChange: (open: boolean) => void
}

export function AccountMovementsDialog({ account, onOpenChange }: AccountMovementsDialogProps) {
  const [page, setPage] = useState(1)
  const movements = useAccountMovements({
    accountId: account?.id,
    page,
    pageSize: 15,
  })

  if (!account) return null

  const columns: ColumnDef<AccountMovement>[] = [
    {
      id: 'date',
      header: 'التاريخ',
      cell: ({ row }) => (
        <span className="text-xs text-muted-foreground font-mono">
          <BidiText>{new Date(row.createdAtUtc).toLocaleString('ar-EG')}</BidiText>
        </span>
      ),
    },
    {
      id: 'type',
      header: 'نوع الحركة',
      cell: ({ row }) => <span className="font-bold text-xs">{row.movementType}</span>,
    },
    {
      id: 'document',
      header: 'المستند المصدري',
      cell: ({ row }) => (
        <span className="font-mono text-xs">
          <BidiText>{row.sourceDocumentId}</BidiText>
        </span>
      ),
    },
    {
      id: 'amount',
      header: 'المبلغ',
      align: 'end',
      cell: ({ row }) => <MoneyDisplay value={row.amountText} currency={account.currency} size="sm" />,
    },
  ]

  return (
    <Dialog open={Boolean(account)} onOpenChange={onOpenChange} size="4xl">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>حركات الحساب: {account.name}</DialogTitle>
        <DialogDescription>
          سجل الحركات المالية المعتمدة الموثقة في قاعدة بيانات PostgreSQL.
        </DialogDescription>
      </DialogHeader>
      <DialogContent className="space-y-4">
        <div className="flex items-center justify-between rounded-xl bg-slate-50 dark:bg-slate-800/50 p-3 border border-slate-200 dark:border-slate-700">
          <span className="text-xs font-bold text-slate-700 dark:text-slate-300">الرصيد الدفتري الحالي:</span>
          <MoneyDisplay value={account.balanceText} currency={account.currency} size="lg" />
        </div>

        <DataTable
          columns={columns}
          data={movements.data?.items ?? []}
          isLoading={movements.isLoading}
          error={movements.isError ? 'تعذر تحميل سجل الحركات المالية.' : null}
          onRetry={() => void movements.refetch()}
          emptyTitle="لا توجد حركات مالية مسجلة"
          emptyDescription="لم يتم تسجيل أي عمليات بيع أو تحصيل على هذا الحساب بعد."
        />

        <Pagination
          pageIndex={page - 1}
          pageSize={15}
          totalCount={movements.data?.totalCount ?? 0}
          onPageChange={(next) => setPage(next + 1)}
        />
      </DialogContent>
      <DialogFooter>
        <DialogCancelButton onClick={() => onOpenChange(false)}>
          إغلاق
        </DialogCancelButton>
      </DialogFooter>
    </Dialog>
  )
}
