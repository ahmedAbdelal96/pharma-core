import { formatFullDateTime } from '@/common/utils/date-formatter'
import { Link, useParams } from 'react-router-dom'
import { ArrowRight, Archive } from 'lucide-react'
import { Badge, BidiText, Card, CardContent, CardHeader, CardTitle, DataTable, ErrorState, PageHeader } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useLegacySale } from '../hooks/use-sales'
import type { LegacySalesLine } from '../types/sales.types'

const labels: Record<string, string> = {
  bill_number: 'رقم الفاتورة بالمصدر', bill_date: 'تاريخ الفاتورة بالمصدر', insert_date: 'وقت التسجيل بالمصدر',
  customer_id: 'كود العميل بالمصدر', cashier_id: 'كود الكاشير بالمصدر', insert_uid: 'كود مسجل الفاتورة بالمصدر', store_id: 'كود المخزن بالمصدر',
  class: 'تصنيف الفاتورة بالمصدر', sale_class: 'نوع البيع بالمصدر', back: 'علامة المرتجع بالمصدر', gf_id: 'مرجع مالي بالمصدر',
  total_bill: 'إجمالي الفاتورة المسجل', total_bill_net: 'صافي الفاتورة المسجل', bill_cash: 'قيمة نقدية مسجلة', money_change: 'قيمة تغيير مسجلة',
  network_money: 'قيمة شبكة مسجلة', notes: 'ملاحظات المصدر', amount: 'الكمية بالمصدر', back_amount: 'كمية المرتجع بالمصدر',
  sale_unit: 'كود وحدة البيع', back_unit: 'كود وحدة المرتجع', sale_unit_change: 'معامل التحويل المسجل', back_unit_change: 'معامل التحويل المسجل بالمرتجع',
  sell_price: 'سعر البيع المسجل', total_sell: 'إجمالي السطر المسجل', disc_money: 'خصم مسجل', exp_date: 'الصلاحية المسجلة',
  sales_id: 'رقم البيع الأصلي بالمصدر', details_id: 'رقم السطر الأصلي بالمصدر', product_id: 'كود الصنف بالمصدر', back_sales_id: 'كود المرتجع بالمصدر',
}
const reasonLabels: Record<string, string> = { HistoricalUnitAndConversionEvidenceOnly: 'الوحدة ومعامل التحويل محفوظان كدليل، ولم يُعاد احتسابهما.', UnmappedCustomer: 'العميل غير مربوط بعميل مسجل.', UnmappedStore: 'المخزن غير مربوط.', CashierAttributionUnmapped: 'تعذر ربط الكاشير بحساب موظف حالي؛ كوده محفوظ.', InsertActorAttributionUnmapped: 'تعذر ربط مسجل الفاتورة بحساب موظف حالي؛ كوده محفوظ.', UnmappedProduct: 'الصنف غير مربوط بكتالوج PharmaCore.', OriginalSaleLineNotFound: 'السطر الأصلي غير موجود بالمفتاح المركب.', RepeatedOriginalSaleLineReference: 'يوجد أكثر من سطر مرتجع على نفس سطر البيع الأصلي؛ كل سطر محفوظ مستقلًا.' }
function Evidence({ values }: { values: Readonly<Record<string, string | null>> }) { return <dl className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">{Object.entries(values).filter(([, value]) => value !== null && value !== '').map(([key, value]) => <div key={key} className="rounded border bg-slate-50 p-2"><dt className="text-xs text-muted-foreground">{labels[key] ?? 'بيان تاريخي بالمصدر'}</dt><dd className="mt-1 break-words text-sm"><BidiText>{value}</BidiText></dd></div>)}</dl> }

export function LegacySaleDetailPage() {
  const { saleId } = useParams(); const query = useLegacySale(saleId); const doc = query.data
  if (query.isLoading) return <div className="p-8 text-sm">جاري تحميل المستند التاريخي...</div>
  if (query.isError || !doc) return <ErrorState title="تعذر تحميل المستند" message="المستند التاريخي غير موجود أو لا تملك صلاحية عرضه." onRetry={() => void query.refetch()} />
  const columns: ColumnDef<LegacySalesLine>[] = [
    { id: 'product', header: 'الصنف', cell: ({ row }) => <div className="font-semibold">{row.productNameAr ?? 'صنف غير مربوط'}<p className="text-xs text-muted-foreground">كود المصدر: <BidiText>{row.productCode ?? 'غير مسجل'}</BidiText></p></div> },
    { id: 'quantity', header: 'الكمية ووحدة المصدر', cell: ({ row }) => <><BidiText>{row.quantity ?? 'غير مسجل'}</BidiText> <BidiText>{row.unit ?? ''}</BidiText></> },
    { id: 'price', header: 'سعر وإجمالي مسجل', cell: ({ row }) => <div><BidiText>{row.unitPrice ?? '—'}</BidiText><p><BidiText>{row.lineTotal ?? '—'}</BidiText></p></div> },
    { id: 'expiry', header: 'الصلاحية المسجلة', cell: ({ row }) => <BidiText>{row.expiry ?? 'غير مسجلة'}</BidiText> },
    { id: 'original', header: 'فاتورة البيع الأصلية', cell: ({ row }) => row.originalSaleDocumentId ? <Link className="text-primary underline" to={`/sales/history/${row.originalSaleDocumentId}`}>فتح الفاتورة الأصلية <BidiText>#{row.originalSaleSourceId}</BidiText></Link> : <BidiText>{row.originalSaleSourceId ? `مرجع المصدر ${row.originalSaleSourceId} / ${row.sourceRecordId}` : '—'}</BidiText> },
  ]
  return <div className="space-y-5" dir="rtl"><Link className="text-xs text-muted-foreground hover:text-primary" to="/sales/history"><ArrowRight className="me-1 inline size-3.5" />العودة لأرشيف البيع</Link><PageHeader title={doc.documentKind === 'Sale' ? 'فاتورة بيع تاريخية' : 'مرتجع بيع تاريخي'} subtitle={`${doc.sourceDocumentNumber?.trim() || 'بدون رقم فاتورة بالمصدر'} · مرجع المصدر ${doc.sourceRecordId}`} />
    <Card className="border-sky-200 bg-sky-50 p-3 text-sm text-sky-950"><Archive className="me-2 inline size-4" />سجل تاريخي للقراءة فقط. لا ينشئ حركة مخزون أو تحصيل أو رد مالي. <Badge variant="warning">غير مرحّل</Badge></Card>
    <Card><CardHeader><CardTitle>بيانات المستند</CardTitle></CardHeader><CardContent className="space-y-4"><div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4"><p>التاريخ: {doc.displayDate ? formatFullDateTime(doc.displayDate) : 'غير مسجل'} <span className="block text-xs text-muted-foreground">{doc.dateBasis}</span></p><p>العميل: {doc.customerNameAr ?? 'غير مربوط'}</p><p>المخزن: {doc.storeNameAr ?? 'غير مربوط'}</p><p>الإجمالي المسجل: <BidiText>{doc.displayTotal}</BidiText></p><p>الكاشير: {doc.cashierNameAr ?? 'المعرف محفوظ: ' + (doc.evidence.cashier_id ?? 'غير مسجل')}</p><p>مسجل الفاتورة: {doc.insertActorNameAr ?? 'المعرف محفوظ: ' + (doc.evidence.insert_uid ?? 'غير مسجل')}</p></div>{doc.originalSaleDocumentId && <Link className="text-primary underline" to={`/sales/history/${doc.originalSaleDocumentId}`}>عرض فاتورة البيع الأصلية</Link>}{doc.reviewReasons.length > 0 && <ul className="list-inside list-disc text-sm text-amber-800">{doc.reviewReasons.map(reason => <li key={reason}>{reasonLabels[reason] ?? reason}</li>)}</ul>}</CardContent></Card>
    <Card><CardHeader><CardTitle>الأصناف</CardTitle></CardHeader><CardContent><DataTable columns={columns} data={doc.lines} /></CardContent></Card>
    {doc.lines.some(line => line.reviewReasons.length > 0) && <Card><CardHeader><CardTitle>تفاصيل الكمية والسعر كما وردت</CardTitle></CardHeader><CardContent className="space-y-4">{doc.lines.map(line => <section key={line.sourceRecordId}><h3 className="mb-2 text-sm font-semibold">سطر <BidiText>{line.sourceRecordId}</BidiText></h3><Evidence values={line.evidence} /><p className="mt-2 text-xs text-amber-800">{line.reviewReasons.map(reason => reasonLabels[reason] ?? reason).join(' · ')}</p></section>)}</CardContent></Card>}
    <Card><CardHeader><CardTitle>بيانات المصدر والمطابقة</CardTitle></CardHeader><CardContent><Evidence values={doc.evidence} /></CardContent></Card>
  </div>
}
