using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Modules.SystemSettings.DTOs;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

public sealed class BulkPriceRowRequest
{
    public int RowNumber { get; set; }
    public Guid? ProductId { get; set; }
    [StringLength(120)] public string? Barcode { get; set; }
    [Required, StringLength(60)] public string NewPublicPriceText { get; set; } = string.Empty;
    public Guid? ExpectedCurrentBasePriceId { get; set; }
}

public sealed class BulkPricePreviewRequest
{
    [MaxLength(1000)] public List<BulkPriceRowRequest> Rows { get; set; } = [];
}

public sealed class BulkPriceApplyRequest
{
    [Required, StringLength(200)] public string IdempotencyKey { get; set; } = string.Empty;
    [Required, StringLength(1000)] public string Reason { get; set; } = string.Empty;
    [MaxLength(1000)] public List<BulkPriceRowRequest> Rows { get; set; } = [];
}

public sealed record BulkPricePreviewRow(
    int RowNumber,
    Guid? ProductId,
    string? ProductNameAr,
    string? Barcode,
    string? UnitNameAr,
    Guid? CurrentBasePriceId,
    string? CurrentPublicPriceText,
    string NewPublicPriceText,
    string? DifferenceText,
    bool IsValid,
    bool IsUnchanged,
    bool LabelNeeded,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public sealed record BulkPricePreviewResponse(
    IReadOnlyList<BulkPricePreviewRow> Rows,
    int ValidCount,
    int ChangedCount,
    int UnchangedCount,
    int ErrorCount);

public sealed record BulkPriceApplyResponse(
    Guid BatchId,
    int ChangedCount,
    int UnchangedCount,
    IReadOnlyList<Guid> LabelQueueItemIds,
    IReadOnlyList<string> Warnings,
    bool WasReplay);

public sealed class EnqueueLabelRequest
{
    [Required] public Guid ProductId { get; set; }
    public Guid? UnitDefinitionId { get; set; }
    [Range(1, 1000)] public int Quantity { get; set; } = 1;
    public DateOnly? ExpiryDate { get; set; }
    [StringLength(120)] public string? BatchReference { get; set; }
    [StringLength(30)] public string? Source { get; set; }
    [StringLength(200)] public string? SourceReferenceId { get; set; }
    /// <summary>Known source supplier (purchase context). Supplier code is read server-side, never trusted from the client.</summary>
    public Guid? SupplierId { get; set; }
}

public sealed class LabelQueueActionRequest
{
    [MaxLength(1000)] public List<Guid> Ids { get; set; } = [];
}

public sealed record ProductLabelQueueItemResponse(
    Guid Id,
    Guid ProductId,
    string ProductNameAr,
    string? ProductNameEn,
    Guid UnitDefinitionId,
    string UnitNameAr,
    Guid? ProductSalePriceId,
    string PriceText,
    string? BarcodeValue,
    string? BarcodeKind,
    bool BarcodeMissing,
    bool BarcodePrintable,
    DateOnly? ExpiryDate,
    string? BatchReference,
    int Quantity,
    string Status,
    string Source,
    string? SourceReferenceId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? PrintedAtUtc,
    string? PharmacyName,
    string? PharmacyPhone,
    string? ItemCode = null,
    string? SupplierCode = null,
    BarcodeLabelLayout? Layout = null);

public sealed class ActiveIngredientRequest
{
    [Required, StringLength(200)] public string IngredientName { get; set; } = string.Empty;
    [StringLength(40)] public string? StrengthValueText { get; set; }
    [StringLength(20)] public string? StrengthUnitCode { get; set; }
    [StringLength(100)] public string? StrengthText { get; set; }
}

public sealed class UpdateAlternativeDataRequest
{
    [StringLength(40)] public string? DosageFormCode { get; set; }
    public bool Documented { get; set; }
    [MaxLength(20)] public List<ActiveIngredientRequest> Ingredients { get; set; } = [];
    public uint? ConcurrencyToken { get; set; }
}

public sealed record ActiveIngredientResponse(
    Guid Id,
    string IngredientName,
    string? StrengthValueText,
    string? StrengthUnitCode,
    string StrengthText);

public sealed record ProductAlternativeDataResponse(
    Guid ProductId,
    string ProductNameAr,
    string? ScientificNameCandidate,
    string? DosageFormCode,
    string? DosageFormNameAr,
    string Status,
    IReadOnlyList<ActiveIngredientResponse> Ingredients,
    Guid? VerifiedByUserId,
    DateTimeOffset? VerifiedAtUtc,
    uint ConcurrencyToken);
