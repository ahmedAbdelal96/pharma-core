import { useState } from 'react'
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
import { escapeHtml, escapeHtmlWithBreaks, openPrintDocument } from '@/common/printing/print-document'
import { salesApi } from '../services/sales.api'
import { compareExact } from '../utils/exact-money'
import type { SaleCheckoutResponse } from '../types/sales.types'

function readReceiptSnapshot(value: string): { receiptPharmacyName?: string; receiptPharmacyPhone?: string; headerText?: string; footerText?: string } {
  try {
    const parsed = JSON.parse(value) as Record<string, unknown>
    return {
      receiptPharmacyName: typeof parsed.receiptPharmacyName === 'string' ? parsed.receiptPharmacyName : undefined,
      receiptPharmacyPhone: typeof parsed.receiptPharmacyPhone === 'string' ? parsed.receiptPharmacyPhone : undefined,
      headerText: typeof parsed.headerText === 'string' ? parsed.headerText : undefined,
      footerText: typeof parsed.footerText === 'string' ? parsed.footerText : undefined,
    }
  } catch {
    return {}
  }
}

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
      const snapshot = readReceiptSnapshot(sale.receiptSnapshotJson)
      const pharmacyName = snapshot.receiptPharmacyName?.trim() || 'اسم الصيدلية غير مضبوط'
      const content = `
        <section class="print-receipt" dir="rtl" style="font-family: sans-serif; padding: 12px; max-width: 300px; margin: 0 auto; text-align: center;">
          <h2 style="font-size: 16px; margin: 0 0 4px 0;">${escapeHtml(pharmacyName)}</h2>
          ${snapshot.receiptPharmacyPhone ? `<p style="font-size: 11px; margin: 0 0 4px 0;">${escapeHtml(snapshot.receiptPharmacyPhone)}</p>` : ''}
          ${snapshot.headerText ? `<p style="font-size: 11px; margin: 0 0 8px 0; white-space: pre-line;">${escapeHtmlWithBreaks(snapshot.headerText)}</p>` : ''}
          <p style="font-size: 12px; margin: 0 0 8px 0; color: #555;">فاتورة بيع رقم: <strong>#${escapeHtml(String(sale.documentNumber))}</strong></p>
          <hr style="border: 0; border-top: 1px dashed #ccc; margin: 8px 0;" />
          <div style="font-size: 11px; text-align: right; line-height: 1.6;">
            ${escapeHtmlWithBreaks(
              sale.lines
                .map(
                  (line) =>
                    `• ${line.productNameAr} [${line.quantityText} ${line.unitNameAr}] = ${line.lineTotalText} ${sale.currency}`
                )
                .join('\n')
            )}
          </div>
          <hr style="border: 0; border-top: 1px dashed #ccc; margin: 8px 0;" />
          <p style="font-size: 14px; font-weight: bold; margin: 8px 0;">الإجمالي: ${escapeHtml(sale.totalText)} ${escapeHtml(sale.currency)}</p>
          <p style="font-size: 10px; color: #777; margin: 4px 0 0 0;">${escapeHtml(snapshot.footerText?.trim() || 'شكراً لتعاملكم معنا')}</p>
        </section>
      `
      const printed = openPrintDocument({
        title: `فاتورة بيع ${sale.documentNumber}`,
        content,
      })

      await salesApi.printAttempt(
        sale.id,
        printed ? 'PRINT_REQUESTED' : 'PRINT_UNAVAILABLE',
        `pos:${crypto.randomUUID()}`
      )
      setPrintStatus('تم فتح أمر الطباعة وتسجيل العملية.')
    } catch {
      setPrintStatus('تعذر تسجيل أمر الطباعة في الخادم.')
    } finally {
      setIsPrinting(false)
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="lg">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>تم اعتماد البيع — فاتورة رقم #{sale.documentNumber}</DialogTitle>
        <DialogDescription>
          تاريخ العملية:{' '}
          {new Date(sale.postedAtUtc).toLocaleTimeString('ar-EG', {
            hour: '2-digit',
            minute: '2-digit',
            second: '2-digit',
          })}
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
            <div className="flex flex-wrap gap-1.5 pt-1">
              {sale.allocations && sale.allocations.length > 0 ? (
                sale.allocations.map((alloc, idx) => (
                  <Badge key={idx} variant="info" className="text-[11px]">
                    {alloc.method === 'CashDrawer'
                      ? 'نقدي'
                      : alloc.method === 'InstaPay'
                      ? 'إنستا باي'
                      : alloc.method === 'Wallet'
                      ? 'محفظة'
                      : 'آجل'}{' '}
                    · {alloc.amountText} ج.م
                    {compareExact(alloc.customerFeeAmountText ?? '0', '0') > 0 && <span> · رسوم العميل {alloc.customerFeeAmountText} ج.م</span>}
                    {compareExact(alloc.pharmacyFeeAmountText ?? '0', '0') > 0 && <span> · رسوم على الصيدلية {alloc.pharmacyFeeAmountText} ج.م</span>}
                  </Badge>
                ))
              ) : (
                <Badge variant="success" className="text-[11px]">
                  نقدي بالكامل · {sale.totalText} ج.م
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
