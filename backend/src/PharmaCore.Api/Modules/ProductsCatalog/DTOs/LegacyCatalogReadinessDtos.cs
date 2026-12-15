namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

public sealed record LegacyCatalogUnitCandidate(
    string SourceRecordId,
    string? NameAr,
    string? NameEn,
    string? DeletedRaw,
    bool IsReferenced,
    bool IsApproved);

public sealed record LegacyCatalogProductCandidate(
    Guid ProductId,
    string SourceProductId,
    bool HasUniqueProductCode,
    bool UsesEnglishNameFallback,
    string? ActiveRaw,
    string? DeletedRaw,
    string? Unit1SourceId,
    string? Unit2SourceId,
    string? Unit3SourceId,
    string? Factor2Raw,
    string? Factor3Raw,
    string? Price1Raw,
    string? Price2Raw,
    string? Price3Raw,
    DateTimeOffset ObservedAtUtc);

public sealed record LegacyCatalogReadinessResult(
    int OperationalReadyCount,
    int UnresolvedProductCount,
    int ApprovedPackagingDefinitionCount,
    int EffectivePriceCount,
    int UnitDictionaryCount,
    int SecondaryLevelReviewCount,
    int ManualCorrectionCount,
    int EnglishNameFallbackCount,
    int OperationalChangeCount);
