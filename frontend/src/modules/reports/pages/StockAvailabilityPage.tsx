import { useState } from 'react'
import { AlertTriangle, CheckCircle2, CircleMinus } from 'lucide-react'
import { Button, Card, CardContent, DataTable, ExpiryBadge, Pagination, PackQuantityDisplay, BidiText } from '@/common/components'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useReportStores, useStockAvailability } from '../hooks/use-reports'
import type { StockAvailabilityRow } from '../types/reports.types'
import { ExportButton, ReportWorkspace, saveDownload, useReportSearch } from '../components/ReportWorkspace'
import { formatExactQuantity } from '../utils/exact-quantity-display'

const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
function ExactQuantity({ row }: { row: StockAvailabilityRow }) {
  if (row.quantityText == null) return <span className="text-muted-foreground">الرصيد غير معتمد</span>
  if (row.exactNumerator && row.exactDenominator) {
    const exact = `${row.exactNumerator}/${row.exactDenominator}`
    const readable = formatExactQuantity(row.exactNumerator, row.exactDenominator)
    return <span title={`الكمية الدقيقة: ${exact}`} className="font-mono text-xs tabular-nums" dir="ltr"><BidiText>{readable ?? exact}</BidiText> <span dir="rtl" className="font-sans">{row.unitNameAr}</span></span>
  }
  return <PackQuantityDisplay quantity={row.quantityText} unitLabel={row.unitNameAr}/>
}

export function StockAvailabilityPage() {
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25, sortBy: 'product', sortDirection: 'asc' })
  const [search, setSearch] = useState('')
  const [exportError, setExportError] = useState('')
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const stores = useReportStores()
  const request = { ...filters, search: deferredSearch }
  const report = useStockAvailability(request)
  const data = report.data
  const columns: ColumnDef<StockAvailabilityRow>[] = [
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', sortable: true, width: 'minmax(220px, 2fr)', className: 'max-w-[360px] whitespace-normal leading-5' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '140px' },
    { id: 'quantity', header: 'الرصيد ووحدته', sortable: true, align: 'end', width: '180px', cell: ({ row }) => <ExactQuantity row={row}/> },
    { id: 'expiry', header: 'الصلاحية', sortable: true, width: '135px', cell: ({ row }) => row.expiryDate ? <ExpiryBadge expiryDate={row.expiryDate}/> : <span className="text-muted-foreground">غير محددة</span> },
    { id: 'batchStatus', header: 'بيانات التشغيلة', width: '130px', cell: ({ row }) => row.batchStatus === 'Verified' ? 'محددة' : row.batchStatus === 'ExpiryOnly' ? 'الصلاحية فقط' : 'غير محددة' },
    { id: 'stockStatus', header: 'حالة الرصيد', width: '145px', cell: ({ row }) => <span className="inline-flex items-center gap-1.5 text-xs">{row.stockStatus === 'Available' ? <CheckCircle2 className="size-3.5 text-success"/> : row.stockStatus === 'EstablishedZero' ? <CircleMinus className="size-3.5 text-muted-foreground"/> : <AlertTriangle className="size-3.5 text-warning-foreground"/>}{row.stockStatus === 'Available' ? 'متاح' : row.stockStatus === 'EstablishedZero' ? 'مثبت بصفر' : 'غير معتمد'}</span> },
  ]
  const columnOptions = [{ id: 'product', label: 'الصنف' }, { id: 'store', label: 'المخزن' }, { id: 'quantity', label: 'الرصيد ووحدته' }, { id: 'expiry', label: 'الصلاحية' }, { id: 'batch', label: 'بيانات التشغيلة' }, { id: 'status', label: 'حالة الرصيد' }]
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id === 'batchStatus' ? 'batch' : column.id === 'stockStatus' ? 'status' : column.id))
  const sortState: SortState = { columnId: filters.sortBy ?? 'product', direction: filters.sortDirection ?? 'asc' }
  const onExport = async () => { try { const file = await reportsApi.exportStock(request); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('تعذر التصدير. لو النتائج أكتر من 10,000 سجل، ضيّق البحث أو الفلاتر.') } }
  const onExportExcel = async () => { try { const file = await reportsApi.exportStockExcel(request); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('تعذر إنشاء ملف Excel. لو النتائج أكتر من 10,000 سجل، ضيّق البحث أو الفلاتر.') } }
  const expiryPreset = (days: number) => {
    if (!pharmacyTime.data?.businessDate) return
    const today = new Date(`${pharmacyTime.data.businessDate}T00:00:00Z`)
    today.setUTCDate(today.getUTCDate() + days)
    setFilters(value => ({ ...value, expiringAfter: pharmacyTime.data.businessDate, expiringBefore: today.toISOString().slice(0,10), page: 1 }))
  }
  return <ReportWorkspace reportId="inventory.availability" title="الأرصدة والصلاحية" purpose="كل رصيد معروض بوحدته وهوية المخزون المسجلة؛ لا نجمع وحدات مختلفة في رقم واحد." filters={filters} onFiltersChange={setFilters} search={search} onSearchChange={setSearch} columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns} showPeriod={false} actions={<div className="flex gap-2"><ExportButton onClick={() => void onExportExcel()} label="Excel"/><ExportButton onClick={() => void onExport()}/></div>}>
    {exportError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{exportError}</p>}
    <div className="flex flex-wrap gap-2 print:hidden" aria-label="فلاتر الأرصدة"><label className="flex h-9 items-center gap-2 rounded-md border border-input bg-card px-3 text-xs"><span>المخزن</span><select aria-label="المخزن" className="max-w-52 bg-transparent text-sm text-foreground" value={filters.storeId ?? ''} onChange={event => setFilters(value => ({ ...value, storeId: event.target.value || undefined, page: 1 }))}><option value="">كل المخازن</option>{(stores.data ?? []).map(store => <option key={store.id} value={store.id}>{store.nameAr}{store.isPrimary ? ' · الرئيسي' : ''}</option>)}</select></label><label className="flex h-9 items-center gap-2 rounded-md border border-input bg-card px-3 text-xs"><span>حالة الرصيد</span><select aria-label="حالة الرصيد" className="bg-transparent text-sm text-foreground" value={filters.status ?? ''} onChange={event => setFilters(value => ({ ...value, status: event.target.value || undefined, page: 1 }))}><option value="">كل الحالات</option><option value="Available">متاح</option><option value="EstablishedZero">مثبت بصفر</option><option value="NotEstablished">غير معتمد</option></select></label><div className="flex items-center gap-1" role="group" aria-label="الصلاحية خلال"><span className="px-1 text-xs text-muted-foreground">الصلاحية خلال</span>{[30,60,90,180].map(days => <Button key={days} size="sm" variant="outline" className="h-8 px-2 text-xs" aria-pressed={Boolean(filters.expiringBefore)} onClick={() => expiryPreset(days)}>{days} يوم</Button>)}{filters.expiringBefore && <Button size="sm" variant="ghost" className="h-8 px-2 text-xs" onClick={() => setFilters(value => ({ ...value, expiringAfter: undefined, expiringBefore: undefined, page: 1 }))}>مسح</Button>}</div></div>
    <div className="grid gap-3 sm:grid-cols-3"><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">نتائج مطابقة</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? number(data.totalCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">أرصدة متاحة ضمن الفلاتر</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? number(data.availableCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">أرصدة مثبتة بصفر</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? number(data.establishedZeroCount) : '—'}</p></CardContent></Card></div>
    <Card><CardContent className="space-y-3 p-0"><div className="flex items-center justify-between px-4 pt-4"><div><h2 className="text-sm font-bold">حالة كل صنف في المخزن</h2><p className="mt-1 text-xs text-muted-foreground">المجموع على مستوى التقرير هو عدد سجلات المخزون فقط؛ الكميات تظل منفصلة حسب الوحدة.</p></div>{report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث…</span>}</div><div className="hidden sm:block"><DataTable columns={displayedColumns} data={data?.items ?? []} isLoading={report.isLoading} error={null} sort={sortState} onSortChange={sort => setFilters(value => ({ ...value, sortBy: sort.columnId, sortDirection: sort.direction, page: 1 }))} getRowId={row => `${row.productId}:${row.storeId}:${row.unitId}:${row.expiryDate ?? 'none'}`} emptyTitle="مفيش أرصدة مطابقة" emptyDescription="جرّب تعديل البحث أو فلاتر المخزن والصلاحية."/></div><div className="space-y-2 px-3 sm:hidden">{report.isLoading ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">جاري تحميل الأرصدة…</p> : data?.items.length ? data.items.map(row => <article key={`${row.productId}:${row.storeId}:${row.unitId}:${row.expiryDate ?? 'none'}`} className="space-y-2 rounded-md border border-border p-3"><p className="text-sm font-semibold leading-5">{row.productNameAr}</p><p className="text-xs text-muted-foreground">{row.storeNameAr} · {row.unitNameAr}</p><div className="flex flex-wrap items-center justify-between gap-2"><span className="text-sm font-semibold"><ExactQuantity row={row}/></span>{row.expiryDate ? <ExpiryBadge expiryDate={row.expiryDate}/> : <span className="text-xs text-muted-foreground">صلاحية غير محددة</span>}</div><p className="text-xs text-muted-foreground">حالة الرصيد: {row.stockStatus === 'Available' ? 'متاح' : row.stockStatus === 'EstablishedZero' ? 'مثبت بصفر' : 'غير معتمد'} · {row.batchStatus === 'Verified' ? 'بيانات التشغيلة محددة' : row.batchStatus === 'ExpiryOnly' ? 'الصلاحية فقط' : 'بيانات التشغيلة غير محددة'}</p></article>) : <p className="py-8 text-center text-sm text-muted-foreground">مفيش أرصدة مطابقة. جرّب تعديل البحث أو الفلاتر.</p>}</div><Pagination pageIndex={(data?.page ?? 1)-1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={data?.totalCount ?? 0} onPageChange={page => setFilters(value => ({ ...value, page: page+1 }))} onPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))}/></CardContent></Card>
  </ReportWorkspace>
}
