namespace PharmaCore.Api.Modules.ProductsCatalog.Errors;

public static class ProductsCatalogErrors
{
    public const string InvalidIdentifierKind = "نوع المعرّف غير معتمد.";
    public const string EmptyIdentifier = "قيمة المعرّف لا يمكن أن تكون فارغة.";
    public const string DuplicateIdentifierInProduct = "لا يمكن تكرار نفس المعرّف داخل الصنف.";
    public const string IdentifierPermissionRequired = "تحتاج صلاحية إدارة الباركود لتعديل معرّفات الصنف.";
    public const string RetiredProduct = "الصنف متوقف ولا يمكن إعادته للاستخدام من هذا المسار.";
}
