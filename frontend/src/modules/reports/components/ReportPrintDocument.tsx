import type { ReactNode } from 'react'
import { DataTable } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'

export function ReportPrintDocument<T>({ title, period, filters, generatedAt, note, columns, rows, totals }: {
  title: string
  period?: ReactNode
  filters: string
  generatedAt: string
  note?: string
  columns: readonly ColumnDef<T>[]
  rows: readonly T[]
  totals?: ReactNode
}) {
  const printColumns = columns.map(column => ({ ...column, sortable: false }))
  return <section dir="rtl" className="report-print-document hidden print:block" aria-label={`نسخة الطباعة: ${title}`}>
    <header className="mb-4 border-b-2 border-primary pb-3">
      <div className="flex items-start justify-between gap-4"><div><p className="text-xs font-semibold text-primary">PharmaCore · إدارة الصيدلية</p><h1 className="mt-1 text-xl font-bold text-foreground">{title}</h1>{period && <p className="mt-1 text-xs">الفترة: {period}</p>}</div><p className="text-xs text-muted-foreground">وقت إنشاء التقرير: {generatedAt}</p></div>
      <p className="mt-2 text-xs text-muted-foreground">الفلاتر: {filters || 'بدون فلاتر إضافية'} · عدد السجلات: {rows.length}</p>
      {note && <p className="mt-1 text-xs text-muted-foreground">{note}</p>}
    </header>
    {totals && <div className="mb-3 rounded border border-border px-3 py-2 text-xs">{totals}</div>}
    <DataTable columns={printColumns} data={rows} getRowId={(_row, index) => `print-row-${index}`} density="compact" tableLayout="fixed"/>
  </section>
}
