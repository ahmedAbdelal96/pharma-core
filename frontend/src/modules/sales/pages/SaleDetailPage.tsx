import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Printer, ArrowRight } from 'lucide-react'
import {
  Badge, BidiText, Button, Card, CardContent, CardHeader, CardTitle,
  DataTable, ErrorState, MoneyDisplay, PackQuantityDisplay,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { salesApi } from '../services/sales.api'
import { useSale } from '../hooks/use-sales'
import type { SaleLineResponse } from '../types/sales.types'
import { printSaleReceipt } from '../utils/receipt-print'
import { normalizeAdditionalCharges, paymentMethodLabel, saleProfitText } from '../utils/sales-workflow'

export function SaleDetailPage() {
  const { saleId } = useParams()
  const query = useSale(saleId)
  const [printMessage, setPrintMessage] = useState<string>()
  const sale = query.data?.sale
  const columns: ColumnDef<SaleLineResponse>[] = [
    { id: 'product', header: 'الصنف', cell: ({ row }) => <div><p className="font-bold">{row.productNameAr}</p><p className="text-xs text-muted-foreground">{row.unitNameAr}</p></div> },
    { id: 'quantity', header: 'الكمية', cell: ({ row }) => <PackQuantityDisplay quantity={row.quantityText} /> },
    { id: 'price', header: 'السعر', cell: ({ row }) => <MoneyDisplay value={row.unitPriceText} currency="EGP" /> },
    { id: 'total', header: 'الإجمالي', cell: ({ row }) => <MoneyDisplay value={row.lineTotalText} currency="EGP" /> },
  ]
  const print = () => {
    if (!sale) return
    const printable = sale.receiptSnapshotJson
      ? sale
      : { ...sale, receiptSnapshotJson: query.data?.receiptSnapshotJson ?? '' }
    const printed = printSaleReceipt(printable)
    void salesApi.printAttempt(sale.id, printed ? 'PRINT_REQUESTED' : 'PRINT_UNAVAILABLE', `browser:${crypto.randomUUID()}`)
      .then(
        () => setPrintMessage(printed ? 'اتفتح أمر الطباعة واتسجلت المحاولة.' : 'المتصفح ما قدرش يفتح الطباعة، واتسجلت المحاولة.'),
        () => setPrintMessage(printed ? 'اتفتح أمر الطباعة، بس تعذر تسجيل المحاولة.' : 'تعذر فتح الطباعة وتسجيل المحاولة.'),
      )
  }
  if (query.isLoading) return <div className="p-8 text-sm">جاري تحميل الفاتورة...</div>
  if (query.isError || !sale) {
    return <ErrorState title="تعذر تحميل الفاتورة" message="الفاتورة غير موجودة أو لا تملك صلاحية عرضها." onRetry={() => void query.refetch()} />
  }
  const additionalCharges = normalizeAdditionalCharges(sale.additionalCharges ?? sale.additionalChargesJson)
  const profitText = saleProfitText(sale)
  return (
    <div className="space-y-5" dir="rtl">
      <div className="flex items-center justify-between">
        <div>
          <Link className="text-xs text-muted-foreground hover:text-primary" to="/sales/invoices">
            <ArrowRight className="me-1 inline size-3.5" />العودة للفواتير
          </Link>
          <h1 className="mt-2 text-xl font-black">فاتورة بيع <BidiText>#{sale.documentNumber}</BidiText></h1>
          {sale.customerNameAr && <p className="text-sm text-muted-foreground">العميل: {sale.customerNameAr}</p>}
        </div>
        <Button onClick={print} className="gap-2 font-bold"><Printer className="size-4" />طباعة الفاتورة</Button>
      </div>
      {printMessage && <p className="text-xs font-semibold text-success">{printMessage}</p>}
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center justify-between">
            <span>تفاصيل الفاتورة</span>
            <Badge variant="success">{sale.status === 'Posted' ? 'محفوظة' : sale.status}</Badge>
          </CardTitle>
        </CardHeader>
        <CardContent><DataTable columns={columns} data={sale.lines} keyExtractor={(line) => line.id} /></CardContent>
      </Card>
      <Card className="p-5">
        <div className="space-y-2">
          {sale.subtotalText && sale.subtotalText !== sale.totalText && (
            <div className="flex items-center justify-between text-sm">
              <span>إجمالي الأصناف قبل الخصم</span>
              <MoneyDisplay value={sale.subtotalText} currency={sale.currency} />
            </div>
          )}
          {sale.invoiceDiscountAmountText && sale.invoiceDiscountAmountText !== '0' && (
            <div className="flex items-center justify-between text-sm text-emerald-700">
              <span>خصم الفاتورة</span>
              <MoneyDisplay value={sale.invoiceDiscountAmountText} currency={sale.currency} />
            </div>
          )}
          {additionalCharges.map((charge, index) => (
            <div key={`${charge.description}-${index}`} className="flex items-center justify-between text-sm">
              <span>{charge.description}</span>
              <MoneyDisplay value={charge.amountText} currency={sale.currency} />
            </div>
          ))}
          <div className="flex items-center justify-between border-t pt-3">
            <span className="font-semibold">الإجمالي</span>
            <MoneyDisplay value={sale.totalText} currency={sale.currency} size="xl" />
          </div>
          {profitText && (
            <div className="flex items-center justify-between text-sm font-bold text-emerald-700">
              <span>ربح الفاتورة</span>
              <MoneyDisplay value={profitText} currency={sale.currency} />
            </div>
          )}
        </div>
        <div className="mt-3 flex flex-wrap gap-2">
          {sale.allocations.length > 0 ? sale.allocations.map((allocation, index) => (
            <Badge key={`${allocation.method}-${index}`} variant="info">
              {paymentMethodLabel(allocation.method)}
              {allocation.accountName ? ` — ${allocation.accountName}` : ''}
              {' · '}{allocation.amountText} ج.م
            </Badge>
          )) : <Badge variant="success">درج النقدية · {sale.totalText} ج.م</Badge>}
        </div>
      </Card>
    </div>
  )
}
