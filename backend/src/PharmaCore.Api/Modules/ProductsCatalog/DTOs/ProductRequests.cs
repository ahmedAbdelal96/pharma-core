using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

public sealed class QueryProductsRequest
{
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;

    public string? Search { get; set; }

    public ProductLifecycle? Lifecycle { get; set; }

    public string? IdentifierKind { get; set; }
}

public class CreateProductRequest
{
    [Required(ErrorMessage = "اسم الصنف بالعربية مطلوب.")]
    [StringLength(200, ErrorMessage = "اسم الصنف بالعربية طويل أكثر من اللازم.")]
    public string NameAr { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "الاسم بالإنجليزية طويل أكثر من اللازم.")]
    public string? NameEn { get; set; }

    [StringLength(200, ErrorMessage = "المادة الفعالة المرشحة طويلة أكثر من اللازم.")]
    public string? ScientificNameCandidate { get; set; }

    [StringLength(2000, ErrorMessage = "ملاحظات الصنف طويلة أكثر من اللازم.")]
    public string? Notes { get; set; }

    public ProductLifecycle Lifecycle { get; set; } = ProductLifecycle.Active;

    /// <summary>Owner checkbox: «الصنف ده بيتعامل بتاريخ صلاحية».</summary>
    public bool IsExpiryTracked { get; set; } = true;

    public List<UpsertProductIdentifierRequest>? Identifiers { get; set; }

    [StringLength(100)]
    public string? LegacySourceSystem { get; set; }

    [StringLength(100)]
    public string? LegacySourceTable { get; set; }

    [StringLength(100)]
    public string? LegacySourceId { get; set; }
}

public sealed class UpdateProductRequest
{
    [Required(ErrorMessage = "اسم الصنف بالعربية مطلوب.")]
    [StringLength(200, ErrorMessage = "اسم الصنف بالعربية طويل أكثر من اللازم.")]
    public string NameAr { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "الاسم بالإنجليزية طويل أكثر من اللازم.")]
    public string? NameEn { get; set; }

    [StringLength(200, ErrorMessage = "المادة الفعالة المرشحة طويلة أكثر من اللازم.")]
    public string? ScientificNameCandidate { get; set; }

    [StringLength(2000, ErrorMessage = "ملاحظات الصنف طويلة أكثر من اللازم.")]
    public string? Notes { get; set; }

    public ProductLifecycle? Lifecycle { get; set; }

    /// <summary>Null leaves the expiry checkbox unchanged.</summary>
    public bool? IsExpiryTracked { get; set; }

    public List<UpsertProductIdentifierRequest>? Identifiers { get; set; }

    [StringLength(100)]
    public string? LegacySourceSystem { get; set; }

    [StringLength(100)]
    public string? LegacySourceTable { get; set; }

    [StringLength(100)]
    public string? LegacySourceId { get; set; }

    [Range(1, uint.MaxValue, ErrorMessage = "رمز التعديل غير صالح.")]
    public uint ConcurrencyToken { get; set; }
}

public sealed class UpsertProductIdentifierRequest
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "نوع المعرّف مطلوب.")]
    public string Kind { get; set; } = string.Empty;

    [Required(ErrorMessage = "قيمة المعرّف مطلوبة.")]
    [StringLength(120, ErrorMessage = "قيمة المعرّف طويلة أكثر من اللازم.")]
    public string RawValue { get; set; } = string.Empty;

    [StringLength(100)]
    public string? SourceField { get; set; }
}

public sealed class ChangeProductLifecycleRequest
{
    [Range(1, uint.MaxValue, ErrorMessage = "رمز التعديل غير صالح.")]
    public uint ConcurrencyToken { get; set; }

    [Required(ErrorMessage = "سبب تغيير حالة الصنف مطلوب.")]
    [StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}
