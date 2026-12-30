import { useState } from 'react'
import { formatFullDateTime } from '@/common/utils/date-formatter'
import { CheckCircle2, CornerDownLeft, Printer } from 'lucide-react'
import {
  Badge,
  Button,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  MoneyDisplay,
} from '@/common/components'
import { salesApi } from '../services/sales.api'
import { compareExact } from '../utils/exact-money'
import { printSaleReceipt } from '../utils/receipt-print'
import { normalizeAdditionalCharges, paymentMethodLabel, saleProfitText } from '../utils/sales-workflow'
import type { SaleCheckoutResponse } from '../types/sales.types'

interface ReceiptModalProps {
  readonly open: boolean
  readonly sale: SaleCheckoutResponse | null
  readonly onOpenChange: (open: boolean) => void
  readonly onNewSale: () => void
}

export function ReceiptModal({ open, sale, onOpenChange, onNewSale }: ReceiptModalProps) {
  const [printStatus, setPrintStatus] = useState<string>()
  const [isPrinting, setIsPrinting] = useState(false)

  if (!sale) return null

  const handlePrint = async () => {
    setIsPrinting(true)
    try {
      const printed = printSaleReceipt(sale)
      // Recording the attempt is audit only; its failure must not look like
      // the sale or the print itself failed.
      void salesApi.printAttempt(
        sale.id,
        printed ? 'PRINT_REQUESTED' : 'PRINT_UNAVAILABLE',
        `pos:${crypto.randomUUID()}`,
      ).catch(() => undefined)
      setPrintStatus(printed
        ? 'تم فتح أمر الطباعة.'
        : 'المتصفح ما قدرش يفتح الطباعة. الفاتورة محفوظة عادي، جرّب تاني لما الطابعة تبقى جاهزة.')
    } finally {
      setIsPrinting(false)
    }
  }

  const additionalCharges = normalizeAdditionalCharges(sale.additionalCharges ?? sale.additionalChargesJson)
  const profitText = saleProfitText(sale)

  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="lg">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>فاتورة بيع رقم #{sale.documentNumber}</DialogTitle>
        <DialogDescription>
          تاريخ العملية: {formatFullDateTime(sale.postedAtUtc)}
        </DialogDescription>
      </DialogHeader>

      <DialogContent>
        {/* Success Header banner */}
        <div className="flex items-center gap-3 rounded-xl border border-emerald-200 bg-emerald-50 dark:border-emerald-900/60 dark:bg-emerald-950/30 p-3.5">
          <CheckCircle2 className="size-6 text-emerald-600 dark:text-emerald-400 shrink-0" />
          <div className="min-w-0 flex-1">
            <h4 className="text-sm font-bold text-emerald-900 dark:text-emerald-200">
              تم تسجيل واعتماد الفاتورة بنجاح في قاعدة البيانات
            </h4>
            <p className="text-xs text-emerald-700 dark:text-emerald-400">
              تم خصم الكميات من المخزون وترحيل الحركات المالية فورياً.
            </p>
          </div>
        </div>

        {/* Lines Summary Table */}
        <div className="max-h-60 overflow-y-auto rounded-xl border border-slate-200 dark:border-slate-800">
          <table className="w-full text-xs text-start">
            <thead className="bg-slate-50 dark:bg-slate-900 border-b text-muted-foreground font-bold">
              <tr>
                <th className="py-2 px-3 text-start">الصنف</th>
                <th className="py-2 px-3 text-center">الكمية والوحدة</th>
                <th className="py-2 px-3 text-start">سعر الوحدة</th>
                <th className="py-2 px-3 text-start">الإجمالي</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
              {sale.lines.map((line) => (
                <tr key={line.id} className="hover:bg-slate-50/50">
                  <td className="py-2 px-3 font-semibold text-slate-900 dark:text-slate-100">
                    {line.productNameAr}
                    {line.isPriceOverride && <div className="text-[10px] text-amber-700">سعر بتجاوز معتمد</div>}
                  </td>
                  <td className="py-2 px-3 text-center text-slate-700 dark:text-slate-300">
                    {line.quantityText} {line.unitNameAr}
                  </td>
                  <td className="py-2 px-3 font-mono">{line.unitPriceText} ج.م</td>
                  <td className="py-2 px-3 font-bold font-mono text-primary">
                    {line.lineTotalText} ج.م
                    {(compareExact(line.lineDiscountAmountText ?? '0', '0') > 0 || compareExact(line.invoiceDiscountAmountText ?? '0', '0') > 0) && <div className="text-[10px] font-normal text-muted-foreground">خصم السطر {line.lineDiscountAmountText ?? '0'} · خصم الفاتورة {line.invoiceDiscountAmountText ?? '0'}</div>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        {/* Totals & Payments */}
        <div className="rounded-xl bg-slate-50 dark:bg-slate-900/60 p-3.5 border border-slate-200 dark:border-slate-800 flex items-center justify-between">
          <div className="space-y-1">
            <span className="text-xs text-muted-foreground font-semibold">إجمالي الفاتورة:</span>
            {sale.subtotalText && sale.subtotalText !== sale.totalText && <div className="text-[11px] text-muted-foreground">قبل الخصم: {sale.subtotalText} ج.م</div>}
            {sale.lineDiscountTotalText && sale.lineDiscountTotalText !== '0' && <div className="text-[11px] text-emerald-700">خصم السطور: {sale.lineDiscountTotalText} ج.م</div>}
            {sale.invoiceDiscountAmountText && sale.invoiceDiscountAmountText !== '0' && <div className="text-[11px] text-emerald-700">خصم الفاتورة: {sale.invoiceDiscountAmountText} ج.م</div>}
            {additionalCharges.map((charge, index) => (
              <div key={`${charge.description}-${index}`} className="text-[11px] text-slate-600">
                {charge.description}: {charge.amountText} ج.م
              </div>
            ))}
            {profitText && (
              <div className="text-[11px] font-bold text-emerald-700">ربح الفاتورة: {profitText} ج.م</div>
            )}
            <div className="flex flex-wrap gap-1.5 pt-1">
              {sale.allocations && sale.allocations.length > 0 ? (
                sale.allocations.map((alloc, idx) => (
                  <Badge key={idx} variant="info" className="text-[11px]">
                    {paymentMethodLabel(alloc.method)}{alloc.accountName ? ` — ${alloc.accountName}` : ''} · {alloc.amountText} ج.م
                    {compareExact(alloc.customerFeeAmountText ?? '0', '0') > 0 && <span> · رسوم العميل {alloc.customerFeeAmountText} ج.م</span>}
                    {compareExact(alloc.pharmacyFeeAmountText ?? '0', '0') > 0 && <span> · رسوم على الصيدلية {alloc.pharmacyFeeAmountText} ج.م</span>}
                  </Badge>
                ))
              ) : (
                <Badge variant="success" className="text-[11px]">
                  درج النقدية · {sale.totalText} ج.م
                </Badge>
              )}
            </div>
          </div>
          <MoneyDisplay value={sale.totalText} currency={sale.currency} size="xl" />
        </div>

        {sale.changeText !== '0' && (
          <p className="text-center text-sm font-bold text-emerald-700">الباقي للعميل: {sale.changeText} {sale.currency}</p>
        )}

        {printStatus && (
          <p className="text-xs font-semibold text-slate-600 dark:text-slate-400 text-center">
            {printStatus}
          </p>
        )}
      </DialogContent>

      <DialogFooter>
        <DialogCancelButton onClick={() => onOpenChange(false)}>
          إغلاق
        </DialogCancelButton>
        <Button
          type="button"
          variant="outline"
          className="gap-2 font-bold"
          onClick={handlePrint}
          disabled={isPrinting}
        >
          <Printer className="size-4 text-primary" />
          <span>{isPrinting ? 'جاري الطباعة...' : 'طباعة الإيصال'}</span>
        </Button>

        <Button
          type="button"
          className="gap-2 font-bold bg-primary hover:bg-primary-hover text-white flex-1"
          onClick={() => {
            onOpenChange(false)
            onNewSale()
          }}
        >
          <CornerDownLeft className="size-4" />
          <span>فاتورة جديدة للعميل التالي (Enter)</span>
        </Button>
      </DialogFooter>
    </Dialog>
  )
}
