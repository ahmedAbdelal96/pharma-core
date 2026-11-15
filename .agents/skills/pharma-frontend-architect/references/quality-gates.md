# بوابات الجودة وسلم التحقق في PharmaCore Frontend

> **قاعدة حتمية:**  
> يمنع منعاً باتاً الإبلاغ عن اكتمال أي مهمة بالواجهة قبل تشغيل سلم التحقق الفعلي بالكامل.  
> لا تدّعِ أبداً أن فحصاً قد نجح إذا لم تقم بتنفيذه فعلياً في الطرفية.

---

## 1. سلم التحقق الإلزامي (The Verification Ladder)

قبل تقديم أي كود للمستخدم، قم بتشغيل الأوامر التالية بالترتيب:

### البوابة 1: فحص الأنواع الصارم (TypeScript Strict Typecheck)
```bash
npm --prefix frontend run typecheck
```
- **معيار النجاح:** صفر أخطاء (`0 errors`).
- يمنع استخدام `any` غير المبررة أو تجاهل أخطاء التايب سكريبت بـ `@ts-ignore`.

### البوابة 2: فحص الـ Lint والتنسيق المعماري
```bash
npm --prefix frontend run lint
```
- **معيار النجاح:** اجتياز الفحص دون أي تحذيرات كسر أو استيرادات غير مستخدمة.

### البوابة 3: اختبارات الوحدة والمكونات (Vitest)
```bash
npm --prefix frontend test -- --run
```
- **معيار النجاح:** نجاح 100% من اختبارات المكونات والـ API clients والـ Hooks دون أي فشل.

### البوابة 4: تجميع حزمة الإنتاج (Vite Production Build)
```bash
npm --prefix frontend run build
```
- **معيار النجاح:** خروج أمر البناء برمز `0` وتوليد ملفات `dist/` بنجاح دون أخطاء في الـ CSS أو الاستيرادات الناقصة.

### البوابة 5: اختبارات تدفق المستخدم الحقيقية (Playwright E2E)
```bash
npm --prefix frontend run test:e2e
```
- عند توفر سيناريوهات E2E للمسار المنفذ واكتمال تشغيل خادم الـ API المحلي وقاعدة بيانات PostgreSQL.

---

## 2. جدول الإبلاغ عن بوابات الجودة (Quality Gates Table)

في ردك النهائي على المستخدم، يجب إدراج هذا الجدول بدقة:

| البوابة | الأمر المنفذ | الحالة | التفاصيل |
|:---|:---|:---|:---|
| **TypeScript Typecheck** | `npm --prefix frontend run typecheck` | PASSED / FAILED | 0 errors |
| **Lint & Formatting** | `npm --prefix frontend run lint` | PASSED / FAILED | نظيف تماماً |
| **Unit & Component Tests** | `npm --prefix frontend test -- --run` | PASSED / FAILED | X passed / X total |
| **Vite Production Build** | `npm --prefix frontend run build` | PASSED / FAILED | Build exit code 0 |
| **Playwright E2E** | `npm --prefix frontend run test:e2e` | PASSED / NOT RUN | توضيح السبب إن لم يعمل |
