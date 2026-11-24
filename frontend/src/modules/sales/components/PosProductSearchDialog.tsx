import { useEffect, useState } from 'react'
import { Search } from 'lucide-react'
import { Badge, Button, DataTable, Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle, Input, Pagination, MoneyDisplay, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePosProducts } from '../hooks/use-sales'
import type { PosProductSearchResponse } from '../types/sales.types'

interface PosProductSearchDialogProps { readonly open: boolean; readonly storeId?: string; readonly onOpenChange: (open: boolean) => void; readonly onSelect: (item: PosProductSearchResponse) => void }

export function PosProductSearchDialog({ open, storeId, onOpenChange, onSelect }: PosProductSearchDialogProps) {
  const [search, setSearch] = useState('')
  const [query, setQuery] = useState('')
  const [page, setPage] = useState(1)
  useEffect(() => { const timer = window.setTimeout(() => { setQuery(search.trim()); setPage(1) }, 250); return () => window.clearTimeout(timer) }, [search])
  const products = usePosProducts({ storeLocationId: storeId, page, pageSize: 20, search: query })
  const columns: ColumnDef<PosProductSearchResponse>[] = [
    { id: 'product', header: 'الصنف', cell: ({ row }) => <div><p className="font-bold">{row.product.nameAr}</p><p className="text-xs text-muted-foreground">{row.product.primaryIdentifier ? <BidiText>{row.product.primaryIdentifier}</BidiText> : 'بدون باركود'}</p></div> },
    { id: 'unit', header: 'الوحدات والأسعار', cell: ({ row }) => <div className="space-y-1">{row.prices.length ? row.prices.map((price) => <div key={price.id} className="flex items-center gap-2 text-xs"><span>{price.unitNameAr}</span><MoneyDisplay value={price.priceText} currency={price.currency} /></div>) : <span className="text-destructive">لا يوجد سعر بيع معتمد</span>}</div> },
    { id: 'stock', header: 'المخزون', cell: ({ row }) => <Badge variant={row.stock.item.stockStatus.toUpperCase() === 'AVAILABLE' ? 'success' : 'warning'}>{row.stock.item.stockStatus.toUpperCase() === 'AVAILABLE' ? 'متاح' : 'غير جاهز للبيع'}</Badge> },
    { id: 'select', header: 'اختيار', align: 'end', cell: ({ row }) => <Button size="sm" onClick={() => { onSelect(row); onOpenChange(false) }} disabled={row.prices.length === 0 || row.stock.item.stockStatus.toUpperCase() !== 'AVAILABLE'}>إضافة</Button> },
  ]
  return <Dialog open={open} onOpenChange={onOpenChange} size="2xl"><DialogHeader onClose={() => onOpenChange(false)}><DialogTitle>اختيار صنف للبيع</DialogTitle><DialogDescription>البحث من الكتالوج المعتمد مع عرض السعر والمخزون قبل الإضافة.</DialogDescription></DialogHeader><DialogContent><div className="flex items-center gap-2"><Input value={search} onChange={(event) => setSearch(event.target.value)} placeholder="اسم الصنف أو الباركود..." startIcon={<Search className="size-4" />} autoFocus /></div><DataTable columns={columns} data={products.data?.items ?? []} isLoading={products.isLoading} error={products.isError ? 'تعذر تحميل الأصناف.' : null} onRetry={() => void products.refetch()} emptyTitle="لا توجد أصناف مطابقة" emptyDescription="راجع الاسم أو الباركود أو تهيئة مخزون البيع." /><Pagination pageIndex={page - 1} pageSize={20} totalCount={products.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} /></DialogContent></Dialog>
}
