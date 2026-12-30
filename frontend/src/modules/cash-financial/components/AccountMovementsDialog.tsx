import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import {
  BidiText,
  Button,
  Card,
  CardContent,
  Combobox,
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
  SearchField,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { cashFinancialApi } from '../services/cash-financial.api'
import type { AccountMovement, FinancialAccount } from '../types/cash-financial.types'
import { usePharmacyTime } from '@/modules/platform'
import { Download, FileSpreadsheet, Printer } from 'lucide-react'
import { escapeHtml, openPrintDocument } from '@/common/printing/print-document'

function saveFile(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = filename
  anchor.click()
  URL.revokeObjectURL(url)
}

const movementLabels: Record<string, string> = {
  SaleTender: 'تحصيل مبيعات', SaleRefund: 'رد مبيعات', CustomerCollection: 'تحصيل عميل', CustomerDeposit: 'توريد عميل',
  SupplierPayment: 'سداد مورد', SupplierRefund: 'رد مورد', CashDeposit: 'إيداع',
  CashWithdrawal: 'سحب', Expense: 'مصروف', OtherIncome: 'إيراد آخر', InternalTransfer: 'تحويل بين الحسابات',
  OpeningBalance: 'رصيد افتتاحي', Reversal: 'عكس حركة', PaymentProcessingFee: 'رسوم تحصيل', OwnerContribution: 'مساهمة من المالك', OwnerWithdrawal: 'سحب للمالك',
}

interface AccountMovementsDialogProps {
  readonly account?: FinancialAccount | null
  readonly canExport: boolean
  readonly onOpenChange: (open: boolean) => void
}

export function AccountMovementsDialog({ account, canExport, onOpenChange }: AccountMovementsDialogProps) {
  const [page, setPage] = useState(1)
  const [search, setSearch] = useState('')
  const [movementType, setMovementType] = useState<string | null>(null)
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState('')
  const pharmacyTime = usePharmacyTime()
  const today = pharmacyTime.data?.businessDate ?? ''
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  useEffect(() => {
    if (!today) return
    setTo((current) => current || today)
    setFrom((current) => current || `${today.slice(0, 7)}-01`)
  }, [today])
  const movements = useQuery({
    queryKey: ['cash-financial', 'account-statement', account?.id, from, to, search, movementType, page],
    queryFn: () => cashFinancialApi.accountStatement(account!.id, { from, to, search: search || undefined, movementType: movementType ?? undefined, page, pageSize: 15 }),
    enabled: Boolean(account && from && to),
  })

  if (!account) return null

  const exportStatement = async (format: 'csv' | 'xlsx') => {
    setExporting(true)
    setExportError('')
    try {
      const file = await cashFinancialApi.exportAccountStatement(account.id, { from, to, search: search || undefined, movementType: movementType ?? undefined }, format)
      saveFile(file.blob, file.filename)
    } catch {
      setExportError('تعذر تصدير كشف الحساب. راجع الفترة والصلاحيات وحاول تاني.')
    } finally {
      setExporting(false)
    }
  }

  const printStatement = async () => {
    setExporting(true)
    setExportError('')
    try {
      const statement = await cashFinancialApi.printAccountStatement(account.id, { from, to, search: search || undefined, movementType: movementType ?? undefined })
      const cell = (value: string) => `<td>${escapeHtml(value)}</td>`
      const rows = statement.items.map(row => `<tr>${cell(row.businessDate ?? formatFullDateTime(row.createdAtUtc))}${cell(movementLabels[row.movementType] ?? 'حركة مالية')}${cell(row.sourceDocumentId)}${cell(row.amountText)}${cell(row.reason || row.classificationCode || '—')}${cell(row.actorDisplayName || '—')}${cell(row.reversesMovementId ? 'حركة عكس' : 'أصل')}</tr>`).join('')
      const content = `<header><strong>PharmaCore</strong><span>إدارة الصيدلية</span></header><h1>كشف حساب مالي</h1><p>الحساب: <b>${escapeHtml(statement.accountName)}</b></p><p>الفترة: ${escapeHtml(statement.from)} — ${escapeHtml(statement.to)}</p><section><p>رصيد أول المدة: ${escapeHtml(statement.openingBalanceText)} ${escapeHtml(account.currency)}</p><p>الوارد: ${escapeHtml(statement.incomingText)} ${escapeHtml(account.currency)}</p><p>المنصرف: ${escapeHtml(statement.outgoingText)} ${escapeHtml(account.currency)}</p><p>رصيد آخر المدة: ${escapeHtml(statement.closingBalanceText)} ${escapeHtml(account.currency)}</p></section><table><thead><tr><th>التاريخ</th><th>نوع الحركة</th><th>المستند المصدري</th><th>المبلغ</th><th>البيان</th><th>بواسطة</th><th>الحالة</th></tr></thead><tbody>${rows}</tbody></table><footer>وقت الطباعة UTC: ${escapeHtml(new Date().toISOString())}</footer><style>header{display:flex;justify-content:space-between;border-bottom:2px solid #0f766e;padding:0 0 8px}h1{font-size:20px;margin:16px 0 8px}section{display:grid;grid-template-columns:repeat(4,1fr);gap:8px;border-block:1px solid #cbd5e1;padding:8px 0;margin:12px 0}section p{margin:0;font-size:11px}table{width:100%;border-collapse:collapse;font-size:10px}th,td{padding:6px 4px;border-bottom:1px solid #cbd5e1;text-align:right;vertical-align:top}th{background:#f1f5f9}thead{display:table-header-group}tr{break-inside:avoid}footer{margin-top:12px;color:#475569;font-size:10px}@page{size:A4 portrait;margin:12mm}</style>`
      openPrintDocument({ title: `كشف حساب ${statement.accountName}`, content, pageSize: 'A4 portrait' })
    } catch {
      setExportError('تعذرت طباعة كشف الحساب. راجع الفترة والصلاحيات وحاول تاني.')
    } finally {
      setExporting(false)
    }
  }

  const columns: ColumnDef<AccountMovement>[] = [
    {
      id: 'date',
      header: 'التاريخ',
      cell: ({ row }) => (
          <span className="text-xs text-muted-foreground font-mono">
          <BidiText>{row.businessDate ?? formatFullDateTime(row.createdAtUtc)}</BidiText>
        </span>
      ),
    },
    {
      id: 'type',
      header: 'نوع الحركة',
      cell: ({ row }) => <span className="font-bold text-xs">{movementLabels[row.movementType] ?? 'حركة مالية'}</span>,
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
    { id: 'reason', header: 'البيان', cell: ({ row }) => <span className="max-w-56 truncate text-xs">{row.reason || row.classificationCode || '—'}</span> },
    { id: 'actor', header: 'بواسطة', cell: ({ row }) => <span className="text-xs">{row.actorDisplayName || '—'}</span> },
  ]

  return (
    <Dialog open={Boolean(account)} onOpenChange={onOpenChange} size="4xl" className="max-h-[calc(100dvh-2rem)] overflow-y-auto">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>حركات الحساب: {account.name}</DialogTitle>
        <DialogDescription>
          سجل الحركات المالية المعتمدة الموثقة في قاعدة بيانات PostgreSQL.
        </DialogDescription>
      </DialogHeader>
      <DialogContent className="max-h-none overflow-visible space-y-4">
        <div className="flex items-center justify-between rounded-xl bg-slate-50 dark:bg-slate-800/50 p-3 border border-slate-200 dark:border-slate-700">
          <span className="text-xs font-bold text-slate-700 dark:text-slate-300">الرصيد الدفتري الحالي:</span>
          <MoneyDisplay value={account.balanceText} currency={account.currency} size="lg" />
        </div>

        <div className="flex flex-wrap items-end gap-3 rounded-xl border p-3 print:hidden">
          <label className="grid gap-1 text-xs font-semibold">من تاريخ<input type="date" value={from} onChange={(event) => { setFrom(event.target.value); setPage(1) }} className="h-9 rounded-md border bg-background px-2" /></label>
          <label className="grid gap-1 text-xs font-semibold">إلى تاريخ<input type="date" value={to} onChange={(event) => { setTo(event.target.value); setPage(1) }} className="h-9 rounded-md border bg-background px-2" /></label>
          <div className="min-w-52 flex-1"><SearchField value={search} onChange={value => { setSearch(value); setPage(1) }} placeholder="ابحث في الحركات والمستندات" shortcut="" /></div>
          <Combobox id="account-statement-movement-type" label="نوع الحركة" className="w-52" value={movementType} onChange={value => { setMovementType(value); setPage(1) }} options={[{ value: '', label: 'كل الحركات' }, ...Object.entries(movementLabels).map(([value, label]) => ({ value, label }))]} placeholder="كل الحركات" />
          <div className="ms-auto flex flex-wrap gap-4 text-xs">
            <span>رصيد أول المدة <b dir="ltr">{movements.data?.openingBalanceText ?? '—'}</b></span>
            <span>وارد <b dir="ltr">{movements.data?.incomingText ?? '—'}</b></span>
            <span>منصرف <b dir="ltr">{movements.data?.outgoingText ?? '—'}</b></span>
            <span>رصيد آخر المدة <b dir="ltr">{movements.data?.closingBalanceText ?? '—'}</b></span>
          </div>
          {canExport && <div className="flex w-full justify-end gap-2 border-t pt-3">
            <Button variant="outline" size="sm" disabled={!movements.data || exporting} onClick={() => void printStatement()}><Printer className="me-2 size-4"/>طباعة الكشف</Button>
            <Button variant="outline" size="sm" disabled={!movements.data || exporting} onClick={() => void exportStatement('csv')}><Download className="me-2 size-4"/>تصدير CSV</Button>
            <Button variant="outline" size="sm" disabled={!movements.data || exporting} onClick={() => void exportStatement('xlsx')}><FileSpreadsheet className="me-2 size-4"/>تصدير Excel</Button>
          </div>}
          {exportError && <p role="alert" className="w-full text-sm text-destructive">{exportError}</p>}
        </div>

        <div className="hidden sm:block">
          <DataTable
            columns={columns}
            data={movements.data?.items ?? []}
            isLoading={movements.isLoading}
            error={movements.isError ? 'تعذر تحميل سجل الحركات المالية.' : null}
            onRetry={() => void movements.refetch()}
            emptyTitle="لا توجد حركات مالية مسجلة"
            emptyDescription="لم يتم تسجيل أي عمليات بيع أو تحصيل على هذا الحساب بعد."
          />
        </div>
        <div className="grid gap-2 sm:hidden" aria-label="حركات الحساب المالية">
          {movements.isLoading ? <p role="status" className="py-5 text-center text-sm text-muted-foreground">جاري تحميل الحركات…</p> : movements.isError ? <p role="alert" className="py-5 text-center text-sm text-destructive">تعذر تحميل سجل الحركات المالية.</p> : movements.data?.items.length ? movements.data.items.map(row => <Card key={row.id}>
            <CardContent className="space-y-2 p-3 text-sm">
              <div className="flex items-start justify-between gap-3"><span className="font-semibold">{movementLabels[row.movementType] ?? 'حركة مالية'}</span><BidiText className="text-xs text-muted-foreground">{row.businessDate ?? formatFullDateTime(row.createdAtUtc)}</BidiText></div>
              <div className="flex items-start justify-between gap-3"><span className="text-xs text-muted-foreground">المستند</span><BidiText className="max-w-[65%] break-all text-end text-xs">{row.sourceDocumentId}</BidiText></div>
              <div className="flex items-start justify-between gap-3"><span className="text-xs text-muted-foreground">المبلغ</span><MoneyDisplay value={row.amountText} currency={account.currency} size="sm" /></div>
              <div className="flex items-start justify-between gap-3"><span className="text-xs text-muted-foreground">البيان</span><span className="max-w-[65%] break-words text-end text-xs">{row.reason || row.classificationCode || '—'}</span></div>
              <div className="flex items-center justify-between gap-3 border-t pt-2 text-xs"><span>{row.actorDisplayName || '—'}</span><span>{row.reversesMovementId ? 'حركة عكس' : 'أصل'}</span></div>
            </CardContent>
          </Card>) : <p className="py-5 text-center text-sm text-muted-foreground">لا توجد حركات مالية مسجلة للفترة.</p>}
        </div>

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
