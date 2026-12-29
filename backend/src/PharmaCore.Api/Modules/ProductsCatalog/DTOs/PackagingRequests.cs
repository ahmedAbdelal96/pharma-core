using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

public sealed class QueryUnitDefinitionsRequest
{
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 25;

    public string? Search { get; set; }

    public UnitDefinitionLifecycle? Lifecycle { get; set; }
}

public sealed class CreateUnitDefinitionRequest
{
    [Required(ErrorMessage = "اسم الوحدة بالعربية مطلوب.")]
    [StringLength(120)]
    public string NameAr { get; set; } = string.Empty;

    [StringLength(120)]
    public string? NameEn { get; set; }

    [StringLength(50)]
    public string? Code { get; set; }
}

public sealed class UpdateUnitDefinitionRequest
{
    [Required(ErrorMessage = "اسم الوحدة بالعربية مطلوب.")]
    [StringLength(120)]
    public string NameAr { get; set; } = string.Empty;

    [StringLength(120)]
    public string? NameEn { get; set; }

    public bool Reactivate { get; set; }

    [Range(1, uint.MaxValue, ErrorMessage = "رمز التعديل غير صالح.")]
    public uint ConcurrencyToken { get; set; }
}

public sealed class CreatePackagingDefinitionRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "أضف مستوى عبوة واحدًا على الأقل.")]
    [MaxLength(3, ErrorMessage = "العبوة تدعم حتى ثلاثة مستويات.")]
    public List<PackagingLevelRequest> Levels { get; set; } = [];

    [StringLength(500)]
    public string? Reason { get; set; }
}

public sealed class PackagingLevelRequest
{
    [Range(1, 3)]
    public int LevelOrder { get; set; }

    [Required]
    public Guid UnitDefinitionId { get; set; }

    [Range(typeof(decimal), "0.000000000001", "9999999999999999999999999999")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public decimal UnitsPerReferenceUnit { get; set; }

    public bool Sellable { get; set; }

    public bool Purchasable { get; set; }
}

public sealed class ApprovePackagingDefinitionRequest
{
    [Range(1, uint.MaxValue, ErrorMessage = "رمز التعديل غير صالح.")]
    public uint ConcurrencyToken { get; set; }

    [Required(ErrorMessage = "سبب اعتماد العبوة مطلوب.")]
    [StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public sealed class PackagingConversionRequest
{
    public Guid? DefinitionId { get; set; }

    [Range(1, 3)]
    public int FromLevel { get; set; }

    [Range(1, 3)]
    public int ToLevel { get; set; }

    [Required, StringLength(120)]
    [JsonPropertyName("quantity")]
    public string Quantity { get; set; } = string.Empty;
}
