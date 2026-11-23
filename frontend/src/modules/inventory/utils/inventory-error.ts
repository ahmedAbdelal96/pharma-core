import { ApiError } from '@/common/api/api-error'

export interface ParsedInventoryError {
  title: string
  message: string
  decisionCodes: string[]
  isConflict: boolean
  isBlocked: boolean
  isForbidden: boolean
  isNotFound: boolean
}

const KNOWN_DECISION_DESCRIPTIONS: Record<string, string> = {
  'INV-D03': 'مصدر رصيد البداية والـ cutover لم يُعتمد بعد.',
  'INV-D04': 'سياسة الدقة والتحويل التشغيلي لم تُعتمد بعد.',
  'INV-D06': 'سياسة إثبات الوحدة والـ batch/expiry لم تُغلق بعد (يحتاج تعريف عبوة معتمد).',
  'INV-D07': 'إرجاع الصنف يحتاج هوية حديثة وحالة تشغيلة مثبتة أو غائبة صراحة.',
  'INV-D08': 'لا يمكن ترحيل حركة على هوية منتهية الصلاحية.',
  'INV-D09': 'المخزن أو هوية المخزون غير نشطة أو تتبع نطاق Legacy غير معتمد.',
  'INV-D11': 'مسار المرتجع يحتاج مستندًا أصليًا مرحلاً ومطابقًا وحالة متاح.',
  'INV-D12': 'التحويل المزدوج أو عكس التحويل يتطلب هوية مزدوجة معتمدة لحماية كلا المخزنين.',
}

export function parseInventoryError(error: unknown, fallbackMessage = 'حدث خطأ أثناء معالجة الطلب.'): ParsedInventoryError {
  if (error instanceof ApiError) {
    const status = error.status
    const problem = error.problem
    const decisionCodes = (problem.decisionCodes as string[] | undefined) ?? []

    if (status === 409) {
      return {
        title: 'تعارض في بيانات المخزون',
        message: problem.detail || 'تغيرت بيانات السجل من مستخدم آخر أو تم إرسال طلب مكرر. يرجى إعادة تحميل الصفحة والمراجعة.',
        decisionCodes,
        isConflict: true,
        isBlocked: false,
        isForbidden: false,
        isNotFound: false,
      }
    }

    if (status === 422) {
      const codeExplanations = decisionCodes
        .map((code) => `${code}: ${KNOWN_DECISION_DESCRIPTIONS[code] ?? 'بوابة قرار غير محسومة'}`)
        .join(' | ')

      return {
        title: 'العملية محجوبة بقرار سياسة تشغيلية',
        message: problem.detail
          ? `${problem.detail}${codeExplanations ? ` (${codeExplanations})` : ''}`
          : `لا يمكن تنفيذ العملية نظراً لوجود بوابات قرار لم تُعتمد: ${codeExplanations || 'INV-GATE'}`,
        decisionCodes,
        isConflict: false,
        isBlocked: true,
        isForbidden: false,
        isNotFound: false,
      }
    }

    if (status === 403) {
      return {
        title: 'صلاحية غير كافية',
        message: problem.detail || 'لا تملك الصلاحية المطلوبة لتنفيذ هذا الإجراء في المخزون.',
        decisionCodes,
        isConflict: false,
        isBlocked: false,
        isForbidden: true,
        isNotFound: false,
      }
    }

    if (status === 404) {
      return {
        title: 'السجل غير موجود',
        message: problem.detail || 'لم يتم العثور على سجل المخزون المطلوب.',
        decisionCodes,
        isConflict: false,
        isBlocked: false,
        isForbidden: false,
        isNotFound: true,
      }
    }

    if (status === 400 && problem.errors) {
      const firstError = Object.values(problem.errors).flat()[0]
      return {
        title: 'خطأ في التحقق من البيانات',
        message: firstError || problem.detail || 'يرجى مراجعة الحقول المطلوبة.',
        decisionCodes,
        isConflict: false,
        isBlocked: false,
        isForbidden: false,
        isNotFound: false,
      }
    }

    return {
      title: problem.title || 'خطأ في معالجة الطلب',
      message: problem.detail || fallbackMessage,
      decisionCodes,
      isConflict: false,
      isBlocked: false,
      isForbidden: false,
      isNotFound: false,
    }
  }

  if (error instanceof Error) {
    return {
      title: 'خطأ في الاتصال',
      message: error.message || fallbackMessage,
      decisionCodes: [],
      isConflict: false,
      isBlocked: false,
      isForbidden: false,
      isNotFound: false,
    }
  }

  return {
    title: 'خطأ غير متوقع',
    message: fallbackMessage,
    decisionCodes: [],
    isConflict: false,
    isBlocked: false,
    isForbidden: false,
    isNotFound: false,
  }
}
