# PharmaCore — تشغيل المشروع محليًا على Windows

المسار الحالي للمشروع:

```powershell
D:\Web\full-projects\pharma-core
```

## التثبيت على سطح المكتب (نسخة الصيدلية)

حزمة Windows تُثبّت مرة واحدة وتضيف اختصار `PharmaCore` لسطح المكتب. من PowerShell 7، بعد فك حزمة الإصدار في مجلد جديد:

```powershell
Set-Location "<مجلد الحزمة بعد فكها>\ops"
.\Install-PharmaCore.ps1 -ReleaseDirectory (Split-Path -Parent $PWD.Path) -ConfigureRuntime
```

إعداد أول مرة يطلب اتصالات PostgreSQL المنفصلة للتطبيق والترحيل والنسخ الاحتياطي، ويخزنها مشفرة لحساب Windows الحالي. جهّز قاعدة تشغيل فارغة والأدوار الثلاثة مسبقًا. بعدها فقط، شغّل `Initialize-PharmaCoreDatabase.ps1` مرة واحدة لعمل migrations وحساب المالك. التحديث يستخدم الاتصالات المحفوظة ولا يطلب كلمات مرور قاعدة البيانات مجددًا.

التشغيل اليومي: افتح اختصار PharmaCore. لا تهيئ نسخة الصيدلية على `pharmacore_dev` ولا تشغّل bootstrap على قاعدة مستخدمة.

## قبل التشغيل مرة واحدة

- PostgreSQL المحلي لازم يكون شغال، وملف `backend\src\PharmaCore.Api\appsettings.Development.json` يحتوي إعداد الاتصال المحلي الصحيح. الملف محلي ومتجاهل من Git؛ لا تنسخ كلمة المرور إلى هذا الملف أو إلى سجل أوامر مشترك.
- لو قاعدة البيانات جديدة أو فيها migrations معلّقة، طبّق خطوات التهيئة الموثقة في `docs\development\SETUP.md`. لا تشغّل bootstrap أو seed على قاعدة موجودة.
- لو `node_modules` غير موجود، نفّذ `npm ci` مرة واحدة من مجلد `frontend`.

## نافذة PowerShell الأولى — Backend

```powershell
Set-Location "D:\Web\full-projects\pharma-core"
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project ".\backend\src\PharmaCore.Api\PharmaCore.Api.csproj" --launch-profile http
```

اترك النافذة مفتوحة. انتظر رسالة `Now listening on: http://localhost:5080`.

## نافذة PowerShell ثانية — Frontend

```powershell
Set-Location "D:\Web\full-projects\pharma-core\frontend"
npm run dev
```

افتح التطبيق من:

```text
http://localhost:5173
```

الواجهة تمرر `/api` و`/health` إلى الـ Backend على المنفذ `5080`.

## إيقاف المشروع

اضغط `Ctrl+C` في نافذة الـ Frontend، ثم `Ctrl+C` في نافذة الـ Backend.

## لو ظهر أن المنفذ 5080 مستخدم

افحص البرنامج الذي يستخدمه قبل إيقاف أي عملية:

```powershell
Get-NetTCPConnection -LocalPort 5080 -State Listen | Select-Object LocalAddress, LocalPort, OwningProcess
Get-Process -Id <PID>
```

استبدل `<PID>` بالرقم الظاهر. لو العملية هي نسخة PharmaCore التي شغّلتها، أوقفها من نافذتها بـ `Ctrl+C`، ثم أعد التشغيل. لا تشغّل نسخة ثانية على نفس المنفذ ولا توقف عملية مجهولة.

## أوامر اختيارية عند تحديث المشروع

بعد سحب تغييرات قدّمت اعتماديات Frontend جديدة:

```powershell
Set-Location "D:\Web\full-projects\pharma-core\frontend"
npm ci
```

لتطبيق migrations بعد مراجعتها فقط، استخدم قاعدة التطوير المقصودة وإعدادًا سريًا محليًا حسب `docs\development\SETUP.md`، ثم نفّذ من جذر المشروع:

```powershell
dotnet tool restore
dotnet ef database update --project ".\backend\src\PharmaCore.Api\PharmaCore.Api.csproj" --startup-project ".\backend\src\PharmaCore.Api\PharmaCore.Api.csproj"
```

لا تستخدم `dotnet dotnet-ef`؛ الأمر الصحيح هو `dotnet ef`.
