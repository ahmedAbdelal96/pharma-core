using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

public sealed record ProductIdentifierResponse(
    Guid Id,
    string Kind,
    string RawValue,
    string NormalizedValue,
    string? SourceField,
    string Provenance,
    string ReviewState,
    string ConflictStatus,
    string? LegacySourceSystem,
    string? LegacySourceTable,
    string? LegacySourceId);

public sealed record UnitEvidenceResponse(
    UnitEvidenceStatus Status,
    string? Unit1Raw,
    string? Unit1Part2Raw,
    string? Unit1Part3Raw,
    string? SaleUnitRaw,
    string Message);

public sealed record ProductListResponse(
    Guid Id,
    string? LegacySourceSystem,
    string? LegacySourceTable,
    string? LegacySourceId,
    string NameAr,
    string? NameEn,
    string? ScientificNameCandidate,
    ProductLifecycle Lifecycle,
    UnitEvidenceStatus UnitEvidenceStatus,
    string? PrimaryIdentifier,
    int IdentifierCount,
    bool HasAmbiguousIdentifier,
    uint ConcurrencyToken,
    bool IsExpiryTracked = true);

public sealed record ProductResponse(
    Guid Id,
    string? LegacySourceSystem,
    string? LegacySourceTable,
    string? LegacySourceId,
    string NameAr,
    string? NameEn,
    string? ScientificNameCandidate,
    string? Notes,
    ProductLifecycle Lifecycle,
    UnitEvidenceResponse UnitEvidence,
    IReadOnlyList<ProductIdentifierResponse> Identifiers,
    IReadOnlyDictionary<string, string?> LegacyFlags,
    IReadOnlyDictionary<string, long?> LegacyReferences,
    IReadOnlyDictionary<string, string?> LegacyEvidenceCandidates,
    Guid? CreatedByUserId,
    Guid? UpdatedByUserId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken,
    bool IsExpiryTracked = true);

public sealed record ProductIdentifierMatchResponse(
    Guid ProductId,
    string NameAr,
    string? NameEn,
    ProductLifecycle Lifecycle,
    string Kind,
    string RawValue,
    string? LegacySourceId);

public sealed record ProductIdentifierResolutionResponse(
    string Outcome,
    string NormalizedValue,
    IReadOnlyList<ProductIdentifierMatchResponse> Matches);

public sealed record DuplicateProductCandidateResponse(
    Guid Id,
    string NameAr,
    string? NameEn,
    string? LegacySourceId,
    ProductLifecycle Lifecycle,
    string MatchKind);

public sealed record ProductHistoryResponse(
    IReadOnlyList<AuditEventResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
