import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Badge, Button, Card, CardContent, CardHeader, CardTitle, DataTable, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, Input, PageHeader, Pagination, SearchField, Textarea } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import type { ColumnDef } from '@/common/types/grid.types'
import { useLegacyFinancialEvidence, useLegacyFinancialEvidenceDetail, useReviewLegacyFinancialEvidence } from '../hooks/use-cash-financial'
import type { LegacyFinancialEvidence } from '../types/cash-financial.types'
import { formatDecimalDisplay } from '@/common/utils/decimal-parser'

const sourceNames: Record<string, string> = {
  Gedo_Financial: 'حركات مالية قديمة', Gedo_customers: 'ملخص حساب عميل قديم', Gedo_Vendors: 'ملخص حساب مورد قديم',
  Account_Tree: 'دليل الحسابات القديم', Cash_depots: 'أماكن النقدية القديمة', Co_bank: 'بيانات البنوك القديمة', Tuning_accounts_reason: 'أسباب التسوية القديمة',
}
const classificationNames: Record<string, string> = {
  UnclassifiedAccountingDirection: 'اتجاه الحركة غير محسوم', PartyHistoryBalanceSemanticsUnknown: 'معنى الرصيد غير محسوم',
  AccountHierarchyCandidate: 'دليل حسابات محفوظ للمراجعة', CashLocationCandidate: 'مكان نقدية محفوظ للمراجعة',
  BankDefinitionCandidate: 'بيانات بنك محفوظة للمراجعة', ReasonLabelOnly: 'وصف سبب محفوظ',
}

export function LegacyFinancialHistoryPage() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState<string | null>(null)
  const [reviewOpen, setReviewOpen] = useState(false)
  const [reviewNote, setReviewNote] = useState('')
  const [fromDate, setFromDate] = useState('')
  const [toDate, setToDate] = useState('')
  const [searchParams] = useSearchParams()
  const customerId = searchParams.get('customerId') ?? undefined
  const supplierId = searchParams.get('supplierId') ?? undefined
  const rows = useLegacyFinancialEvidence({ search: search || undefined, customerId, supplierId, fromDate: fromDate || undefined, toDate: toDate || undefined, page, pageSize: 25 })
  const detail = useLegacyFinancialEvidenceDetail(selected)
  const review = useReviewLegacyFinancialEvidence()
  const user = useCurrentUser()
  const canReview = user.data?.permissions.includes('cash.reconcile') ?? false
  const columns: ColumnDef<LegacyFinancialEvidence>[] = [
    { id: 'source', header: 'نوع السجل', cell: ({ row }) => <div><div className="font-bold">{sourceNames[row.sourceTable] ?? row.sourceTable}</div><div className="font-mono text-xs text-muted-foreground"><bdi>{row.sourceRecordId}</bdi></div></div> },
    { id: 'date', header: 'تاريخ الإدخال بالمصدر', cell: ({ row }) => <bdi dir="ltr">{row.sourceDateText || 'غير مسجل'}</bdi> },
    { id: 'amount', header: 'القيمة المصدرية', align: 'end', cell: ({ row }) => <bdi dir="ltr">{formatDecimalDisplay(row.amountText || null)}</bdi> },
    { id: 'party', header: 'الطرف', cell: ({ row }) => row.customerNameAr ?? row.supplierNameAr ?? 'غير مربوط' },
    { id: 'status', header: 'المراجعة', cell: ({ row }) => <Badge variant={row.reviewStatus === 'ReviewedDeferred' ? 'secondary' : 'warning'}>{row.reviewStatus === 'ReviewedDeferred' ? 'مؤجل بقرار' : 'يحتاج مراجعة'}</Badge> },
    { id: 'actions', header: '', align: 'end', cell: ({ row }) => <Button type="button" variant="outline" size="sm" onClick={() => setSelected(row.id)}>التفاصيل</Button> },
  ]

  return <div className="space-y-5" dir="rtl">
    <PageHeader title="الدليل المالي التاريخي" subtitle="سجلات المصدر محفوظة للبحث والمطابقة. القيم لا تغيّر أرصدة الخزنة أو العملاء أو الموردين." status={<Badge variant="warning">دليل غير مُرحّل</Badge>} />
    <Card><CardContent className="flex flex-wrap items-end gap-3 p-4"><SearchField value={search} onChange={(value) => { setSearch(value); setPage(1) }} placeholder="ابحث برقم السجل أو المستند المرتبط..." /><label className="grid gap-1 text-xs font-semibold">من تاريخ الإدخال<Input type="date" value={fromDate} onChange={(event) => { setFromDate(event.target.value); setPage(1) }} /></label><label className="grid gap-1 text-xs font-semibold">إلى تاريخ الإدخال<Input type="date" value={toDate} onChange={(event) => { setToDate(event.target.value); setPage(1) }} /></label><span className="text-sm text-muted-foreground">{customerId ? 'كشف عميل' : supplierId ? 'كشف مورد' : 'كل الأطراف'} · {rows.data?.totalCount ?? 0} سجل</span></CardContent></Card>
    <Card><CardContent className="p-0"><DataTable columns={columns} data={rows.data?.items ?? []} isLoading={rows.isLoading} error={rows.isError ? 'تعذر تحميل الدليل المالي.' : null} onRetry={() => void rows.refetch()} emptyTitle="مفيش سجلات مالية مطابقة" emptyDescription="بعد فحص النسخة وترحيل دليل المصدر، هتظهر السجلات هنا للمراجعة." /></CardContent></Card>
    <Pagination pageIndex={page - 1} pageSize={25} totalCount={rows.data?.totalCount ?? 0} onPageChange={(index) => setPage(index + 1)} />
    {selected && <Card><CardHeader className="flex flex-row items-center justify-between"><div><CardTitle>تفاصيل السجل التاريخي</CardTitle><p className="mt-1 text-sm text-muted-foreground">{detail.data ? sourceNames[detail.data.sourceTable] ?? detail.data.sourceTable : 'جاري تحميل التفاصيل...'}</p></div><Button variant="outline" onClick={() => setSelected(null)}>إغلاق</Button></CardHeader><CardContent className="space-y-4">
      {detail.isError && <p role="alert" className="text-sm text-destructive">تعذر تحميل التفاصيل.</p>}
      {detail.data && <>
        <div className="flex flex-wrap gap-2"><Badge variant="warning">{classificationNames[detail.data.classificationStatus] ?? detail.data.classificationStatus}</Badge><Badge variant={detail.data.reviewStatus === 'ReviewedDeferred' ? 'secondary' : 'warning'}>{detail.data.reviewStatus === 'ReviewedDeferred' ? 'مؤجل بقرار' : 'يحتاج مراجعة'}</Badge></div>
        {detail.data.reviewNote && <p className="rounded-lg bg-muted p-3 text-sm">سبب التأجيل: {detail.data.reviewNote}</p>}
        {detail.data.reviewStatus === 'NeedsReview' && canReview && <Button type="button" variant="outline" onClick={() => { setReviewNote(''); setReviewOpen(true) }}>تأجيل مع توضيح السبب</Button>}
        <dl className="grid gap-2 sm:grid-cols-2">{Object.entries(detail.data.sourceFields).map(([key, value]) => <div key={key} className="rounded-lg border p-3"><dt className="text-xs text-muted-foreground"><bdi>{key}</bdi></dt><dd className="mt-1 break-all text-sm"><bdi dir="auto">{value ?? 'غير مسجل'}</bdi></dd></div>)}</dl>
        <section><h3 className="mb-2 font-bold">روابط السجلات والمستندات</h3>{detail.data.relationships.length ? <ul className="space-y-2">{detail.data.relationships.map((link, index) => <li key={`${link.relatedSourceTable}-${link.relatedSourceRecordId}-${index}`} className="rounded-lg border p-3 text-sm"><bdi>{link.relatedSourceTable} · {link.relatedSourceRecordId}</bdi><span className="mx-2 text-muted-foreground">{link.resolutionStatus === 'Matched' ? 'مرتبط' : 'غير مربوط'}</span><span className="text-xs text-muted-foreground">حقل المصدر: <bdi>{link.referenceField}</bdi></span>{link.targetDocumentId && ['Sales_header', 'Back_sales_header'].includes(link.relatedSourceTable) && <Link className="ms-3 font-semibold text-primary underline-offset-4 hover:underline" to={`/sales/history/${link.targetDocumentId}`}>فتح فاتورة البيع التاريخية</Link>}</li>)}</ul> : <p className="text-sm text-muted-foreground">مفيش روابط للمستندات.</p>}</section>
      </>}
    </CardContent></Card>}
    <Dialog open={reviewOpen} onOpenChange={setReviewOpen} size="md">
      <DialogHeader><DialogTitle>تأجيل السجل للمراجعة</DialogTitle><DialogDescription>ده بيسجل قرار المراجعة وسببه فقط؛ مش هيعتمد رصيد أو ينشئ حركة مالية.</DialogDescription></DialogHeader>
      <DialogContent><label className="grid gap-2 text-sm font-medium">سبب التأجيل<Textarea value={reviewNote} onChange={(event) => setReviewNote(event.target.value)} rows={4} maxLength={500} placeholder="اكتب سبب عدم حسم اتجاه الحركة أو الرصيد..." /></label>{review.isError && <p role="alert" className="text-sm text-destructive">تعذر حفظ قرار المراجعة.</p>}</DialogContent>
      <DialogFooter showCancel onCancel={() => setReviewOpen(false)}><Button type="button" disabled={!selected || reviewNote.trim().length < 8 || review.isPending} onClick={() => { if (selected) review.mutate({ id: selected, reviewNote: reviewNote.trim() }, { onSuccess: () => setReviewOpen(false) }) }}>{review.isPending ? 'جاري الحفظ...' : 'حفظ قرار التأجيل'}</Button></DialogFooter>
    </Dialog>
  </div>
}
