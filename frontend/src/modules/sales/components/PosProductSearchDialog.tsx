import { useEffect, useState } from 'react'
import { Layers, Package, Plus, Search, Tag, X } from 'lucide-react'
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
  Input,
  MoneyDisplay,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePosProducts } from '../hooks/use-sales'
import type { PosProductSearchResponse } from '../types/sales.types'

interface PosProductSearchDialogProps {
  readonly open: boolean
  readonly storeId?: string
  readonly onOpenChange: (open: boolean) => void
  readonly onSelect: (item: PosProductSearchResponse) => void
  readonly onRequestShortage?: (item: PosProductSearchResponse, requestedQuantityText: string) => void
  readonly onRequestAlternatives?: (item: PosProductSearchResponse) => void
}

export function PosProductSearchDialog({
  open,
  storeId,
  onOpenChange,
  onSelect,
  onRequestShortage,
  onRequestAlternatives,
}: PosProductSearchDialogProps) {
  const [search, setSearch] = useState('')
  const [query, setQuery] = useState('')
  const [page, setPage] = useState(1)
  const [shortageItem, setShortageItem] = useState<PosProductSearchResponse | null>(null)
  const [shortageQuantity, setShortageQuantity] = useState('1')
  const [shortageError, setShortageError] = useState<string | null>(null)

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setQuery(search.trim())
      setPage(1)
    }, 250)
    return () => window.clearTimeout(timer)
  }, [search])

  const products = usePosProducts({
    storeLocationId: storeId,
    page,
    pageSize: 15,
    search: query,
  })

  const columns: ColumnDef<PosProductSearchResponse>[] = [
    {
      id: 'product',
      header: 'الصنف وبياناته',
      cell: ({ row }) => (
        <div className="space-y-1">
          <div className="flex items-center gap-2">
            <span className="font-extrabold text-sm text-slate-900 dark:text-slate-100">
              {row.product.nameAr}
            </span>
            {row.product.nameEn && (
              <span className="text-xs text-slate-500 font-mono" dir="ltr">
                {row.product.nameEn}
              </span>
            )}
          </div>
        </div>
      ),
    },
    {
      id: 'identifier',
      header: 'الباركود والكود',
      cell: ({ row }) => {
        if (!row.product.primaryIdentifier) {
          return <span className="text-slate-400 text-xs">بدون كود أو باركود</span>
        }
        return (
          <span className="inline-flex items-center gap-1.5 rounded-md bg-slate-100 dark:bg-slate-800 px-2 py-0.5 font-mono text-xs font-semibold text-slate-700 dark:text-slate-300">
            <Tag className="size-3 text-primary shrink-0" />
            <BidiText>{row.product.primaryIdentifier}</BidiText>
          </span>
        )
      },
    },
    {
      id: 'unit',
      header: 'الوحدات وأسعار البيع',
      cell: ({ row }) => {
        if (!row.prices.length) {
          return (
            <span className="text-xs font-bold text-destructive">
              لا يوجد سعر بيع معتمد
            </span>
          )
        }
        return (
          <div className="flex flex-wrap items-center gap-1.5">
            {row.prices.map((price) => (
              <div
                key={price.id}
                className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-slate-800/80 px-2.5 py-1 text-xs"
              >
                <span className="font-semibold text-slate-700 dark:text-slate-300">
                  {price.unitNameAr}:
                </span>
                <span className="font-bold text-primary font-mono">
                  <MoneyDisplay value={price.priceText} currency={price.currency} size="sm" />
                </span>
              </div>
            ))}
          </div>
        )
      },
    },
    {
      id: 'stock',
      header: 'الرصيد المتاح بالمخزن',
      cell: ({ row }) => {
        const isAvailable = row.stock.item.stockStatus.toUpperCase() === 'AVAILABLE'
        return (
          <div className="flex items-center gap-2">
            <span
              className={`text-sm font-extrabold font-mono ${
                isAvailable ? 'text-slate-900 dark:text-slate-100' : 'text-slate-400'
              }`}
            >
              {row.stock.item.quantityDisplay || row.stock.item.quantity || '0'}
            </span>
            <Badge variant={isAvailable ? 'success' : 'warning'} className="text-[10px] px-1.5 py-0 font-bold">
              {isAvailable ? 'جاهز للبيع' : 'غير متاح'}
            </Badge>
          </div>
        )
      },
    },
    {
      id: 'batches',
      header: 'التشغيلات والصلاحية',
      cell: ({ row }) => {
        const positions = row.stock.positions ?? []
        if (positions.length === 0) {
          return <span className="text-xs text-muted-foreground">-</span>
        }
        return (
          <div className="space-y-0.5">
            <p className="text-xs text-muted-foreground flex items-center gap-1">
              <Layers className="size-3 text-slate-400 shrink-0" />
              <span className="font-semibold text-slate-700 dark:text-slate-300">
                {positions.length} {positions.length === 1 ? 'تشغيلة' : 'تشغيلات'}
              </span>
            </p>
            {positions[0]?.expiryDate && (
              <span className="text-[11px] font-mono text-slate-500 block">
                أقرب صلاحية: {new Date(positions[0].expiryDate).toLocaleDateString('ar-EG')}
              </span>
            )}
          </div>
        )
      },
    },
    {
      id: 'select',
      header: 'الإجراء',
      align: 'end',
      cell: ({ row }) => {
        const isAvailable = row.stock.item.stockStatus.toUpperCase() === 'AVAILABLE'
        const canAdd = row.prices.length > 0 && isAvailable
        return (
          <div className="flex flex-col gap-1">
          <Button
            size="sm"
            onClick={() => {
              onSelect(row)
              onOpenChange(false)
            }}
            disabled={!canAdd}
            className="font-bold text-xs gap-1.5 h-8 px-3"
          >
            <Plus className="size-3.5" />
            <span>إضافة للسلة</span>
          </Button>
          {!canAdd && onRequestAlternatives && <Button type="button" size="sm" variant="outline" className="h-7 text-[11px]" onClick={() => { onRequestAlternatives(row); onOpenChange(false) }}>شوف البدائل</Button>}{!isAvailable && onRequestShortage && <Button type="button" size="sm" variant="outline" className="h-7 text-[11px]" onClick={() => { setShortageItem(row); setShortageQuantity('1'); setShortageError(null) }}>تسجيل كنقص</Button>}
          </div>
        )
      },
    },
  ]

  const totalCount = products.data?.totalCount ?? 0

  return (
    <>
    <Dialog
      open={open}
      onOpenChange={onOpenChange}
      size="7xl"
      className="w-full max-w-6xl xl:max-w-7xl 2xl:max-w-[1440px] shadow-2xl"
    >
      <DialogHeader onClose={() => onOpenChange(false)}>
        <div className="flex items-center justify-between w-full pe-2">
          <div className="space-y-0.5">
            <DialogTitle className="text-base font-extrabold flex items-center gap-2">
              <Package className="size-5 text-primary" />
              <span>{shortageItem ? 'تسجيل صنف ناقص' : 'اختيار صنف للبيع من الدليل'}</span>
            </DialogTitle>
            <DialogDescription>
              {shortageItem ? `${shortageItem.product.nameAr} — اكتب الكمية المطلوبة بوحدة البيع المعتمدة.` : 'البحث الشامل في كتالوج الأدوية والأصناف المعتمدة مع عرض أسعار البيع والوحدات والرصيد المتاح.'}
            </DialogDescription>
          </div>
          {!shortageItem && totalCount > 0 && (
            <Badge variant="secondary" className="font-mono font-bold text-xs">
              {totalCount} صنف مطابق
            </Badge>
          )}
        </div>
      </DialogHeader>

      <DialogContent className="space-y-4">
        {shortageItem ? <div className="space-y-2">
          <Input aria-label="الكمية المطلوبة من الصنف" inputMode="decimal" autoFocus value={shortageQuantity} onChange={event => { setShortageQuantity(event.target.value); setShortageError(null) }} />
          {shortageError && <p role="alert" className="text-sm text-destructive">{shortageError}</p>}
        </div> : <>
        {/* Search Bar */}
        <div className="flex items-center gap-2">
          <Input
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            placeholder="ابحث بالاسم التجاري، الباركود، الكود الدولي، أو المادة الفعالة..."
            startIcon={<Search className="size-4 text-primary" />}
            className="h-10 text-sm font-semibold"
            autoFocus
          />
          {search && (
            <Button
              type="button"
              variant="ghost"
              size="sm"
              className="size-10 p-0 shrink-0"
              onClick={() => setSearch('')}
              aria-label="مسح البحث"
            >
              <X className="size-4" />
            </Button>
          )}
        </div>

        {/* Results Table */}
        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 overflow-hidden shadow-xs">
          <DataTable
            columns={columns}
            data={products.data?.items ?? []}
            isLoading={products.isLoading}
            error={products.isError ? 'تعذر تحميل الأصناف من الخادم.' : null}
            onRetry={() => void products.refetch()}
            emptyTitle="لا توجد أصناف مطابقة للبحث"
            emptyDescription="تأكد من كتابة الاسم أو الباركود بشكل صحيح، أو تحقق من إضافة الصنف في دليل المخزن."
          />
        </div>

        {/* Server Pagination */}
        {totalCount > 15 && (
          <Pagination
            pageIndex={page - 1}
            pageSize={15}
            totalCount={totalCount}
            onPageChange={(next) => setPage(next + 1)}
          />
        )}
        </>}
      </DialogContent>

      <DialogFooter className="flex items-center justify-between border-t border-slate-100 dark:border-slate-800 pt-3">
        {!shortageItem && <span className="text-xs text-muted-foreground font-medium">
          اضغط Esc أو زر الإلغاء للرجوع لشاشة البيع والماسح
        </span>}
        {shortageItem ? <>
          <DialogCancelButton onClick={() => setShortageItem(null)}>رجوع</DialogCancelButton>
          <Button type="button" onClick={() => {
            const quantity = shortageQuantity.trim()
            if (!/^\d+(?:\.\d+)?$/.test(quantity) || !/(?=.*[1-9])/.test(quantity)) { setShortageError('اكتب كمية موجبة بصيغة عشرية دقيقة.'); return }
            onRequestShortage?.(shortageItem, quantity)
            setShortageItem(null)
          }}>تسجيل النقص</Button>
        </> : <DialogCancelButton onClick={() => onOpenChange(false)}>إلغاء</DialogCancelButton>}
      </DialogFooter>
    </Dialog>
    </>
  )
}
