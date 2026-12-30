import { useMemo, useState } from 'react'
import { PauseCircle, RotateCcw, Search, Trash2 } from 'lucide-react'
import {
  Badge,
  Button,
  ConfirmDialog,
  DataTable,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  GlobalBarcodeScannerCapture,
  Input,
  MoneyDisplay,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { formatFullDateTime } from '@/common/utils/date-formatter'
import { productsApi } from '@/modules/products-catalog'
import type { HeldSale } from '../types/sales.types'
import { paymentMethodLabel } from '../utils/sales-workflow'

interface HeldSalesDialogProps {
  readonly open: boolean
  readonly heldSales: readonly HeldSale[]
  readonly isLoading: boolean
  readonly error?: string
  readonly busyId?: string | null
  readonly onOpenChange: (open: boolean) => void
  readonly onOpenHeld: (held: HeldSale) => void
  readonly onCancelHeld: (held: HeldSale) => void
  readonly onRetry: () => void
}

export function HeldSalesDialog({
  open,
  heldSales,
  isLoading,
  error,
  busyId,
  onOpenChange,
  onOpenHeld,
  onCancelHeld,
  onRetry,
}: HeldSalesDialogProps) {
  const [search, setSearch] = useState('')
  const [scannedProductId, setScannedProductId] = useState<string | null>(null)
  const [scannedProductName, setScannedProductName] = useState('')
  const [scanError, setScanError] = useState<string | null>(null)
  const [cancelling, setCancelling] = useState<HeldSale | null>(null)

  const filtered = useMemo(() => {
    const query = search.trim().toLowerCase()
    const byScan = scannedProductId
      ? heldSales.filter((held) => held.lines.some((line) => line.productId === scannedProductId))
      : [...heldSales]
    if (!query) return byScan
    return byScan.filter((held) => [
      held.customerNameAr ?? '',
      held.notes ?? '',
      held.createdByNameAr ?? '',
      ...held.lines.map((line) => line.productNameAr),
    ].join(' ').toLowerCase().includes(query))
  }, [heldSales, search, scannedProductId])

  const handleScan = async (barcode: string) => {
    setScanError(null)
    try {
      const resolution = await productsApi.resolve(barcode)
      if (resolution.outcome !== 'SINGLE_MATCH') {
        setScanError(resolution.outcome === 'AMBIGUOUS_MATCHES'
          ? 'الباركود ده مرتبط بأكتر من صنف — ابحث باسم الصنف.'
          : `مش لاقي صنف بالباركود ده: ${barcode}`)
        return
      }
      setScannedProductId(resolution.matches[0].productId)
      setScannedProductName(resolution.matches[0].nameAr)
    } catch {
      setScanError('حصلت مشكلة واحنا بندور على الصنف، جرّب تمسح تاني.')
    }
  }

  const columns: ColumnDef<HeldSale>[] = [
    {
      id: 'customer',
      header: 'العميل',
      cell: ({ row }) => (
        <div>
          <p className="font-bold text-slate-900">{row.customerNameAr || (row.customerId ? 'عميل مسجل' : 'من غير عميل')}</p>
          <p className="text-[11px] text-muted-foreground">
            {row.createdAtUtc ? formatFullDateTime(row.createdAtUtc) : 'وقت التعليق غير راجع من الخادم'}
            {row.createdByNameAr ? ` · علّقها ${row.createdByNameAr}` : ''}
          </p>
          {row.notes && <p className="text-[11px] text-muted-foreground">{row.notes}</p>}
        </div>
      ),
    },
    {
      id: 'items',
      header: 'الأصناف',
      cell: ({ row }) => (
        <div className="max-w-56">
          <Badge variant="secondary">{row.lineCount ?? row.lines.length} {(row.lineCount ?? row.lines.length) === 1 ? 'صنف' : 'أصناف'}</Badge>
          {row.lines.length > 0 && (
            <p className="mt-1 truncate text-[11px] text-muted-foreground">
              {row.lines.map((line) => `${line.productNameAr} × ${line.quantityText}`).join('، ')}
            </p>
          )}
        </div>
      ),
    },
    {
      id: 'payment',
      header: 'الدفع',
      cell: ({ row }) => <span className="text-xs font-semibold">{paymentMethodLabel(row.paymentMethod)}</span>,
    },
    {
      id: 'total',
      header: 'الإجمالي',
      align: 'end',
      cell: ({ row }) => row.totalText
        ? <MoneyDisplay value={row.totalText} currency="EGP" size="sm" />
        : <span className="text-xs text-muted-foreground">يتحسب عند الفتح</span>,
    },
    {
      id: 'actions',
      header: '',
      align: 'end',
      cell: ({ row }) => (
        <div className="flex justify-end gap-1.5">
          <Button
            type="button"
            size="sm"
            className="gap-1.5 font-bold"
            disabled={busyId === row.id}
            onClick={() => onOpenHeld(row)}
          >
            <RotateCcw className="size-3.5" />
            فتح وتعديل
          </Button>
          <Button
            type="button"
            size="sm"
            variant="outline"
            className="gap-1.5 font-bold text-destructive hover:bg-destructive/10"
            disabled={busyId === row.id}
            onClick={() => setCancelling(row)}
          >
            <Trash2 className="size-3.5" />
            إلغاء
          </Button>
        </div>
      ),
    },
  ]

  return (
    <>
      <Dialog open={open} onOpenChange={onOpenChange} size="2xl">
        {open && !cancelling && <GlobalBarcodeScannerCapture scope="dialog" onScan={handleScan} />}
        <DialogHeader onClose={() => onOpenChange(false)}>
          <DialogTitle className="flex items-center gap-2">
            <PauseCircle className="size-5 text-primary" />
            الفواتير المعلقة
          </DialogTitle>
          <DialogDescription>
            الفاتورة المعلقة لسه ما اتبعتش: مفيش خصم مخزون ولا حساب عميل لحد ما تفتحها وتدوس حفظ.
          </DialogDescription>
        </DialogHeader>
        <DialogContent className="space-y-3">
          {scanError && <p role="alert" className="rounded-lg border border-destructive/30 bg-destructive-muted/40 p-3 font-bold text-destructive">{scanError}</p>}
          {scannedProductId && (
            <p role="status" className="flex flex-wrap items-center gap-2 rounded-lg border border-primary/30 bg-primary-muted/40 p-3 font-bold">
              الفواتير اللي فيها «{scannedProductName}» بس.
              <Button type="button" size="sm" variant="outline" onClick={() => { setScannedProductId(null); setScannedProductName('') }}>اعرض الكل</Button>
            </p>
          )}
          <div className="relative max-w-md">
            <Search className="pointer-events-none absolute start-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
            <Input
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="ابحث باسم العميل أو الصنف..."
              className="ps-9"
              autoFocus
            />
          </div>
          <DataTable
            columns={columns}
            data={filtered}
            isLoading={isLoading}
            error={error ?? null}
            onRetry={onRetry}
            emptyTitle={search ? 'مفيش فاتورة معلقة مطابقة للبحث' : 'مفيش فواتير معلقة'}
            emptyDescription="لما تعلّق فاتورة بيع هتظهر هنا وتقدر تفتحها وتكمّلها أو تلغيها."
            keyExtractor={(held) => held.id}
          />
        </DialogContent>
        <DialogFooter>
          <DialogCancelButton onClick={() => onOpenChange(false)}>إغلاق</DialogCancelButton>
        </DialogFooter>
      </Dialog>
      <ConfirmDialog
        open={Boolean(cancelling)}
        onOpenChange={(next) => !next && setCancelling(null)}
        title="إلغاء الفاتورة المعلقة؟"
        message={`هتلغي الفاتورة المعلقة${cancelling?.customerNameAr ? ` بتاعة ${cancelling.customerNameAr}` : ''} نهائيًا. الإلغاء هيتسجل، ومفيش مخزون أو حساب هيتأثر لأنها أصلًا لسه ما اتحفظتش كبيع.`}
        confirmLabel="أيوه، إلغاء الفاتورة"
        cancelLabel="رجوع"
        isLoading={Boolean(cancelling && busyId === cancelling.id)}
        onConfirm={() => {
          if (!cancelling) return
          onCancelHeld(cancelling)
          setCancelling(null)
        }}
      />
    </>
  )
}
