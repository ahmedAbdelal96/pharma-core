using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.DTOs;

// ---------------------------------------------------------------------------
// Stock-count product contracts (random / full count, one product at a time).
//
// Quantities crossing this boundary are invariant decimal text per natural
// unit component (e.g. 3 boxes + 2 strips + 4 tablets). Aggregated totals are
// exact rationals in the product reference (largest / level-1) unit and are
// exposed as numerator/denominator plus an authoritative text form
// ("4", "2.5" or "1/3"); they are never rounded through floating point.
// ---------------------------------------------------------------------------

public sealed class CompleteStockCountSessionRequest
{
    [StringLength(500)]
    public string? Reason { get; set; }
}

public sealed class StockCountComponentRequest
{
    [Required]
    public Guid UnitDefinitionId { get; set; }

    /// <summary>Invariant decimal text, zero allowed, never negative.</summary>
    [Required, StringLength(120)]
    public string QuantityText { get; set; } = string.Empty;
}

public sealed class PostStockCountProductLineRequest
{
    /// <summary>
    /// Stock identities of the expected line exactly as returned by
    /// GET count-sessions/{sessionId}/products/{productId}. Empty for a
    /// newly found expiry/batch line that the system did not expect.
    /// </summary>
    public IReadOnlyList<Guid> SourceStockIdentityIds { get; set; } = [];

    /// <summary>
    /// Singular alias used by the count screen (lines[].stockIdentityId).
    /// Merged with <see cref="SourceStockIdentityIds"/> server-side; the
    /// identity must belong to this product/store and identifies the whole
    /// expiry/batch dimension line. Null for a newly found line.
    /// </summary>
    public Guid? StockIdentityId { get; set; }

    /// <summary>Actual expiry on the shelf; may differ from the expected line.</summary>
    public DateOnly? ExpiryDate { get; set; }

    [StringLength(120)]
    public string? BatchReference { get; set; }

    /// <summary>
    /// Natural mixed-unit components actually counted. Empty (or all zero)
    /// means this expiry/batch is not on the shelf.
    /// </summary>
    public IReadOnlyList<StockCountComponentRequest> Components { get; set; } = [];
}

public sealed class PostStockCountProductRequest
{
    [Required, StringLength(500)]
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>
    /// Fingerprint returned by the product read. If stock moved while
    /// counting (sales keep running), posting returns HTTP 409 with the
    /// refreshed product snapshot instead of failing the session.
    /// </summary>
    [Required, StringLength(128)]
    public string ExpectedFingerprint { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Reason { get; set; }

    public IReadOnlyList<PostStockCountProductLineRequest> Lines { get; set; } = [];
}

public sealed record StockCountUnitResponse(
    Guid UnitDefinitionId,
    string UnitNameAr,
    int LevelOrder,
    string UnitsPerReferenceUnit,
    bool IsReferenceUnit);

public sealed record StockCountIdentityBreakdownResponse(
    Guid StockIdentityId,
    Guid UnitDefinitionId,
    string? UnitNameAr,
    string? ExpectedQuantityText,
    string? ExactExpectedQuantityNumerator,
    string? ExactExpectedQuantityDenominator,
    bool HasEstablishedBalance,
    InventoryStockStatus StockStatus);

public sealed record StockCountProductLineResponse(
    IReadOnlyList<Guid> StockIdentityIds,
    DateOnly? ExpiryDate,
    string? BatchReference,
    BatchIdentityStatus BatchIdentityStatus,
    string ExpectedQuantityText,
    string? ExactExpectedQuantityNumerator,
    string? ExactExpectedQuantityDenominator,
    bool HasUnestablishedBalance,
    IReadOnlyList<StockCountIdentityBreakdownResponse> Identities)
{
    /// <summary>Singular alias for the count screen: first identity of the
    /// expiry/batch dimension, or null for a line without identities. The
    /// full set stays in <see cref="StockIdentityIds"/>.</summary>
    public Guid? StockIdentityId => StockIdentityIds.Count > 0 ? StockIdentityIds[0] : null;

    public string ExpectedQuantityDisplay => ExpectedQuantityText;
}

public sealed record StockCountLastItemResponse(
    Guid StockCountItemId,
    Guid CountedByUserId,
    DateTimeOffset CountedAtUtc,
    string BeforeQuantityText,
    string AfterQuantityText,
    string? CountedByName = null);

public sealed record StockCountProductResponse(
    Guid SessionId,
    StockCountKind Kind,
    StockCountSessionStatus SessionStatus,
    Guid StoreLocationId,
    Guid CatalogProductId,
    string ProductNameAr,
    bool IsExpiryTracked,
    Guid? PackagingDefinitionId,
    int? PackagingVersionNumber,
    Guid? ReferenceUnitDefinitionId,
    string? ReferenceUnitNameAr,
    IReadOnlyList<StockCountUnitResponse> Units,
    IReadOnlyList<StockCountProductLineResponse> Lines,
    string? ExpectedTotalQuantityText,
    string? ExactExpectedTotalNumerator,
    string? ExactExpectedTotalDenominator,
    bool HasUnestablishedBalance,
    string Fingerprint,
    bool IsInFullScope,
    StockCountLastItemResponse? LastCountedItem,
    string? PrimaryIdentifier = null,
    string? StoreNameAr = null)
{
    // Aliases matching the count screen contract (no client normalization).
    public bool ExpiryTracked => IsExpiryTracked;
    public string ExpectedFingerprint => Fingerprint;
    public bool AlreadyCounted => LastCountedItem is not null;
    public DateTimeOffset? CountedAtUtc => LastCountedItem?.CountedAtUtc;
    public string? CountedByName => LastCountedItem?.CountedByName;
    public string? ExpectedTotalQuantityDisplay => ExpectedTotalQuantityText;
}

public sealed record StockCountPostedLineResponse(
    Guid StockCountItemLineId,
    Guid? SourceStockIdentityId,
    Guid? TargetStockIdentityId,
    DateOnly? BeforeExpiryDate,
    DateOnly? AfterExpiryDate,
    string? BatchReference,
    string BeforeQuantityText,
    string ExactBeforeQuantityNumerator,
    string ExactBeforeQuantityDenominator,
    string AfterQuantityText,
    string ExactAfterQuantityNumerator,
    string ExactAfterQuantityDenominator,
    string ComponentsJson)
{
    public Guid? StockIdentityId => TargetStockIdentityId ?? SourceStockIdentityId;
    public DateOnly? ExpiryDate => AfterExpiryDate ?? BeforeExpiryDate;
    public string BeforeQuantityDisplay => BeforeQuantityText;
    public string AfterQuantityDisplay => AfterQuantityText;
    public string VarianceQuantityDisplay => VarianceQuantityText;
    public string VarianceQuantityText
    {
        get
        {
            var before = System.Numerics.BigInteger.Parse(ExactBeforeQuantityNumerator, System.Globalization.CultureInfo.InvariantCulture);
            var beforeDen = System.Numerics.BigInteger.Parse(ExactBeforeQuantityDenominator, System.Globalization.CultureInfo.InvariantCulture);
            var after = System.Numerics.BigInteger.Parse(ExactAfterQuantityNumerator, System.Globalization.CultureInfo.InvariantCulture);
            var afterDen = System.Numerics.BigInteger.Parse(ExactAfterQuantityDenominator, System.Globalization.CultureInfo.InvariantCulture);
            var numerator = after * beforeDen - before * afterDen;
            var denominator = afterDen * beforeDen;
            if (numerator.IsZero) return "0";
            var gcd = System.Numerics.BigInteger.GreatestCommonDivisor(
                System.Numerics.BigInteger.Abs(numerator), denominator);
            numerator /= gcd; denominator /= gcd;
            return denominator.IsOne
                ? numerator.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : $"{numerator.ToString(System.Globalization.CultureInfo.InvariantCulture)}/{denominator.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        }
    }
}

public sealed record StockCountPostedMovementResponse(
    Guid MovementId,
    Guid StockIdentityId,
    DateOnly? ExpiryDate,
    string? BatchReference,
    string DeltaQuantityText,
    string ExactDeltaQuantityNumerator,
    string ExactDeltaQuantityDenominator,
    string BalanceBeforeQuantityText,
    string BalanceAfterQuantityText,
    InventoryCostStatus CostStatus,
    string? CostAmountText);

public sealed record StockCountProgressResponse(
    int TotalProductCount,
    int CountedProductCount,
    int RemainingProductCount);

public sealed record StockCountUncountedProductResponse(
    Guid CatalogProductId,
    string ProductNameAr,
    string? PrimaryIdentifier = null);

public sealed record StockCountCountedProductResponse(
    Guid CatalogProductId,
    string ProductNameAr,
    string? PrimaryIdentifier = null,
    DateTimeOffset? CountedAtUtc = null,
    string? CountedByName = null,
    string? BeforeQuantityDisplay = null,
    string? AfterQuantityDisplay = null);

public sealed record StockCountProductPostResponse(
    Guid StockCountItemId,
    Guid SessionId,
    Guid CatalogProductId,
    bool IdempotentReplay,
    string BeforeTotalQuantityText,
    string ExactBeforeTotalNumerator,
    string ExactBeforeTotalDenominator,
    string AfterTotalQuantityText,
    string ExactAfterTotalNumerator,
    string ExactAfterTotalDenominator,
    string VarianceQuantityText,
    Guid CountedByUserId,
    DateTimeOffset CountedAtUtc,
    IReadOnlyList<StockCountPostedLineResponse> Lines,
    IReadOnlyList<StockCountPostedMovementResponse> Movements,
    StockCountProductResponse CurrentProduct,
    string? CountedByName = null,
    StockCountProgressResponse? Progress = null)
{
    // Aliases matching the count screen contract.
    public string ProductNameAr => CurrentProduct.ProductNameAr;
    public string BeforeTotalQuantityDisplay => BeforeTotalQuantityText;
    public string AfterTotalQuantityDisplay => AfterTotalQuantityText;
}

/// <summary>
/// Thrown when the counted product changed between the read and the post
/// (for example a sale completed during counting). Carries the refreshed
/// snapshot so the API can answer 409 with current data; the count session
/// itself stays open and usable.
/// </summary>
public sealed class StockCountConflictException(StockCountProductResponse currentProduct)
    : Exception("تغيّر رصيد الصنف أثناء العد (البيع شغال عادي). راجع الكميات المحدثة وأعد الحفظ.")
{
    public StockCountProductResponse CurrentProduct { get; } = currentProduct;
}
