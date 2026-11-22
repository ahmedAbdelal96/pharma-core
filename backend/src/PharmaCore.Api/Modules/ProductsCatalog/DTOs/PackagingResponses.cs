using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

public sealed record UnitDefinitionResponse(
    Guid Id,
    string NameAr,
    string? NameEn,
    string? Code,
    UnitDefinitionLifecycle Lifecycle,
    string Provenance,
    string? LegacySourceId);

public sealed record ProductPackagingLevelResponse(
    Guid Id,
    int LevelOrder,
    UnitDefinitionResponse Unit,
    decimal UnitsPerReferenceUnit,
    bool Sellable,
    bool Purchasable,
    string? SourceEvidenceStatus);

public sealed record PackagingValidationResponse(
    PackagingValidationStatus Status,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public sealed record ProductPackagingDefinitionResponse(
    Guid Id,
    Guid ProductId,
    int VersionNumber,
    PackagingDefinitionStatus Status,
    PackagingValidationStatus ValidationStatus,
    string Provenance,
    DateTimeOffset? EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    IReadOnlyList<ProductPackagingLevelResponse> Levels,
    PackagingValidationResponse Validation,
    Guid? CreatedByUserId,
    Guid? ApprovedByUserId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken);

public sealed record ProductPackagingHistoryItemResponse(
    Guid Id,
    int VersionNumber,
    PackagingDefinitionStatus Status,
    PackagingValidationStatus ValidationStatus,
    DateTimeOffset? EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    DateTimeOffset CreatedAtUtc,
    Guid? ApprovedByUserId);

public sealed record PackagingConversionResponse(
    string Outcome,
    decimal InputQuantity,
    int FromLevel,
    int ToLevel,
    string? ExactNumerator,
    string? ExactDenominator,
    decimal? DecimalQuantity,
    bool RequiresRounding,
    string Message,
    Guid DefinitionId,
    int VersionNumber);

public sealed record ProductPackagingSnapshotResponse(
    Guid ProductId,
    Guid DefinitionId,
    int VersionNumber,
    IReadOnlyList<ProductPackagingLevelResponse> Levels,
    string SnapshotRule);
