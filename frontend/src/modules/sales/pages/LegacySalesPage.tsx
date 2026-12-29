import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Archive, Eye } from 'lucide-react'
import { Badge, BidiText, Card, DataTable, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useLegacySales } from '../hooks/use-sales'
import type { LegacySalesSummary } from '../types/sales.types'

export function LegacySalesPage() {
  const [search, setSearch] = useState(''); const [customerSearch, setCustomerSearch] = useState(''); const [kind, setKind] = useState(''); const [from, setFrom] = useState(''); const [to, setTo] = useState(''); const [page, setPage] = useState(1)
  const query = useLegacySales({ page, pageSize: 25, search, customerSearch, kind, from, to })
  const columns: ColumnDef<LegacySalesSummary>[] = [
    { id: 'number', header: 'المستند', cell: ({ row }) => <Link className="font-mono font-bold text-primary hover:underline" to={`/sales/history/${row.id}`}>{row.sourceDocumentNumber?.trim() || (row.documentKind === 'Sale' ? 'فاتورة بيع' : 'مرتجع بيع')} · <BidiText>#{row.sourceRecordId}</BidiText></Link> },
    { id: 'date', header: 'التاريخ', cell: ({ row }) => <div>{row.displayDate ? formatFullDateTime(row.displayDate) : 'غير مسجل'}<p className="text-xs text-muted-foreground">{row.dateBasis}</p></div> },
    { id: 'customer', header: 'العميل', cell: ({ row }) => row.customerNameAr ?? 'مراجعة ربط العميل' },
    { id: 'store', header: 'المخزن', cell: ({ row }) => row.storeNameAr ?? 'مراجعة ربط المخزن' },
    { id: 'cashier', header: 'الكاشير', cell: ({ row }) => row.cashierNameAr ?? 'موظف سابق غير مربوط' },
    { id: 'lines', header: 'الأصناف', cell: ({ row }) => <span>{row.lineCount}</span> },
    { id: 'total', header: 'القيمة المسجلة', cell: ({ row }) => <BidiText>{row.displayTotal}</BidiText> },
    { id: 'kind', header: 'النوع', cell: ({ row }) => <Badge variant={row.documentKind === 'Sale' ? 'info' : 'warning'}>{row.documentKind === 'Sale' ? 'بيع تاريخي' : 'مرتجع تاريخي'}</Badge> },
    { id: 'view', header: '', align: 'end', cell: ({ row }) => <Link to={`/sales/history/${row.id}`} aria-label="عرض المستند التاريخي"><Eye className="size-4 text-primary" /></Link> },
  ]
  return <div className="space-y-5" dir="rtl"><PageHeader title="أرشيف فواتير البيع" subtitle="فواتير ومرتجعات من النظام السابق، محفوظة للرجوع والمطابقة فقط." secondaryActions={<Link className="text-sm font-semibold text-primary hover:underline" to="/sales/invoices">الفواتير الجديدة</Link>} />
    <Card className="space-y-3 p-4"><SearchField value={search} onChange={value => { setSearch(value); setPage(1) }} placeholder="ابحث برقم المصدر أو الفاتورة..." /><SearchField value={customerSearch} onChange={value => { setCustomerSearch(value); setPage(1) }} placeholder="فلترة باسم العميل..." />
      <div className="flex flex-wrap items-end gap-3"><label className="grid gap-1 text-xs">نوع المستند<select className="h-9 rounded-md border bg-background px-2 text-sm" value={kind} onChange={event => { setKind(event.target.value); setPage(1) }}><option value="">الكل</option><option value="Sale">فواتير بيع</option><option value="SalesReturn">مرتجعات بيع</option></select></label><label className="grid gap-1 text-xs">من تاريخ<input className="h-9 rounded-md border bg-background px-2 text-sm" type="date" value={from} onChange={event => { setFrom(event.target.value); setPage(1) }} /></label><label className="grid gap-1 text-xs">إلى تاريخ<input className="h-9 rounded-md border bg-background px-2 text-sm" type="date" value={to} onChange={event => { setTo(event.target.value); setPage(1) }} /></label></div>
    </Card>
    <Card className="border-sky-200 bg-sky-50 p-3 text-sm text-sky-950"><Archive className="me-2 inline size-4" />المستندات دي تاريخية للعرض والمراجعة؛ لا تخصم أو تزود المخزون ولا تنشئ تحصيلات أو مرتجعات مالية.</Card>
    <DataTable columns={columns} data={query.data?.items ?? []} isLoading={query.isLoading} error={query.isError ? 'تعذر تحميل أرشيف البيع.' : null} onRetry={() => void query.refetch()} emptyTitle="لا توجد فواتير تاريخية" emptyDescription="تظهر الفواتير بعد تحديث دليل النسخة من شاشة ترحيل البيانات." />
    <Pagination pageIndex={page - 1} pageSize={25} totalCount={query.data?.totalCount ?? 0} onPageChange={value => setPage(value + 1)} />
  </div>
}
