import { FinancialActivityPage } from './FinancialActivityPage'

export function OwnerCapitalReportPage() {
  return <FinancialActivityPage
    presetMovementType="OwnerCapital"
    reportId="financial.owner-capital"
    title="مساهمات المالك وسحوباته"
    purpose="راجع حركة رأس مال المالك حسب الحساب والمستخدم والفترة. المساهمات والسحوبات لا تدخل ضمن الدخل أو المصروف التشغيلي."
  />
}
