import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useExpensesIncome } from '../hooks/use-reports'
import type { ExpenseIncomeRow } from '../types/finance-r14.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11ShiftDate } from '../components/SuppliersR11Shared'
import { R12Chips, R12Section } from '../components/ProductsR12Shared'
import { R14AccountFilter, R14AccountTypeFilter, R14Actions, R14CategoryFilter, R14EmployeeFilter, R14StoreFilter, r14Masked, r14Money, r14Unknown } from '../components/FinanceR14Shared'

export function ExpensesIncomePage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'businessDate' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? r11ShiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useExpensesIncome(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const output = useR9Output<ExpenseIncomeRow>(request, {
    csv: reportsApi.exportExpensesIncome, excel: reportsApi.exportExpensesIncomeExcel, pdf: reportsApi.exportExpensesIncomePdf,
    fetchPage: (page, pageSize, signal) => reportsApi.expensesIncome({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<ExpenseIncomeRow>[] = [
    { id: 'businessDate', header: 'تاريخ العمل', sortable: true, width: '120px', cell: ({ row }) => row.businessDate },
    { id: 'document', header: 'المستند', width: '170px', cell: ({ row }) =>
      <span><BidiText>{row.documentNumber}</BidiText>
        <span className="block text-[11px] text-muted-foreground">{row.kindLabelAr} · {row.categoryNameAr}</span></span> },
    { id: 'account', header: 'الحساب', sortable: true, width: '180px', cell: ({ row }) =>
      <span>{row.accountName}<span className="block text-[11px] text-muted-foreground">{row.accountTypeLabelAr} · {row.currency}</span></span> },
    { id: 'amount', header: 'المبلغ', sortable: true, align: 'end', width: '130px', cell: ({ row }) => r14Money(row.amountText, row.currency) },
    { id: 'description', header: 'الوصف / المستفيد', width: '220px', cell: ({ row }) =>
      <span>{row.description}{row.beneficiary ? <span className="block text-[11px] text-muted-foreground">المستفيد: {row.beneficiary}</span> : null}</span> },
    ...(data?.includeEmployee ? [
      { id: 'employee', header: 'الموظف', width: '140px', cell: ({ row }: { row: ExpenseIncomeRow }) => row.employeeName ?? '—' },
    ] : []),
    { id: 'status', header: 'الحالة', sortable: true, width: '180px', cell: ({ row }) =>
      <span>{row.statusLabelAr}
        {row.reversalDate ? <span className="block text-[11px] text-muted-foreground">العكس بتاريخ {row.reversalDate}</span> : null}</span> },
    { id: 'recurrence', header: 'متكرر / مرة واحدة', width: '170px', cell: ({ row }) =>
      row.isRecurring ? <span>{row.recurringName ?? 'متكرر'}<span className="block text-[11px] text-muted-foreground">{row.recurrenceLabelAr}</span></span> : 'مرة واحدة' },
    { id: 'supportingDocument', header: 'مستند مؤيد', width: '160px', cell: ({ row }) =>
      row.hasSupportingDocument ? <BidiText>{row.supportingDocumentReference}</BidiText> : <span className="font-semibold text-destructive">من غير مستند مؤيد</span> },
    { id: 'cashEffect', header: 'أثر نقدي في الفترة', align: 'end', width: '150px', cell: ({ row }) => r14Money(row.periodCashEffectText, row.currency) },
    { id: 'actions', header: 'إجراءات', width: '120px', cell: ({ row }) => <R14Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="financial.expenses-income" title="المصروفات والإيرادات الأخرى"
    purpose="مستندات المصروف والإيراد الآخر بالتصنيف ونوع الحساب: كهربا من الخزنة وإيجار من الدرج كل واحد باين مصدره. المسودة لسه ما أثرتش على النقدية، والمرحلة أثرها حركة بتاريخها، والمعكوسة عكسها حركة تانية بتاريخها. المستحق المتكرر من الجدول المسجل بس، والمبلغ المتوقع غير المسجل غير محسوم مش صفر."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R14StoreFilter idPrefix="expenses-income" filters={filters} update={update} />
      <R14AccountFilter idPrefix="expenses-income" filters={filters} update={update} />
      <R14AccountTypeFilter idPrefix="expenses-income" filters={filters} update={update} />
      <R14CategoryFilter idPrefix="expenses-income" filters={filters} update={update} />
      {canEmployee && <R14EmployeeFilter idPrefix="expenses-income" filters={filters} update={update} />}
      <Combobox id="expenses-income-kind" className="w-40" label="النوع"
        value={filters.kind ?? null} onChange={value => update({ kind: value ?? undefined })}
        options={[{ value: '', label: 'الكل' }, { value: 'Expense', label: 'مصروف' }, { value: 'OtherIncome', label: 'إيراد آخر' }]}
        placeholder="الكل" searchPlaceholder="ابحث عن نوع" />
      <Combobox id="expenses-income-status" className="w-44" label="الحالة"
        value={filters.status ?? null} onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'الكل' }, { value: 'Draft', label: 'مسودة' }, { value: 'Posted', label: 'مرحلة' }, { value: 'Reversed', label: 'معكوسة' }]}
        placeholder="الكل" searchPlaceholder="ابحث عن حالة" />
      <Combobox id="expenses-income-recurrence" className="w-44" label="التكرار"
        value={filters.recurrence ?? null} onChange={value => update({ recurrence: value ?? undefined })}
        options={[{ value: '', label: 'الكل' }, { value: 'recurring', label: 'متكرر' }, { value: 'oneoff', label: 'مرة واحدة' }]}
        placeholder="الكل" searchPlaceholder="ابحث" />
      <Combobox id="expenses-income-document" className="w-48" label="المستند المؤيد"
        value={filters.document ?? null} onChange={value => update({ document: value ?? undefined })}
        options={[{ value: '', label: 'الكل' }, { value: 'with', label: 'بمستند مؤيد' }, { value: 'without', label: 'من غير مستند مؤيد' }]}
        placeholder="الكل" searchPlaceholder="ابحث" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="المصروفات والإيرادات الأخرى"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="المسودة ما بتأثرش على النقدية؛ الأثر النقدي في الفترة هو حركة الترحيل والعكس المؤرخة في الفترة."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>مصروف صافي {data.totals.netExpenseText} · إيراد آخر صافي {data.totals.netOtherIncomeText} · أثر نقدي في الفترة {data.totals.periodCashEffectText}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل المصروفات والإيرادات" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'مصروف صافي بعد العكس', value: r14Money(data.totals.netExpenseText), hint: `مرحل ${data.totals.postedExpenseText} · معكوس ${data.totals.reversalExpenseText} · مسودات ${data.totals.draftExpenseText} بره النقدية` },
          { label: 'إيراد آخر صافي بعد العكس', value: r14Money(data.totals.netOtherIncomeText), hint: `مرحل ${data.totals.postedOtherIncomeText} · معكوس ${data.totals.reversalOtherIncomeText}` },
          { label: 'أثر نقدي في الفترة', value: r14Money(data.totals.periodCashEffectText), hint: 'حركات ترحيل وعكس مؤرخة في الفترة، نفس أساس التدفق النقدي' },
          { label: 'مستحق متكرر لسه ما اتعملش', value: r9Number(data.totals.dueRecurringCount),
            hint: `متأخر ${r9Number(data.totals.overdueRecurringCount)} · متوقع معروف ${data.totals.dueExpectedKnownText ?? r14Unknown} · غير مسجل ${r9Number(data.totals.dueExpectedUnknownCount)}` },
        ]} />
        {!data.includeSalaries && <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">مستندات المرتبات {r14Masked} ومستبعدة من الصفوف والإجماليات — محتاجة صلاحية عرض المرتبات.</p>}
        <R12Section title="حسب التصنيف ونوع الحساب"
          hint="كل تصنيف: مسودة ومرحل ومعكوس وصافي، وكل نوع حساب: مصروف وإيراد آخر صافي وأثره النقدي في الفترة.">
          <R12Chips items={[
            ...data.byCategory.map(category =>
              <span key={`${category.categoryId}-${category.kind}`}>
                {category.kindLabelAr} · {category.categoryNameAr}: صافي {category.netAmountText}
                {` (مرحل ${category.postedAmountText} − معكوس ${category.reversalAmountText} · مسودات ${category.draftAmountText} · ${r9Number(category.documentCount)} مستند)`}
              </span>),
            ...data.byAccountType.map(slice =>
              <span key={`${slice.accountType}-${slice.currency}`}>
                {slice.accountTypeLabelAr} · {slice.currency}: مصروف صافي {slice.expenseNetText} · إيراد آخر صافي {slice.otherIncomeNetText} · أثر نقدي {slice.periodCashEffectText}
              </span>),
          ]} />
        </R12Section>
        {data.dueRecurring.length > 0 && <R12Section title="مستحقات متكررة من الجدول المسجل"
          hint="من تعريفات واستحقاقات متكررة مسجلة بس — مفيش جدول متوقع من عندنا. المتأخر ظاهر بعمره.">
          <R12Chips items={data.dueRecurring.map(due =>
            <span key={due.occurrenceId}>
              {due.name} · {due.categoryNameAr} · استحقاق {due.dueDate} · {due.cadenceLabelAr}
              {due.suggestedAccountName ? ` · حساب مقترح ${due.suggestedAccountName}` : ''}
              {` · متوقع ${due.expectedAmountText ?? r14Unknown}`}
              {due.isOverdue ? ` · متأخر ${r9Number(due.ageDays)} يوم` : ''}
            </span>)} />
        </R12Section>}
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">المستندات</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا. متكرر {r9Number(data.totals.recurringCount)} · مرة واحدة {r9Number(data.totals.oneOffCount)} · بمستند مؤيد {r9Number(data.totals.withDocumentCount)} · من غيره {r9Number(data.totals.withoutDocumentCount)}.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'businessDate', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId === 'document' ? 'businessDate' : sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.documentId} emptyTitle="مفيش مستندات مطابقة" />
            : <EmptyState title="مفيش مستندات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل المصروفات والإيرادات…" description="بنراجع المستندات والمستحقات المتكررة." />}
  </ReportWorkspace>
}
