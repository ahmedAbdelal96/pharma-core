import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, DataTable, EmptyState, ErrorState, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useProduct360 } from '../hooks/use-reports'
import type { Product360SalesUnit, Product360StockRow } from '../types/products-r12.types'
import { ReportWorkspace, saveDownload } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9GeneratedAt, r9Money, r9Number, useR9Filters } from '../components/SalesR9Shared'
import { R11PartyFilters } from '../components/SuppliersR11Shared'
import { R12Chips, R12ProductPicker, R12Section, r12Masked, r12Qty, r12Unknown } from '../components/ProductsR12Shared'
import { parseReportCsv } from '../utils/parse-report-csv'

type PrintRow = { section: string; item: string; value: string; detail: string }

export function Product360Page() {
  const { filters, replaceFilters, update } = useR9Filters({})
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<PrintRow[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? shift(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
  }
  const report = useProduct360(request, Boolean(request.productId && request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const download = async (run: () => Promise<{ blob: Blob; filename: string }>) => {
    setBusy(true); setError('')
    try { const file = await run(); saveDownload(file.blob, file.filename) }
    catch { setError('تعذر تجهيز الملف. راجع الفترة والصلاحيات وحد 10,000 سجل ثم حاول تاني.') }
    finally { setBusy(false) }
  }
  const print = async () => {
    // Print the exact full rows of the backend export, never a rebuilt subset.
    setBusy(true); setError('')
    try {
      const file = await reportsApi.exportProduct360(request)
      const rows = parseReportCsv(await file.blob.text()).slice(1)
      setPrintRows(rows.map(row => ({
        section: row[0] ?? '', item: row[1] ?? '', value: row[2] ?? '', detail: row[3] ?? '',
      })))
      window.setTimeout(() => window.print(), 80)
    } catch { setError('تعذر تجهيز الطباعة كاملة. استخدم التصدير.') }
    finally { setBusy(false) }
  }

  const stockColumns: ColumnDef<Product360StockRow>[] = [
    { id: 'store', header: 'المخزن', width: '130px', cell: ({ row }) => row.storeNameAr },
    { id: 'unit', header: 'الوحدة', width: '100px', cell: ({ row }) => row.unitNameAr },
    { id: 'quantity', header: 'الرصيد الفعلي', align: 'end', width: '110px',
      cell: ({ row }) => row.quantityText == null ? r12Unknown : <BidiText>{row.quantityText}</BidiText> },
    { id: 'sellable', header: 'قابل للبيع', width: '170px', cell: ({ row }) =>
      row.sellable ? 'نعم' : `لا — ${row.nonSellableReasonAr ?? row.stockStatusLabelAr}` },
    { id: 'expiry', header: 'الصلاحية', width: '190px', cell: ({ row }) =>
      `${row.expiryDate ?? 'غير مثبتة'} · ${row.expiryBucketLabelAr}` },
    { id: 'batch', header: 'التشغيلة', width: '130px',
      cell: ({ row }) => row.batchReference ? <BidiText>{row.batchReference}</BidiText> : 'غير مسجلة' },
    { id: 'supplier', header: 'كود المورد (آخر استلام)', width: '170px', cell: ({ row }) =>
      data?.includeSupplier
        ? (row.supplierCode ? `${row.supplierCode}${row.supplierNameAr ? ` · ${row.supplierNameAr}` : ''}` : 'غير معروف')
        : r12Masked },
    { id: 'cost', header: 'قيمة تكلفة معروفة', align: 'end', width: '150px', cell: ({ row }) =>
      data?.includeCost
        ? (row.knownCostValueText == null ? r12Unknown : r9Money(row.knownCostValueText))
        : r12Masked },
  ]
  const salesColumns: ColumnDef<Product360SalesUnit>[] = [
    { id: 'unit', header: 'الوحدة', width: '110px', cell: ({ row }) => row.unitNameAr },
    { id: 'quantity', header: 'كمية مباعة', align: 'end', width: '110px',
      cell: ({ row }) => <BidiText>{row.quantityText}</BidiText> },
    { id: 'gross', header: 'قبل الخصم', align: 'end', width: '110px', cell: ({ row }) => r9Money(row.grossText) },
    { id: 'discount', header: 'الخصم', align: 'end', width: '100px', cell: ({ row }) => r9Money(row.discountText) },
    { id: 'net', header: 'بعد الخصم قبل المرتجعات', align: 'end', width: '160px', cell: ({ row }) => r9Money(row.netText) },
    { id: 'returns', header: 'مرتجعات تجارية معروفة', align: 'end', width: '160px',
      cell: ({ row }) => <>{r9Money(row.returnCommercialKnownText)}
        {row.returnUnknownLines > 0 && <span className="text-muted-foreground"> + {r9Number(row.returnUnknownLines)} سطر غير محسوم</span>}</> },
    { id: 'netAfter', header: 'صافي بعد مرتجعات الفترة المعروفة', align: 'end', width: '190px',
      cell: ({ row }) => r9Money(row.netAfterReturnsKnownText) },
    { id: 'profit', header: 'ربح معروف (تغطية التكلفة)', align: 'end', width: '190px', cell: ({ row }) =>
      data?.includeCost
        ? (row.knownProfitText == null ? r12Unknown
          : <>{r9Money(row.knownProfitText)} <span className="text-muted-foreground">({row.profitCoveragePercentText ?? '—'}%)</span></>)
        : r12Masked },
  ]
  const columnOptions = [
    { id: 'section', label: 'القسم' }, { id: 'item', label: 'البند' },
    { id: 'value', label: 'القيمة' }, { id: 'detail', label: 'تفاصيل / أساس الرقم' },
  ]
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const printColumns: ColumnDef<PrintRow>[] = columnOptions
    .filter(column => selectedColumns.includes(column.id))
    .map(column => ({
      id: column.id, header: column.label,
      cell: ({ row }) => row[column.id as keyof PrintRow],
    }))

  return <ReportWorkspace reportId="products.360" title="ملف الصنف 360"
    purpose="كل حاجة عن صنف واحد في مكان واحد وبنفس أرقام تقاريرها: هوية وعبوة وأسعار ومخزون وصلاحية ومبيعات وربح ومشتريات وشروط موردين ونواقص وحركات وجرد وبدائل موثقة وليبل وتدقيق. امسح باركود في أي وقت يفتح الصنف."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport && data ? <ReportOutputMenu sensitive
      onCsv={() => void download(() => reportsApi.exportProduct360(request))}
      onExcel={() => void download(() => reportsApi.exportProduct360Excel(request))}
      onPdf={() => void download(() => reportsApi.exportProduct360Pdf(request))}
      onPrint={() => void print()} disabled={busy} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R12ProductPicker idPrefix="product-360" filters={filters} update={update} required />
      <R11PartyFilters idPrefix="product-360" filters={filters} update={update}
        canViewSuppliers={false} canViewEmployees={false} showSupplier={false} />
    </div>}
    printDocument={printRows && data ? <ReportPrintDocument title={`ملف الصنف 360 — ${data.nameAr}`}
      period={`${data.from} — ${data.to} (${data.timeZoneId})`}
      filters={`كود الصنف: ${data.itemCode ?? 'غير مسجل'} (الكود مش الباركود)`}
      generatedAt={r9GeneratedAt(tz)}
      note="الوحدات لا تُجمع، وغير المحسوم لا يظهر صفرًا، والمحجوب بالصلاحية مكتوب صراحة."
      columns={printColumns} rows={printRows} /> : null}>
    {error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{error}</p>}
    {!request.productId
      ? <EmptyState title="اختار صنف أو امسح باركود" description="ابحث بالاسم أو كود الصنف أو الباركود، أو امسح العلبة على طول من غير ما تدوس في أي مكان." />
      : report.isError
        ? <ErrorState title="تعذر تحميل ملف الصنف" message="راجع الصنف والفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
        : data ? <>
          <R9Kpis items={[
            { label: 'الصنف', value: data.nameAr, hint: `${data.nameEn ?? 'بدون اسم إنجليزي'} · ${data.lifecycleLabelAr}` },
            { label: 'كود الصنف (مش الباركود)', value: data.itemCode ?? (data.itemCodeAmbiguous ? 'ملتبس' : 'غير مسجل'),
              hint: data.identifiers.filter(x => x.kind === 'PrintBarcode').map(x => `باركود ${x.value}`).join(' · ') || 'بدون باركود مسجل' },
            { label: 'القابل للبيع الآن', value: r12Qty(data.stockTotals.sellableQuantities),
              hint: `الفعلي: ${r12Qty(data.stockTotals.physicalQuantities)} · الوحدات لا تُجمع` },
            { label: 'مبيعات الفترة بعد الخصم قبل المرتجعات', value: r9Money(data.salesTotals.netText),
              hint: `صافي بعد مرتجعات الفترة المعروفة: ${data.salesTotals.netAfterReturnsKnownText} ج.م` },
          ]} />

          <R12Section title="الهوية والعبوة والأسعار الحالية"
            hint={`${data.packagingStatusLabelAr ?? ''}${data.packagingVersionNumber ? ` · إصدار ${r9Number(data.packagingVersionNumber)}` : ''} · ${data.isExpiryTracked ? 'يتابع الصلاحية' : 'لا يتابع الصلاحية'}`}>
            <R12Chips items={[
              ...data.identifiers.map(x => `${x.kindLabelAr}: ${x.value} (${x.reviewState})`),
              ...data.packagingLevels.map(x =>
                `${x.unitNameAr}: ${x.unitsPerReferenceUnitText} في الوحدة الكاملة${x.sellable ? ' · يتباع' : ''}${x.purchasable ? ' · يتشري' : ''}`),
            ]} />
            <R12Chips items={data.currentPrices.map(price =>
              <span key={price.priceId}>
                {price.unitNameAr}: {price.priceText} ج.م · {price.priceKindLabelAr}
                {price.exactPriceText && price.priceKind === 'Derived'
                  ? ` · الدقيق ${price.exactPriceText} · الدفع ${price.payableExamplesText}` : ''}
                {price.warningAr ? <span className="font-semibold text-destructive"> · {price.warningAr}</span> : null}
              </span>)} />
            {data.currentPrices.length === 0 &&
              <p className="text-xs font-semibold text-destructive">بدون سعر جمهور ساري — البيع هيقف أو يحتاج سعر يدوي.</p>}
          </R12Section>

          <Card><CardContent className="space-y-3 p-0">
            <div className="px-4 pt-4">
              <h2 className="text-sm font-bold">المخزون والصلاحية الآن</h2>
              <p className="mt-1 text-xs text-muted-foreground">
                منتهية {r9Number(data.stockTotals.expiredCount)} · قربت تنتهي خلال {r9Number(data.expiryHorizonDays)} يوم {r9Number(data.stockTotals.nearExpiryCount)} ·
                بدون تاريخ مثبت {r9Number(data.stockTotals.unknownExpiryCount)} · سارية {r9Number(data.stockTotals.validCount)}
                (نفس نطاق تقرير الصلاحية) · قيمة تكلفة معروفة فعلي/قابل للبيع:{' '}
                {data.includeCost
                  ? `${data.stockTotals.knownPhysicalValueText ?? r12Unknown} / ${data.stockTotals.knownSellableValueText ?? r12Unknown} ج.م`
                  : r12Masked}
              </p>
            </div>
            {data.stock.length
              ? <DataTable columns={stockColumns} data={data.stock} isLoading={false} error={null}
                  getRowId={row => row.stockIdentityId} emptyTitle="مفيش أرصدة" />
              : <EmptyState title="مفيش أرصدة مسجلة للصنف" description="لسه ما اتثبتش له رصيد في أي مخزن." />}
          </CardContent></Card>

          <Card><CardContent className="space-y-3 p-0">
            <div className="px-4 pt-4">
              <h2 className="text-sm font-bold">مبيعات ومرتجعات وربح الفترة — كل وحدة لوحدها</h2>
              <p className="mt-1 text-xs text-muted-foreground">
                فواتير بيع مرحلة بتوقيت الصيدلية. الربح المعروف على سطور تكلفتها موثقة بس،
                والتغطية هي نسبة قيمة السطور دي من مبيعات الفترة.
                {data.salesTotals.lastSaleAtUtc
                  ? ` آخر بيع: ${r9DateTime(data.salesTotals.lastSaleAtUtc, tz)}.` : ''}
              </p>
            </div>
            {data.salesByUnit.length
              ? <DataTable columns={salesColumns} data={data.salesByUnit} isLoading={false} error={null}
                  getRowId={row => row.unitId} emptyTitle="مفيش مبيعات في الفترة" />
              : <EmptyState title="مفيش مبيعات أو مرتجعات في الفترة" description="غيّر الفترة من فوق." />}
          </CardContent></Card>

          <R12Section title="مشتريات الفترة وشروط الموردين"
            hint="نفس أرقام تحليل المشتريات ومقارنة أسعار الموردين (R11) — صافي تكلفة سطور الصنف الموزعة، والتكلفة الفعلية شاملة البونص والمصاريف.">
            {data.purchases
              ? <R12Chips items={[
                  ...data.purchases.items.map(row =>
                    `${row.labelAr}: ${row.valueText ?? r12Masked} ج.م · استلامات ${r9Number(row.receiptCount)}`),
                  <Link key="purchases-link" className="font-semibold text-primary hover:underline"
                    to={`/reports/purchases-analysis?productId=${data.productId}&from=${data.from}&to=${data.to}`}>
                    افتح تحليل المشتريات <ArrowUpRight className="inline size-3.5" /></Link>,
                  <Link key="terms-link" className="font-semibold text-primary hover:underline"
                    to={`/reports/price-comparison?productId=${data.productId}&from=${data.from}&to=${data.to}`}>
                    تاريخ شروط الموردين لكل وحدة <ArrowUpRight className="inline size-3.5" /></Link>,
                ]} />
              : <p className="text-xs text-muted-foreground">{r12Masked} — يحتاج صلاحية عرض المشتريات.</p>}
            {data.supplierTermsHistory && data.supplierTermsHistory.items.length > 0 &&
              <R12Chips items={data.supplierTermsHistory.items.slice(0, 10).map(row =>
                `${row.supplierNameAr} · ${row.unitNameAr} · تكلفة فعلية ${row.effectiveUnitCostText ?? r12Masked} ج.م · فاتورة ${row.invoiceNumber} (${row.invoiceDate})${row.isLastForGroup ? ' · آخر سعر' : ''}${row.isBestForGroup ? ' · أحسن تكلفة' : ''}`)} />}
            {data.supplierLastTerms.length > 0 &&
              <R12Chips items={data.supplierLastTerms.map(term =>
                `آخر شروط عند ${term.supplierNameAr ?? r12Masked} (كود ${term.supplierCode ?? 'غير معروف'}): جمهور ${term.lastPublicPriceText ?? r12Masked} · خصم ${term.lastDiscountPercentText ?? r12Masked}% · شراء ${term.lastBuyPriceText ?? r12Masked}`)} />}
          </R12Section>

          <R12Section title="النواقص والطلبيات المفتوحة والحركات والجرد">
            <R12Chips items={[
              ...data.shortages.map(x =>
                `ناقص ${x.requestedText} ${x.unitNameAr} في ${x.storeNameAr} · ${x.statusLabelAr}`),
              ...data.onOrder.map(x =>
                `متبقي في طلبيات مفتوحة ${x.remainingText} ${x.unitNameAr} (مطلوب ${x.orderedText} · مستلم ${x.receivedText})`),
              ...data.movementsSummary.map(x =>
                `${x.movementTypeLabelAr}: ${x.quantityText} ${x.unitNameAr} في ${r9Number(x.count)} حركة`),
              ...data.stocktakes.map(x =>
                <Link key={x.itemId} className="hover:underline" to={x.linkPath}>
                  جرد {x.countedAtUtc.slice(0, 10)}: فرق {x.varianceText} (قبل {x.beforeText} · بعد {x.afterText})
                </Link>),
            ]} />
          </R12Section>

          <R12Section title="البدائل الموثقة"
            hint="نفس المادة الفعالة والتركيز والشكل الموثقين بس — بدون ادعاء تكافؤ علاجي.">
            <p className="text-xs text-muted-foreground">
              {data.alternativeDataStatusLabelAr}
              {data.documentedIngredients.length > 0
                ? ` · ${data.documentedIngredients.join(' + ')}` : ''}
            </p>
            <R12Chips items={data.alternatives.map(alt =>
              <Link key={alt.productId} className="font-medium text-primary hover:underline" to={alt.linkPath}>
                {alt.nameAr} · {alt.ingredientText} · {alt.dosageFormLabelAr ?? ''}
              </Link>)} />
          </R12Section>

          <R12Section title="آخر تغيرات الأسعار والليبل"
            hint={`ليبل منتظر ${r9Number(data.pendingLabelCount)} · اتطبع ${r9Number(data.printedLabelCount)} · اتلغى ${r9Number(data.cancelledLabelCount)}`}>
            <R12Chips items={[
              ...data.recentPriceChanges.map(change =>
                `${change.unitNameAr}: ${change.oldPriceText ?? 'أول سعر'} ← ${change.newPriceText} ج.م · ${change.priceKindLabelAr} · ${change.sourceLabelAr} · ${change.effectiveFromUtc.slice(0, 10)}`),
              <Link key="price-link" className="font-semibold text-primary hover:underline"
                to={`/reports/price-changes?productId=${data.productId}`}>
                كل تغيرات الأسعار <ArrowUpRight className="inline size-3.5" /></Link>,
            ]} />
            <R12Chips items={data.recentLabels.map(label =>
              `ليبل ${label.unitNameAr} بسعر ${label.priceTextSnapshot} · ${label.statusLabelAr} · باركود ${label.barcodeValueSnapshot ?? 'غير مسجل'} · كود صنف ${label.itemCodeSnapshot ?? 'غير مسجل'} · كود مورد ${data.includeSupplier ? (label.supplierCodeSnapshot ?? 'غير معروف') : r12Masked}`)} />
          </R12Section>

          <R12Section title="آخر المستندات والتدقيق">
            <R12Chips items={data.recentDocuments.map(doc =>
              <Link key={`${doc.kind}|${doc.documentId}`} className="hover:underline" to={doc.linkPath}>
                {doc.kindLabelAr} {doc.documentNumber} · {doc.occurredAtUtc.slice(0, 10)} · {doc.amountText ?? r12Masked} ج.م
              </Link>)} />
            <R12Chips items={data.recentAudit.map(entry =>
              `${entry.action} · ${entry.result} · ${r9DateTime(entry.occurredAtUtc, tz)} · ${entry.actorName ?? (data.includeEmployee ? 'غير مسجل' : r12Masked)}`)} />
          </R12Section>
        </> : <EmptyState title="جاري تحميل ملف الصنف…" description="بنرتب المخزون والمبيعات والمشتريات والصلاحية." />}
  </ReportWorkspace>
}

function shift(date: string, delta: number) {
  const value = new Date(`${date}T00:00:00Z`)
  value.setUTCDate(value.getUTCDate() + delta)
  return value.toISOString().slice(0, 10)
}
