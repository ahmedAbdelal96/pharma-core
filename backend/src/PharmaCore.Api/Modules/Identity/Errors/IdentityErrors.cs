namespace PharmaCore.Api.Modules.Identity.Errors;

public static class IdentityErrors
{
    public const string InvalidCredentials = "بيانات الدخول غير صحيحة.";
    public const string AccountUnavailable = "لا يمكن تسجيل الدخول بهذا الحساب.";
    public const string PasswordMismatch = "كلمة المرور الحالية أو التأكيد غير صحيح.";
    public const string PasswordPolicy = "كلمة المرور يجب ألا تقل عن 8 أحرف وتحتوي على حرف ورقم.";
    public const string PermissionDenied = "ليس لديك صلاحية لتنفيذ هذا الإجراء.";
    public const string LastOwner = "لا يمكن تعطيل أو إزالة مالك الصيدلية الوحيد.";
}
